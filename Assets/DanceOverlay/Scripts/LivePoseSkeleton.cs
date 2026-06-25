using UnityEngine;

namespace DanceOverlay
{
    /// <summary>
    /// Draws a glowing skeleton locked 1:1 to the user's live detected pose. Each frame it
    /// reads the 17 MoveNet landmarks (already in mirrored display-viewport space) and places
    /// a joint sphere on every confident keypoint plus a limb capsule on every bone, projected
    /// onto a plane at <see cref="_planeDistance"/> so it composites over the webcam exactly on
    /// the user's body. Rendered in a distinct colour so it reads apart from the reference dancer.
    /// Markers below the confidence threshold are hidden rather than snapping to (0,0).
    /// </summary>
    public class LivePoseSkeleton : MonoBehaviour
    {
        [SerializeField] Camera _camera;
        [SerializeField] PoseEstimator _pose;
        [SerializeField] Material _glowMaterial;
        [Tooltip("Distance from the camera to the plane the skeleton is drawn on (match the dancer).")]
        [SerializeField] float _planeDistance = 4f;
        [SerializeField] float _minConfidence = 0.3f;
        [SerializeField] float _jointRadius = 0.045f;
        [SerializeField] float _limbRadius = 0.028f;
        [SerializeField] Color _color = new Color(0.1f, 0.85f, 1f);

        static readonly int MatchColorId = Shader.PropertyToID("_MatchColor");

        // Bone as a pair of endpoints; an endpoint is either a real joint or a virtual midpoint.
        enum Pt { Nose, LEye, REye, LEar, REar, LSho, RSho, LElb, RElb, LWri, RWri, LHip, RHip, LKne, RKne, LAnk, RAnk, MidSho, MidHip }

        struct Bone { public Pt a, b; public Transform t; public Bone(Pt a, Pt b) { this.a = a; this.b = b; t = null; } }

        static readonly Bone[] Bones =
        {
            new Bone(Pt.LSho, Pt.RSho),
            new Bone(Pt.MidSho, Pt.MidHip),   // spine
            new Bone(Pt.Nose, Pt.MidSho),     // neck
            new Bone(Pt.LSho, Pt.LElb), new Bone(Pt.LElb, Pt.LWri),
            new Bone(Pt.RSho, Pt.RElb), new Bone(Pt.RElb, Pt.RWri),
            new Bone(Pt.LHip, Pt.RHip),
            new Bone(Pt.LSho, Pt.LHip), new Bone(Pt.RSho, Pt.RHip),
            new Bone(Pt.LHip, Pt.LKne), new Bone(Pt.LKne, Pt.LAnk),
            new Bone(Pt.RHip, Pt.RKne), new Bone(Pt.RKne, Pt.RAnk),
            new Bone(Pt.Nose, Pt.LEye), new Bone(Pt.Nose, Pt.REye),
            new Bone(Pt.LEye, Pt.LEar), new Bone(Pt.REye, Pt.REar),
        };

        Transform[] _joints;          // one sphere per real Joint (17)
        Bone[] _bones;
        MaterialPropertyBlock _mpb;

        public void Init(PoseEstimator pose, Camera cam)
        {
            _pose = pose;
            if (cam != null) _camera = cam;
        }

        void Awake()
        {
            if (_camera == null) _camera = Camera.main;
            _mpb = new MaterialPropertyBlock();
            _mpb.SetColor(MatchColorId, _color);

            _joints = new Transform[PoseResult.JointCount];
            for (int i = 0; i < _joints.Length; i++)
                _joints[i] = MakePrimitive(PrimitiveType.Sphere, "joint_" + (Joint)i).transform;

            _bones = (Bone[])Bones.Clone();
            for (int i = 0; i < _bones.Length; i++)
                _bones[i].t = MakePrimitive(PrimitiveType.Capsule, "bone_" + _bones[i].a + "_" + _bones[i].b).transform;
        }

        GameObject MakePrimitive(PrimitiveType type, string name)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<Renderer>();
            if (_glowMaterial != null) r.sharedMaterial = _glowMaterial;
            r.SetPropertyBlock(_mpb);
            go.SetActive(false);
            return go;
        }

        void LateUpdate()
        {
            if (_pose == null || _camera == null) { HideAll(); return; }
            PoseResult r = _pose.Result;
            if (r == null || !r.Valid) { HideAll(); return; }

            // Joint spheres.
            for (int i = 0; i < _joints.Length; i++)
            {
                if (r.Landmarks[i].Confidence >= _minConfidence)
                {
                    _joints[i].position = ToWorld(r.Landmarks[i].Viewport);
                    _joints[i].localScale = Vector3.one * (_jointRadius * 2f);
                    if (!_joints[i].gameObject.activeSelf) _joints[i].gameObject.SetActive(true);
                }
                else if (_joints[i].gameObject.activeSelf) _joints[i].gameObject.SetActive(false);
            }

            // Bone capsules.
            foreach (Bone bone in _bones)
            {
                if (TryPoint(r, bone.a, out Vector3 a) && TryPoint(r, bone.b, out Vector3 b))
                {
                    PlaceCapsule(bone.t, a, b);
                    if (!bone.t.gameObject.activeSelf) bone.t.gameObject.SetActive(true);
                }
                else if (bone.t.gameObject.activeSelf) bone.t.gameObject.SetActive(false);
            }
        }

        void PlaceCapsule(Transform t, Vector3 a, Vector3 b)
        {
            Vector3 dir = b - a;
            float len = dir.magnitude;
            t.position = (a + b) * 0.5f;
            t.rotation = len > 1e-5f ? Quaternion.FromToRotation(Vector3.up, dir / len) : Quaternion.identity;
            // Default capsule is 2 units tall end-to-end at scale 1 -> y scale = len/2.
            t.localScale = new Vector3(_limbRadius * 2f, len * 0.5f, _limbRadius * 2f);
        }

        bool TryPoint(PoseResult r, Pt p, out Vector3 world)
        {
            switch (p)
            {
                case Pt.MidSho: return TryMid(r, Joint.LeftShoulder, Joint.RightShoulder, out world);
                case Pt.MidHip: return TryMid(r, Joint.LeftHip, Joint.RightHip, out world);
                default:
                    Joint j = (Joint)(int)p; // Pt.Nose..Pt.RAnk map 1:1 to Joint 0..16
                    if (r.Landmarks[(int)j].Confidence >= _minConfidence)
                    {
                        world = ToWorld(r.Landmarks[(int)j].Viewport);
                        return true;
                    }
                    world = default;
                    return false;
            }
        }

        bool TryMid(PoseResult r, Joint a, Joint b, out Vector3 world)
        {
            if (r.IsConfident(a, _minConfidence) && r.IsConfident(b, _minConfidence))
            {
                world = (ToWorld(r[a].Viewport) + ToWorld(r[b].Viewport)) * 0.5f;
                return true;
            }
            world = default;
            return false;
        }

        Vector3 ToWorld(Vector2 vp) => _camera.ViewportToWorldPoint(new Vector3(vp.x, vp.y, _planeDistance));

        void HideAll()
        {
            if (_joints != null)
                foreach (var j in _joints) if (j != null && j.gameObject.activeSelf) j.gameObject.SetActive(false);
            if (_bones != null)
                foreach (var b in _bones) if (b.t != null && b.t.gameObject.activeSelf) b.t.gameObject.SetActive(false);
        }
    }
}
