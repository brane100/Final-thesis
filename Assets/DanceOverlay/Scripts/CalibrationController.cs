using System.Collections;
using UnityEngine;

namespace DanceOverlay
{
    /// <summary>
    /// Captures a ~2s neutral pose to establish the user's baseline on-screen anchor
    /// (mid shoulders/hips) and scale (shoulder width), which the hybrid tracker uses
    /// to normalise position/scale to the user's height and distance from the camera.
    /// </summary>
    public class CalibrationController : MonoBehaviour
    {
        [SerializeField] float _duration = 2f;
        [SerializeField] float _minConfidence = 0.3f;

        PoseEstimator _pose;

        public bool HasBaseline { get; private set; }
        public bool IsCalibrating { get; private set; }
        public float Progress { get; private set; }
        public Vector2 BaselineAnchorViewport { get; private set; } = new Vector2(0.5f, 0.5f);
        public float BaselineShoulderWidth { get; private set; } = 0.2f;

        public void Init(PoseEstimator pose) => _pose = pose;

        public void Begin()
        {
            if (!IsCalibrating && _pose != null) StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            IsCalibrating = true;
            Progress = 0f;

            float elapsed = 0f;
            int samples = 0;
            Vector2 anchorSum = Vector2.zero;
            float widthSum = 0f;

            while (elapsed < _duration)
            {
                elapsed += Time.deltaTime;
                Progress = Mathf.Clamp01(elapsed / _duration);

                PoseResult r = _pose.Result;
                if (r.Valid && r.OverallConfidence >= _minConfidence)
                {
                    Vector2 ls = r[Joint.LeftShoulder].Viewport;
                    Vector2 rs = r[Joint.RightShoulder].Viewport;
                    Vector2 lh = r[Joint.LeftHip].Viewport;
                    Vector2 rh = r[Joint.RightHip].Viewport;

                    anchorSum += (ls + rs + lh + rh) * 0.25f;
                    widthSum += Vector2.Distance(ls, rs);
                    samples++;
                }
                yield return null;
            }

            if (samples > 0)
            {
                BaselineAnchorViewport = anchorSum / samples;
                BaselineShoulderWidth = Mathf.Max(0.05f, widthSum / samples);
                HasBaseline = true;
            }

            IsCalibrating = false;
            Progress = 1f;
        }
    }
}
