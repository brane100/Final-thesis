using UnityEngine;

namespace DanceOverlay
{
    /// <summary>
    /// Draws a glowing skeleton locked 1:1 to the user's live BlazePose detection (33
    /// landmarks incl. hands, feet and face). Each frame it places a joint sphere on every
    /// confident keypoint and a limb capsule on every connection, projected onto a plane at
    /// <see cref="_planeDistance"/> so it composites over the webcam exactly on the user's
    /// body. Rendered in a distinct colour so it reads apart from the reference dancer.
    /// </summary>
    public class LivePoseSkeleton : MonoBehaviour
    {
        [SerializeField] Camera _camera;
        [SerializeField] PoseEstimator _pose;
        [SerializeField] Material _glowMaterial;
        [Tooltip("Distance from the camera to the plane the skeleton is drawn on (match the dancer).")]
        [SerializeField] float _planeDistance = 4f;
        [SerializeField] float _minConfidence = 0.3f;
        [Tooltip("Hysteresis: a shown joint only hides once confidence drops below minConfidence*this. Stops blinking.")]
        [SerializeField, Range(0.1f, 1f)] float _hideFactor = 0.6f;
        [SerializeField] float _jointRadius = 0.07f;
        [SerializeField] float _limbRadius = 0.05f;
        [SerializeField] Color _color = new Color(0.1f, 0.85f, 1f);

        static readonly int MatchColorId = Shader.PropertyToID("_MatchColor");

        // MediaPipe Pose 33-landmark connections.
        static readonly int[,] Connections =
        {
            // face
            {0,1},{1,2},{2,3},{3,7}, {0,4},{4,5},{5,6},{6,8}, {9,10},
            // torso
            {11,12},{11,23},{12,24},{23,24},
            // left arm + hand
            {11,13},{13,15},{15,17},{15,19},{15,21},{17,19},
            // right arm + hand
            {12,14},{14,16},{16,18},{16,20},{16,22},{18,20},
            // left leg + foot
            {23,25},{25,27},{27,29},{29,31},{27,31},
            // right leg + foot
            {24,26},{26,28},{28,30},{30,32},{28,32},
        };

        Transform[] _joints;
        Transform[] _bones;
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

            _bones = new Transform[Connections.GetLength(0)];
            for (int i = 0; i < _bones.Length; i++)
                _bones[i] = MakePrimitive(PrimitiveType.Capsule, "bone_" + Connections[i, 0] + "_" + Connections[i, 1]).transform;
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

            for (int i = 0; i < _joints.Length; i++)
            {
                if (Show(_joints[i], r.Landmarks[i].Confidence))
                {
                    _joints[i].position = ToWorld(r.Landmarks[i].Viewport);
                    _joints[i].localScale = Vector3.one * (_jointRadius * 2f);
                    SetActive(_joints[i], true);
                }
                else SetActive(_joints[i], false);
            }

            for (int i = 0; i < _bones.Length; i++)
            {
                int a = Connections[i, 0], b = Connections[i, 1];
                float conf = Mathf.Min(r.Landmarks[a].Confidence, r.Landmarks[b].Confidence);
                if (Show(_bones[i], conf))
                {
                    PlaceCapsule(_bones[i], ToWorld(r.Landmarks[a].Viewport), ToWorld(r.Landmarks[b].Viewport));
                    SetActive(_bones[i], true);
                }
                else SetActive(_bones[i], false);
            }
        }

        // Hysteresis: hide threshold is lower than show threshold so markers stop blinking.
        bool Show(Transform t, float conf)
        {
            float threshold = t.gameObject.activeSelf ? _minConfidence * _hideFactor : _minConfidence;
            return conf >= threshold;
        }

        void PlaceCapsule(Transform t, Vector3 a, Vector3 b)
        {
            Vector3 dir = b - a;
            float len = dir.magnitude;
            t.position = (a + b) * 0.5f;
            t.rotation = len > 1e-5f ? Quaternion.FromToRotation(Vector3.up, dir / len) : Quaternion.identity;
            t.localScale = new Vector3(_limbRadius * 2f, len * 0.5f, _limbRadius * 2f);
        }

        Vector3 ToWorld(Vector2 vp) => _camera.ViewportToWorldPoint(new Vector3(vp.x, vp.y, _planeDistance));

        static void SetActive(Transform t, bool on)
        {
            if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }

        void HideAll()
        {
            if (_joints != null) foreach (var j in _joints) if (j != null) SetActive(j, false);
            if (_bones != null) foreach (var b in _bones) if (b != null) SetActive(b, false);
        }
    }
}
