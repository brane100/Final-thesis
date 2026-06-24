using UnityEngine;

namespace DanceOverlay
{
    /// <summary>
    /// The hybrid "body-lock + reference" behaviour. When pose confidence is high the
    /// dancer is smoothly moved/scaled to track the user's on-screen anchor and size.
    /// When confidence drops (occlusion, user leaves frame, poor light) it eases back to
    /// a stable centered reference pose instead of jittering or vanishing.
    /// </summary>
    public class HybridAnchorController : MonoBehaviour
    {
        [SerializeField] Camera _camera;
        [SerializeField] Transform _dancerRoot;
        [Tooltip("Distance from the camera to the plane the dancer is placed on.")]
        [SerializeField] float _planeDistance = 4f;
        [SerializeField] float _confidenceThreshold = 0.4f;
        [SerializeField] float _positionDamping = 6f;
        [SerializeField] float _scaleDamping = 5f;
        [Tooltip("Lowers the anchor so the dancer's feet sit nearer the user's feet (viewport units).")]
        [SerializeField] float _anchorYOffset = -0.15f;
        [SerializeField] Vector2 _defaultAnchorViewport = new Vector2(0.5f, 0.5f);
        [SerializeField] float _minRelScale = 0.4f;
        [SerializeField] float _maxRelScale = 2.5f;

        PoseEstimator _pose;
        CalibrationController _calib;
        Vector3 _defaultScale = Vector3.one;

        /// <summary>True when the dancer is actively body-locked (used to gate scoring).</summary>
        public bool Tracking { get; private set; }

        public void Init(PoseEstimator pose, CalibrationController calib)
        {
            _pose = pose;
            _calib = calib;
            if (_camera == null) _camera = Camera.main;
        }

        void Start()
        {
            if (_dancerRoot != null) _defaultScale = _dancerRoot.localScale;
            if (_camera == null) _camera = Camera.main;
            if (_dancerRoot != null) _dancerRoot.position = ViewportToWorld(_defaultAnchorViewport);
        }

        Vector3 ViewportToWorld(Vector2 vp) =>
            _camera.ViewportToWorldPoint(new Vector3(vp.x, vp.y + _anchorYOffset, _planeDistance));

        void Update()
        {
            if (_pose == null || _dancerRoot == null || _camera == null) return;

            PoseResult r = _pose.Result;
            Vector3 targetPos;
            Vector3 targetScale;

            if (r.Valid && r.OverallConfidence >= _confidenceThreshold)
            {
                Vector2 ls = r[Joint.LeftShoulder].Viewport;
                Vector2 rs = r[Joint.RightShoulder].Viewport;
                Vector2 lh = r[Joint.LeftHip].Viewport;
                Vector2 rh = r[Joint.RightHip].Viewport;

                Vector2 anchor = (ls + rs + lh + rh) * 0.25f;
                float width = Vector2.Distance(ls, rs);
                float rel = (_calib != null && _calib.HasBaseline && _calib.BaselineShoulderWidth > 0.001f)
                    ? width / _calib.BaselineShoulderWidth
                    : 1f;

                targetPos = ViewportToWorld(anchor);
                targetScale = _defaultScale * Mathf.Clamp(rel, _minRelScale, _maxRelScale);
                Tracking = true;
            }
            else
            {
                Vector2 fallback = (_calib != null && _calib.HasBaseline)
                    ? _calib.BaselineAnchorViewport
                    : _defaultAnchorViewport;
                targetPos = ViewportToWorld(fallback);
                targetScale = _defaultScale;
                Tracking = false;
            }

            float pt = 1f - Mathf.Exp(-_positionDamping * Time.deltaTime);
            float st = 1f - Mathf.Exp(-_scaleDamping * Time.deltaTime);
            _dancerRoot.position = Vector3.Lerp(_dancerRoot.position, targetPos, pt);
            _dancerRoot.localScale = Vector3.Lerp(_dancerRoot.localScale, targetScale, st);
        }
    }
}
