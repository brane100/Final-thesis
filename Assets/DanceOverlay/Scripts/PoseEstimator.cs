using Unity.InferenceEngine;
using Unity.Mathematics;
using UnityEngine;

namespace DanceOverlay
{
    /// <summary>
    /// BlazePose (MediaPipe Pose) two-stage estimator via Unity Inference Engine (Sentis 2.x):
    ///   1. pose_detection (224x224) -> best body box + 2 alignment keypoints,
    ///   2. an affine ROI crop (centre/scale/rotation) of the source into 256x256,
    ///   3. pose_landmarks_detector (256x256) -> 33 keypoints (x,y,z,visibility,presence).
    /// Keypoints are mapped back to image space and stored as mirrored display-viewport
    /// coords in <see cref="PoseResult"/>, matching the selfie feed. Public surface
    /// (Process / Result / Ready / SetFrameSkip) is unchanged from the old MoveNet path.
    /// Models + anchors come from unity/inference-engine-blaze-pose.
    /// </summary>
    public class PoseEstimator : MonoBehaviour, System.IDisposable
    {
        [SerializeField] ModelAsset _poseDetector;
        [SerializeField] ModelAsset _poseLandmarker;
        [SerializeField] BackendType _backend = BackendType.GPUCompute;
        [Tooltip("Detector confidence (post-sigmoid) required to accept a pose.")]
        [SerializeField] float _scoreThreshold = 0.6f;
        [Tooltip("Run inference every (frameSkip + 1) frames. 0 = every frame.")]
        [Range(0, 4)][SerializeField] int _frameSkip = 0;
        [Tooltip("Flip detected coords to align with the mirrored selfie display.")]
        [SerializeField] bool _mirrorX = true;
        [SerializeField] bool _flipY = true;

        [Header("Smoothing (One-Euro)")]
        [Tooltip("Smooth landmark positions to reduce jitter/flicker.")]
        [SerializeField] bool _smooth = true;
        [Tooltip("Lower = smoother but more lag when still.")]
        [SerializeField] float _minCutoff = 1.2f;
        [Tooltip("Higher = more responsive during fast motion.")]
        [SerializeField] float _beta = 0.5f;

        const int k_NumAnchors = 2254;
        const int k_DetectorSize = 224;
        const int k_LandmarkerSize = 256;

        Worker _detector;
        Worker _landmarker;
        Tensor<float> _detectorInput;
        Tensor<float> _landmarkerInput;
        float[,] _anchors;
        int _frameCounter;
        OneEuro2[] _filters;

        public PoseResult Result { get; } = new PoseResult();
        public bool Ready { get; private set; }

        public void SetFrameSkip(int skip) => _frameSkip = Mathf.Clamp(skip, 0, 8);

        void Awake()
        {
            if (_poseDetector == null || _poseLandmarker == null)
            {
                Debug.LogError("[PoseEstimator] BlazePose model assets not assigned.");
                return;
            }

            var csv = Resources.Load<TextAsset>("anchors");
            if (csv == null) { Debug.LogError("[PoseEstimator] Resources/anchors.csv not found."); return; }
            _anchors = BlazeUtils.LoadAnchors(csv.text, k_NumAnchors);

            // Detector: append argmax filtering so we read back only the best box + score + index.
            var detModel = ModelLoader.Load(_poseDetector);
            var graph = new FunctionalGraph();
            var input = graph.AddInput(detModel, 0);
            var outputs = Functional.Forward(detModel, input);
            var filtered = BlazeUtils.ArgMaxFiltering(outputs[0], outputs[1]);
            detModel = graph.Compile(filtered.Item1, filtered.Item2, filtered.Item3);
            _detector = new Worker(detModel, _backend);

            var lmModel = ModelLoader.Load(_poseLandmarker);
            _landmarker = new Worker(lmModel, _backend);

            _detectorInput = new Tensor<float>(new TensorShape(1, k_DetectorSize, k_DetectorSize, 3));
            _landmarkerInput = new Tensor<float>(new TensorShape(1, k_LandmarkerSize, k_LandmarkerSize, 3));

            _filters = new OneEuro2[PoseResult.JointCount];
            for (int i = 0; i < _filters.Length; i++) _filters[i] = new OneEuro2();

            Ready = true;
        }

