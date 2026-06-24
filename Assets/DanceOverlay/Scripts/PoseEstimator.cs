using Unity.InferenceEngine;
using UnityEngine;

namespace DanceOverlay
{
    /// <summary>
    /// Runs MoveNet SinglePose (Lightning) via Unity Inference Engine (Sentis) on the webcam
    /// texture and decodes 17 COCO keypoints into a mirrored, normalised <see cref="PoseResult"/>.
    ///
    /// Model I/O (MoveNet SinglePose Lightning, tf2onnx export):
    ///   input  : float NHWC [1, 192, 192, 3], values in [0..255]
    ///   output : float       [1, 1, 17, 3]   as (y, x, score) normalised to the input image
    /// TextureConverter produces [0..1], so a x255 scale is prepended into the model at load.
    /// Set <see cref="_inputSize"/> to 256 for the Thunder variant.
    /// </summary>
    public class PoseEstimator : MonoBehaviour, System.IDisposable
    {
        [SerializeField] ModelAsset _modelAsset;
        [SerializeField] BackendType _backend = BackendType.GPUCompute;
        [Tooltip("Square model input resolution (192 = Lightning, 256 = Thunder).")]
        [SerializeField] int _inputSize = 192;
        [Tooltip("Run inference every (frameSkip + 1) frames. 0 = every frame.")]
        [Range(0, 4)][SerializeField] int _frameSkip = 0;

        Worker _worker;
        Tensor<float> _inputTensor;
        TextureTransform _transform;
        int _frameCounter;
        float[] _outputBuffer;

        public PoseResult Result { get; } = new PoseResult();
        public bool Ready { get; private set; }

        public void SetFrameSkip(int skip) => _frameSkip = Mathf.Clamp(skip, 0, 8);

        void Awake()
        {
            if (_modelAsset == null)
            {
                Debug.LogError("[PoseEstimator] Model asset not assigned.");
                return;
            }

            Model baseModel = ModelLoader.Load(_modelAsset);

            // Prepend a x255 scale so we can feed TextureConverter's [0..1] output to a model
            // that expects [0..255]. This bakes the preprocessing into the compiled model.
            var graph = new FunctionalGraph();
            FunctionalTensor input = graph.AddInput<float>(new TensorShape(1, _inputSize, _inputSize, 3));
            FunctionalTensor scaled = input * 255f;
            FunctionalTensor[] outputs = Functional.Forward(baseModel, scaled);
            Model model = graph.Compile(outputs);

            _worker = new Worker(model, _backend);
            _inputTensor = new Tensor<float>(new TensorShape(1, _inputSize, _inputSize, 3));
            _transform = new TextureTransform().SetTensorLayout(TensorLayout.NHWC);
            Ready = true;
        }

        /// <summary>Run the model on the source texture (respecting frame-skip) and update <see cref="Result"/>.</summary>
        public void Process(Texture source)
        {
            if (!Ready || source == null) return;
            if (_frameSkip > 0 && (_frameCounter++ % (_frameSkip + 1)) != 0) return;

            TextureConverter.ToTensor(source, _inputTensor, _transform);
            _worker.Schedule(_inputTensor);

            using Tensor<float> output = (_worker.PeekOutput() as Tensor<float>).ReadbackAndClone();
            Decode(output);
        }

        void Decode(Tensor<float> output)
        {
            _outputBuffer = output.DownloadToArray(); // length 17 * 3, laid out (y, x, score) per joint
            if (_outputBuffer == null || _outputBuffer.Length < PoseResult.JointCount * 3)
            {
                Result.Valid = false;
                return;
            }

            for (int k = 0; k < PoseResult.JointCount; k++)
            {
                float y = _outputBuffer[k * 3 + 0];     // top-origin, 0..1
                float x = _outputBuffer[k * 3 + 1];     // left-origin, 0..1
                float score = _outputBuffer[k * 3 + 2];

                // Mirror horizontally (selfie display) and flip Y into bottom-origin viewport space.
                Result.Landmarks[k].Viewport = new Vector2(1f - x, 1f - y);
                Result.Landmarks[k].Confidence = score;
            }

            Result.OverallConfidence = 0.25f * (
                Result[Joint.LeftShoulder].Confidence +
                Result[Joint.RightShoulder].Confidence +
                Result[Joint.LeftHip].Confidence +
                Result[Joint.RightHip].Confidence);
            Result.Valid = true;
        }

        public void Dispose()
        {
            _worker?.Dispose();
            _worker = null;
            _inputTensor?.Dispose();
            _inputTensor = null;
            Ready = false;
        }

        void OnDestroy() => Dispose();
    }
}
