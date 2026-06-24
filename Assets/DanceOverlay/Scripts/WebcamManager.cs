using System.Collections;
using UnityEngine;

namespace DanceOverlay
{
    public enum WebcamStatus { Idle, RequestingPermission, Starting, Running, NoDevice, PermissionDenied, Error }

    /// <summary>
    /// Owns the WebCamTexture lifecycle: permission, device selection, start/stop.
    /// Cross-platform (Windows + macOS). On macOS standalone the OS permission prompt
    /// is triggered via Application.RequestUserAuthorization and needs the camera-usage
    /// description set in Player Settings.
    /// </summary>
    public class WebcamManager : MonoBehaviour
    {
        [SerializeField] int _requestedWidth = 1280;
        [SerializeField] int _requestedHeight = 720;
        [SerializeField] int _requestedFps = 30;

        public WebCamTexture Texture { get; private set; }
        public WebcamStatus Status { get; private set; } = WebcamStatus.Idle;
        public string Error { get; private set; }
        public int CurrentDeviceIndex { get; private set; } = -1;

        public static WebCamDevice[] Devices => WebCamTexture.devices;

        public bool IsReady =>
            Status == WebcamStatus.Running && Texture != null && Texture.width > 16;

        public bool HasNewFrame => Texture != null && Texture.didUpdateThisFrame;

        public void SetResolution(int width, int height)
        {
            _requestedWidth = width;
            _requestedHeight = height;
        }

        /// <summary>Request OS camera permission (no-op where not required), then leave Status ready to start.</summary>
        public IEnumerator RequestPermission()
        {
            Status = WebcamStatus.RequestingPermission;
            yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
            if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
            {
                Status = WebcamStatus.PermissionDenied;
                yield break;
            }
            if (Devices == null || Devices.Length == 0)
            {
                Status = WebcamStatus.NoDevice;
                yield break;
            }
            Status = WebcamStatus.Idle;
        }

        public void StartDevice(int index)
        {
            var devices = Devices;
            if (devices == null || devices.Length == 0)
            {
                Status = WebcamStatus.NoDevice;
                return;
            }
            index = Mathf.Clamp(index, 0, devices.Length - 1);
            Stop();
            try
            {
                Texture = new WebCamTexture(devices[index].name, _requestedWidth, _requestedHeight, _requestedFps);
                Texture.Play();
                CurrentDeviceIndex = index;
                Status = WebcamStatus.Starting;
            }
            catch (System.Exception e)
            {
                Error = e.Message;
                Status = WebcamStatus.Error;
            }
        }

        void Update()
        {
            if (Status == WebcamStatus.Starting && Texture != null && Texture.width > 16 && Texture.didUpdateThisFrame)
                Status = WebcamStatus.Running;
        }

        public void Stop()
        {
            if (Texture == null) return;
            if (Texture.isPlaying) Texture.Stop();
            Destroy(Texture);
            Texture = null;
            if (Status == WebcamStatus.Running || Status == WebcamStatus.Starting)
                Status = WebcamStatus.Idle;
        }

        void OnDestroy() => Stop();
    }
}