        public void Process(Texture source)
        {
            if (!Ready || source == null) return;
            if (_frameSkip > 0 && (_frameCounter++ % (_frameSkip + 1)) != 0) return;

            float w = source.width, h = source.height;
            float size = Mathf.Max(w, h);

            // Affine: detector tensor space -> image space (letterboxed square, y-flipped).
            float scale = size / k_DetectorSize;
            float2x3 M = BlazeUtils.mul(
                BlazeUtils.TranslationMatrix(0.5f * (new float2(w, h) + new float2(-size, size))),
                BlazeUtils.ScaleMatrix(new float2(scale, -scale)));
            BlazeUtils.SampleImageAffine(source, _detectorInput, M);

            _detector.Schedule(_detectorInput);
            using var idxT = (_detector.PeekOutput(0) as Tensor<int>).ReadbackAndClone();
            using var scoreT = (_detector.PeekOutput(1) as Tensor<float>).ReadbackAndClone();
            using var boxT = (_detector.PeekOutput(2) as Tensor<float>).ReadbackAndClone();

            if (scoreT[0] < _scoreThreshold) { Result.Valid = false; return; }

            int idx = idxT[0];
            float2 anchor = k_DetectorSize * new float2(_anchors[idx, 0], _anchors[idx, 1]);

            // Two alignment keypoints (mid-hip + scale/rotation point) define the ROI.
            float2 kp1 = BlazeUtils.mul(M, anchor + new float2(boxT[0, 0, 4], boxT[0, 0, 5]));
            float2 kp2 = BlazeUtils.mul(M, anchor + new float2(boxT[0, 0, 6], boxT[0, 0, 7]));
            float2 delta = kp2 - kp1;
            float radius = 1.25f * math.length(delta);
            float theta = math.atan2(delta.y, delta.x);
            float2 origin = new float2(0.5f * k_LandmarkerSize, 0.5f * k_LandmarkerSize);
            float scale2 = radius / (0.5f * k_LandmarkerSize);

            float2x3 M2 = BlazeUtils.mul(BlazeUtils.mul(BlazeUtils.mul(
                BlazeUtils.TranslationMatrix(kp1),
                BlazeUtils.ScaleMatrix(new float2(scale2, -scale2))),
                BlazeUtils.RotationMatrix(0.5f * Mathf.PI - theta)),
                BlazeUtils.TranslationMatrix(-origin));
            BlazeUtils.SampleImageAffine(source, _landmarkerInput, M2);

            _landmarker.Schedule(_landmarkerInput);
            using var lm = (_landmarker.PeekOutput("Identity") as Tensor<float>).ReadbackAndClone();

            float now = Time.time;
            for (int i = 0; i < PoseResult.JointCount; i++)
            {
                float2 p = BlazeUtils.mul(M2, new float2(lm[5 * i + 0], lm[5 * i + 1])); // image px
                float vx = p.x / w;
                float vy = p.y / h;
                var v = new Vector2(_mirrorX ? 1f - vx : vx, _flipY ? 1f - vy : vy);
                float conf = Sigmoid(lm[5 * i + 3]); // visibility logit

                // Only feed confident samples to the filter so a dropped joint doesn't yank it.
                if (_smooth && conf >= 0.2f) v = _filters[i].Filter(v, now, _minCutoff, _beta);
                else if (_smooth) _filters[i].Reset();

                Result.Landmarks[i].Viewport = v;
                Result.Landmarks[i].Confidence = conf;
            }

            Result.OverallConfidence = 0.25f * (
                Result[Joint.LeftShoulder].Confidence + Result[Joint.RightShoulder].Confidence +
                Result[Joint.LeftHip].Confidence + Result[Joint.RightHip].Confidence);
            Result.Valid = true;
        }

        static float Sigmoid(float x) => 1f / (1f + Mathf.Exp(-x));

        /// <summary>One-Euro filter on a 2D point: low jitter when still, low lag when moving fast.</summary>
        class OneEuro2
        {
            const float DCutoff = 1f;
            bool _init;
            float _tPrev;
            Vector2 _xPrev, _dxPrev;

            public void Reset() => _init = false;

            public Vector2 Filter(Vector2 x, float t, float minCutoff, float beta)
            {
                if (!_init)
                {
                    _init = true; _xPrev = x; _dxPrev = Vector2.zero; _tPrev = t;
                    return x;
                }
                float dt = Mathf.Max(t - _tPrev, 1e-4f);
                _tPrev = t;

                Vector2 dx = (x - _xPrev) / dt;
                _dxPrev = Vector2.LerpUnclamped(_dxPrev, dx, Alpha(DCutoff, dt));
                float cutoff = minCutoff + beta * _dxPrev.magnitude;
                _xPrev = Vector2.LerpUnclamped(_xPrev, x, Alpha(cutoff, dt));
                return _xPrev;
            }

            static float Alpha(float cutoff, float dt)
            {
                float r = 2f * Mathf.PI * cutoff * dt;
                return r / (r + 1f);
            }
        }

        public void Dispose()
        {
            _detector?.Dispose();
            _landmarker?.Dispose();
            _detectorInput?.Dispose();
            _landmarkerInput?.Dispose();
            _detector = null;
            _landmarker = null;
            Ready = false;
        }

        void OnDestroy() => Dispose();
    }
}
