using UnityEngine;

namespace DanceOverlay
{
    /// <summary>
    /// Continuously auto-fits the reference dancer to the user's body so the two overlap:
    /// the dancer's torso is placed on the user's torso anchor and its overall scale is set
    /// so its (intrinsic) shoulder width matches the user's detected shoulder width on screen.
    /// No calibration step is required. When pose confidence drops it eases back to a stable
    /// centered reference instead of jittering or vanishing; <see cref="Tracking"/> gates scoring.
    /// </summary>
    public class HybridAnchorController : MonoBehaviour
    {
        [SerializeField] Camera _camera;
        [SerializeField] Transform _dancerRoot;
        [Tooltip("Animator of the dancer rig, used to measure its intrinsic shoulder width once.")]
        [SerializeField] Animator _dancerAnimator;
        [Tooltip("Distance from the camera to the plane the dancer is placed on.")]
        [SerializeField] float _planeDistance = 4f;
        [SerializeField] float _confidenceThreshold = 0.4f;
        [SerializeField] float _positionDamping = 10f;
        [SerializeField] float _scaleDamping = 8f;
        [Tooltip("Nudge the dancer up/down relative to the torso anchor (viewport units).")]
        [SerializeField] float _anchorYOffset = 0f;
        [SerializeField] Vector2 _defaultAnchorViewport = new Vector2(0.5f, 0.5f);
        [SerializeField] float _minScale = 0.2f;
        [SerializeField] float _maxScale = 8f;

        PoseEstimator _pose;
        CalibrationController _calib;

        // Dancer shoulder width in world units per 1.0 of root scale (scale-invariant constant).
        float _shoulderUnit = -1f;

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
            if (_camera == null) _camera = Camera.main;
            if (_dancerRoot != null) _dancerRoot.position = AnchorToWorld(_defaultAnchorViewport);
        }

        // Measure the dancer's intrinsic shoulder width once the humanoid rig is bound.
        void MeasureShoulderUnit()
        {
            if (_shoulderUnit > 0f || _dancerAnimator == null || !_dancerAnimator.isHuman) return;
            Transform l = _dancerAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform r = _dancerAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (l == null || r == null) return;
            float rootScale = Mathf.Abs(_dancerRoot.localScale.x);
            if (rootScale < 1e-4f) return;
            _shoulderUnit = Vector3.Distance(l.position, r.position) / rootScale;
        }

        Vector3 ToWorld(Vector2 vp) => _camera.ViewportToWorldPoint(new Vector3(vp.x, vp.y, _planeDistance));
        Vector3 AnchorToWorld(Vector2 vp) => _camera.ViewportToWorldPoint(new Vector3(vp.x, vp.y + _anchorYOffset, _planeDistance));

        void Update()
        {
            if (_pose == null || _dancerRoot == null || _camera == null) return;
            MeasureShoulderUnit();

            PoseResult r = _pose.Result;
            Vector3 targetPos;
            Vector3 targetScale;

            if (r.Valid && r.OverallConfidence >= _confidenceThreshold && _shoulderUnit > 0f)
            {
                Vector2 ls = r[Joint.LeftShoulder].Viewport;
                Vector2 rs = r[Joint.RightShoulder].Viewport;
                Vector2 lh = r[Joint.LeftHip].Viewport;
                Vector2 rh = r[Joint.RightHip].Viewport;

                Vector2 anchor = (ls + rs + lh + rh) * 0.25f;

                // Match the dancer's shoulder span (world) to the user's shoulder span on the plane.
                float userShoulderWorld = Vector3.Distance(ToWorld(ls), ToWorld(rs));
                float desired = Mathf.Clamp(userShoulderWorld / _shoulderUnit, _minScale, _maxScale);

                targetPos = AnchorToWorld(anchor);
                targetScale = Vector3.one * desired;
                Tracking = true;
            }
            else
            {
                targetPos = AnchorToWorld(_defaultAnchorViewport);
                targetScale = _dancerRoot.localScale; // hold size during the fallback
                Tracking = false;
            }

            float pt = 1f - Mathf.Exp(-_positionDamping * Time.deltaTime);
            float st = 1f - Mathf.Exp(-_scaleDamping * Time.deltaTime);
            _dancerRoot.position = Vector3.Lerp(_dancerRoot.position, targetPos, pt);
            _dancerRoot.localScale = Vector3.Lerp(_dancerRoot.localScale, targetScale, st);
        }
    }
}
