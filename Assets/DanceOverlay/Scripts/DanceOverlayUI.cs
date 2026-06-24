using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DanceOverlay
{
    /// <summary>
    /// Thin UI binder: populates the webcam device dropdown, wires playback/calibration/
    /// perf controls to the AppController + DancerController, and shows status + score.
    /// </summary>
    public class DanceOverlayUI : MonoBehaviour
    {
        [SerializeField] AppController _app;

        [Header("Status")]
        [SerializeField] TMP_Text _statusText;

        [Header("Device")]
        [SerializeField] TMP_Dropdown _deviceDropdown;

        [Header("Playback")]
        [SerializeField] Button _playPauseButton;
        [SerializeField] Button _restartButton;
        [SerializeField] Button _calibrateButton;
        [SerializeField] Toggle _slowMoToggle;
        [SerializeField] Toggle _loopToggle;
        [SerializeField, Range(0f, 1f)] float _slowMoSpeed = 0.4f;
        [SerializeField, Range(0f, 1f)] float _loopStart = 0.25f;
        [SerializeField, Range(0f, 1f)] float _loopEnd = 0.75f;

        [Header("Performance")]
        [SerializeField] Toggle _lowResToggle;
        [SerializeField] Slider _frameSkipSlider;

        DancerController Dancer => _app != null ? _app.Dancer : null;

        void Start()
        {
            PopulateDevices();

            if (_playPauseButton != null) _playPauseButton.onClick.AddListener(() => Dancer?.TogglePause());
            if (_restartButton != null) _restartButton.onClick.AddListener(() => Dancer?.Restart());
            if (_calibrateButton != null) _calibrateButton.onClick.AddListener(() => _app?.Calibrate());

            if (_slowMoToggle != null) _slowMoToggle.onValueChanged.AddListener(on => Dancer?.SetSpeed(on ? _slowMoSpeed : 1f));
            if (_loopToggle != null) _loopToggle.onValueChanged.AddListener(on => Dancer?.SetLoopSection(on, _loopStart, _loopEnd));

            if (_lowResToggle != null) _lowResToggle.onValueChanged.AddListener(OnLowRes);
            if (_frameSkipSlider != null) _frameSkipSlider.onValueChanged.AddListener(v => _app?.SetFrameSkip(Mathf.RoundToInt(v)));
        }

        void PopulateDevices()
        {
            if (_deviceDropdown == null) return;
            _deviceDropdown.ClearOptions();
            var options = new List<string>();
            foreach (WebCamDevice d in WebcamManager.Devices) options.Add(d.name);
            if (options.Count == 0) options.Add("No webcam");
            _deviceDropdown.AddOptions(options);
            _deviceDropdown.onValueChanged.AddListener(i => _app?.SelectDevice(i));
        }

        void OnLowRes(bool low)
        {
            if (_app == null) return;
            if (low) _app.SetResolution(640, 480);
            else _app.SetResolution(1280, 720);
            _app.SelectDevice(_deviceDropdown != null ? _deviceDropdown.value : 0); // restart with new res
        }

        void Update()
        {
            if (_statusText != null && _app != null)
            {
                string s = _app.StatusMessage;
                if (_app.Calibration != null && _app.Calibration.IsCalibrating)
                    s = $"Calibrating... {_app.Calibration.Progress * 100f:0}%";
                _statusText.text = s;
            }
        }
    }
}
