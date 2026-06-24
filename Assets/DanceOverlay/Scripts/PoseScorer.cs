using System.Collections.Generic;
using UnityEngine;

namespace DanceOverlay
{
    /// <summary>
    /// Scores how well the live user's pose matches the reference dancer by comparing
    /// joint ANGLES (not raw positions), which is invariant to position and scale.
    /// Live angles come from the detected landmarks; reference angles come from the
    /// dancer's Humanoid bones projected into the same viewport space, so the two are
    /// compared apples-to-apples. Scoring is gated off during the tracking fallback so a
    /// low-confidence frame never produces a false "red".
    /// </summary>
    public class PoseScorer : MonoBehaviour
    {
        [SerializeField] Camera _camera;
        [SerializeField] float _minConfidence = 0.3f;
        [Tooltip("Angle difference (degrees) at which a joint scores 0.")]
        [SerializeField] float _angleToleranceDeg = 45f;
        [SerializeField] int _smoothWindow = 5;

        PoseEstimator _pose;
        DancerController _dancer;
        HybridAnchorController _anchor;

        readonly Queue<float> _window = new Queue<float>();
        float _aspect = 1f;

        /// <summary>Smoothed match score in 0..1.</summary>
        public float Score { get; private set; }
        /// <summary>False when scoring is unavailable this frame (fallback / not enough joints).</summary>
        public bool Valid { get; private set; }

        struct AngleDef
        {
            public Joint la, lb, lc;                  // live (landmark) triplet, vertex at lb
            public HumanBodyBones ra, rb, rc;         // reference (bone) triplet, vertex at rb
        }

        AngleDef[] _defs;

        public void Init(PoseEstimator pose, DancerController dancer, HybridAnchorController anchor)
        {
            _pose = pose;
            _dancer = dancer;
            _anchor = anchor;
            if (_camera == null) _camera = Camera.main;
        }

        void Awake()
        {
            if (_camera == null) _camera = Camera.main;
            BuildDefs();
        }

        void BuildDefs()
        {
            _defs = new[]
            {
                Def(Joint.LeftShoulder, Joint.LeftElbow, Joint.LeftWrist,   HumanBodyBones.LeftUpperArm,  HumanBodyBones.LeftLowerArm,  HumanBodyBones.LeftHand),
                Def(Joint.RightShoulder, Joint.RightElbow, Joint.RightWrist, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand),
                Def(Joint.LeftHip, Joint.LeftShoulder, Joint.LeftElbow,      HumanBodyBones.LeftUpperLeg,  HumanBodyBones.LeftUpperArm,  HumanBodyBones.LeftLowerArm),
                Def(Joint.RightHip, Joint.RightShoulder, Joint.RightElbow,   HumanBodyBones.RightUpperLeg, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm),
                Def(Joint.LeftHip, Joint.LeftKnee, Joint.LeftAnkle,          HumanBodyBones.LeftUpperLeg,  HumanBodyBones.LeftLowerLeg,  HumanBodyBones.LeftFoot),
                Def(Joint.RightHip, Joint.RightKnee, Joint.RightAnkle,       HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot),
                Def(Joint.LeftShoulder, Joint.LeftHip, Joint.LeftKnee,       HumanBodyBones.LeftUpperArm,  HumanBodyBones.LeftUpperLeg,  HumanBodyBones.LeftLowerLeg),
                Def(Joint.RightShoulder, Joint.RightHip, Joint.RightKnee,    HumanBodyBones.RightUpperArm, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg),
            };
        }

        static AngleDef Def(Joint la, Joint lb, Joint lc, HumanBodyBones ra, HumanBodyBones rb, HumanBodyBones rc)
            => new AngleDef { la = la, lb = lb, lc = lc, ra = ra, rb = rb, rc = rc };

        void Update()
        {
            if (_pose == null || _dancer == null || _dancer.Animator == null) return;

            // During the reference fallback we deliberately do NOT score (avoids false red).
            if (_anchor != null && !_anchor.Tracking)
            {
                Valid = false;
                return;
            }

            PoseResult r = _pose.Result;
            if (!r.Valid)
            {
                Valid = false;
                return;
            }

            _aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1f;

            float sum = 0f;
            int n = 0;
            foreach (AngleDef d in _defs)
            {
                if (!TryLiveAngle(r, d, out float live)) continue;
                if (!TryRefAngle(d, out float reference)) continue;

                float diff = Mathf.Abs(live - reference);
                float s = Mathf.Clamp01(1f - diff / _angleToleranceDeg);
                sum += s;
                n++;
            }

            if (n == 0)
            {
                Valid = false;
                return;
            }

            float raw = sum / n;
            _window.Enqueue(raw);
            while (_window.Count > Mathf.Max(1, _smoothWindow)) _window.Dequeue();

            float avg = 0f;
            foreach (float v in _window) avg += v;
            Score = avg / _window.Count;
            Valid = true;
        }

        bool TryLiveAngle(PoseResult r, AngleDef d, out float angle)
        {
            angle = 0f;
            if (!r.IsConfident(d.la, _minConfidence) || !r.IsConfident(d.lb, _minConfidence) || !r.IsConfident(d.lc, _minConfidence))
                return false;

            Vector2 a = Aspect(r[d.la].Viewport);
            Vector2 b = Aspect(r[d.lb].Viewport);
            Vector2 c = Aspect(r[d.lc].Viewport);
            angle = Vector2.Angle(a - b, c - b);
            return true;
        }

        bool TryRefAngle(AngleDef d, out float angle)
        {
            angle = 0f;
            Animator anim = _dancer.Animator;
            Transform ta = anim.GetBoneTransform(d.ra);
            Transform tb = anim.GetBoneTransform(d.rb);
            Transform tc = anim.GetBoneTransform(d.rc);
            if (ta == null || tb == null || tc == null) return false;

            Vector2 a = Aspect(WorldToViewport(ta.position));
            Vector2 b = Aspect(WorldToViewport(tb.position));
            Vector2 c = Aspect(WorldToViewport(tc.position));
            angle = Vector2.Angle(a - b, c - b);
            return true;
        }

        Vector2 WorldToViewport(Vector3 world)
        {
            Vector3 vp = _camera.WorldToViewportPoint(world);
            return new Vector2(vp.x, vp.y);
        }

        // Undo viewport's square normalisation so angles are computed in true screen proportions.
        Vector2 Aspect(Vector2 vp) => new Vector2(vp.x * _aspect, vp.y);
    }
}
