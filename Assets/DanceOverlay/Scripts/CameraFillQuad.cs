using UnityEngine;

namespace DanceOverlay
{
    /// <summary>
    /// Keeps a quad positioned in front of the camera and scaled to exactly fill the
    /// view, so it works as a full-screen webcam background regardless of aspect ratio.
    /// Place the quad farther than the dancer's plane so the dancer renders in front.
    /// </summary>
    [ExecuteAlways]
    public class CameraFillQuad : MonoBehaviour
    {
        [SerializeField] Camera _camera;
        [Tooltip("Distance in front of the camera. Must exceed the dancer plane distance.")]
        [SerializeField] float _distance = 8f;

        void Reset() => _camera = Camera.main;

        void LateUpdate()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            Transform cam = _camera.transform;
            transform.position = cam.position + cam.forward * _distance;
            // Built-in Quad normal is -Z; aim +Z along camera.forward so the quad faces the camera.
            transform.rotation = Quaternion.LookRotation(cam.forward, cam.up);

            float h = 2f * _distance * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float w = h * _camera.aspect;
            transform.localScale = new Vector3(w, h, 1f);
        }
    }
}
