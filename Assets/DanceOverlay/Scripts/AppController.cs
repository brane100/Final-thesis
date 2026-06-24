using System.Collections;
using UnityEngine;

namespace DanceOverlay
{
    /// <summary>
    /// Bootstraps and wires the whole pipeline and runs the high-level state machine:
    /// Init -> (permission/device checks) -> Run. Each frame it feeds the webcam texture
    /// to the pose estimator and keeps the background quad showing the mirrored feed.
    /// The anchor/scorer/glow components run their own per-frame logic off the shared
    /// PoseEstimator.Result.
    /// </summary>
    public class AppController : MonoBehaviour
    {
        [Header("Subsystems")]
        [SerializeField] WebcamManager _webcam;
        [SerializeField] PoseEstimator _pose;
        [SerializeField] DancerController _dancer;
        [SerializeField] CalibrationController _calibration;
        [SerializeField] HybridAnchorController _anchor;
        [SerializeField] PoseScorer _scorer;
        [SerializeField] GlowFeedback _glow;

        [Header("Display")]
        [Tooltip("Quad/renderer that shows the webcam feed as a full-screen background.")]
        [SerializeField] Renderer _webcamQuad;
        [SerializeField] string _textureProperty = "_BaseMap";
        [Tooltip("Mirror the displayed feed horizontally (selfie style).")]
        [SerializeField] bool _mirror = true;

        [Header("Startup")]
        [SerializeField] int _defaultDeviceIndex = 0;
        [SerializeField] float _startTimeout = 10f;

        static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

        MaterialPropertyBlock _quadMpb;
        int _texturePropertyId;

        public WebcamManager Webcam => _webcam;
        public DancerController Dancer => _dancer;
        public CalibrationController Calibration => _calibration;
        public PoseScorer Scorer => _scorer;
        public string StatusMessage { get; private set; } = "Starting...";
        public bool Running { get; private set; }

        void Awake()
        {
            _quadMpb = new MaterialPropertyBlock();
            _texturePropertyId = Shader.PropertyToID(_textureProperty);
        }

        void Start()
        {
            _calibration.Init(_pose);
            _anchor.Init(_pose, _calibration);
            _scorer.Init(_pose, _dancer, _anchor);
            _glow.Init(_scorer);
            StartCoroutine(Boot());
        }

        IEnumerator Boot()
        {
            StatusMessage = "Requesting camera permission...";
            yield return _webcam.RequestPermission();

            switch (_webcam.Status)
            {
                case WebcamStatus.PermissionDenied:
                    StatusMessage = "Camera permission denied.";
                    yield break;
                case WebcamStatus.NoDevice:
                    StatusMessage = "No webcam detected.";
                    yield break;
            }

            StatusMessage = "Starting webcam...";
            _webcam.StartDevice(_defaultDeviceIndex);

            float t = 0f;
            while (!_webcam.IsReady && t < _startTimeout)
            {
                if (_webcam.Status == WebcamStatus.Error) { StatusMessage = "Webcam error: " + _webcam.Error; yield break; }
                t += Time.deltaTime;
                yield return null;
            }

            if (!_webcam.IsReady)
            {
                StatusMessage = "Webcam failed to start.";
                yield break;
            }

            Running = true;
            StatusMessage = "Running";
        }

        void Update()
        {
            if (!Running) return;
            if (!_webcam.IsReady) return;

            ApplyFeed();
            if (_webcam.HasNewFrame)
                _pose.Process(_webcam.Texture);
        }

        void ApplyFeed()
        {
            if (_webcamQuad == null || _webcam.Texture == null) return;
            _webcamQuad.GetPropertyBlock(_quadMpb);
            _quadMpb.SetTexture(_texturePropertyId, _webcam.Texture);
            // Horizontal mirror via texture tiling/offset (keeps geometry winding intact).
            _quadMpb.SetVector(BaseMapStId, _mirror ? new Vector4(-1f, 1f, 1f, 0f) : new Vector4(1f, 1f, 0f, 0f));
            _webcamQuad.SetPropertyBlock(_quadMpb);
        }

        // ---- High-level actions (wired to UI) ----
        public void SelectDevice(int index) => _webcam.StartDevice(index);
        public void Calibrate() => _calibration.Begin();
        public void SetResolution(int width, int height) => _webcam.SetResolution(width, height);
        public void SetFrameSkip(int skip) => _pose.SetFrameSkip(skip);
    }
}
