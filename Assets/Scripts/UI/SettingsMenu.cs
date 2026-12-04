using UnityEngine;
using UnityEngine.UI;
using Perimeter.Core;

namespace Perimeter.UI
{
    /// <summary>
    /// Settings menu UI (Volume, Mouse Sensitivity, Fullscreen, VSync).
    /// The panel is deactivated between uses; values are refreshed every time it opens.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        [Header("Audio Sliders")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;

        [Header("Control Sliders")]
        [SerializeField] private Slider mouseSensSlider;

        [Header("Graphics Toggles")]
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private Toggle vsyncToggle;

        [Header("Navigation")]
        [SerializeField] private Button closeButton;

        private bool listenersWired;

        private void Awake()
        {
            WireListeners();
        }

        private void OnEnable()
        {
            RefreshValues();
        }

        private void WireListeners()
        {
            if (listenersWired) return;
            listenersWired = true;

            if (masterVolumeSlider != null) masterVolumeSlider.onValueChanged.AddListener(OnAudioChanged);
            if (musicVolumeSlider != null) musicVolumeSlider.onValueChanged.AddListener(OnAudioChanged);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.AddListener(OnAudioChanged);
            if (mouseSensSlider != null) mouseSensSlider.onValueChanged.AddListener(OnSensChanged);
            if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(OnGraphicsChanged);
            if (vsyncToggle != null) vsyncToggle.onValueChanged.AddListener(OnGraphicsChanged);

            if (closeButton != null) closeButton.onClick.AddListener(Close);
        }

        private void RefreshValues()
        {
            if (SettingsManager.Instance == null) return;

            if (masterVolumeSlider != null) masterVolumeSlider.SetValueWithoutNotify(SettingsManager.Instance.MasterVolume);
            if (musicVolumeSlider != null) musicVolumeSlider.SetValueWithoutNotify(SettingsManager.Instance.MusicVolume);
            if (sfxVolumeSlider != null) sfxVolumeSlider.SetValueWithoutNotify(SettingsManager.Instance.SFXVolume);
            if (mouseSensSlider != null) mouseSensSlider.SetValueWithoutNotify(SettingsManager.Instance.MouseSensitivity);
            if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(SettingsManager.Instance.Fullscreen);
            if (vsyncToggle != null) vsyncToggle.SetIsOnWithoutNotify(SettingsManager.Instance.VSync);
        }

        public void Open()
        {
            gameObject.SetActive(true);
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        private void OnAudioChanged(float _)
        {
            if (SettingsManager.Instance == null) return;

            float master = masterVolumeSlider != null ? masterVolumeSlider.value : SettingsManager.Instance.MasterVolume;
            float music = musicVolumeSlider != null ? musicVolumeSlider.value : SettingsManager.Instance.MusicVolume;
            float sfx = sfxVolumeSlider != null ? sfxVolumeSlider.value : SettingsManager.Instance.SFXVolume;

            SettingsManager.Instance.SetAudio(master, music, sfx);
        }

        private void OnSensChanged(float val)
        {
            if (SettingsManager.Instance != null)
            {
                SettingsManager.Instance.SetMouseSensitivity(val);
            }
        }

        private void OnGraphicsChanged(bool _)
        {
            if (SettingsManager.Instance == null) return;

            bool fullscreen = fullscreenToggle != null ? fullscreenToggle.isOn : SettingsManager.Instance.Fullscreen;
            bool vsync = vsyncToggle != null ? vsyncToggle.isOn : SettingsManager.Instance.VSync;

            SettingsManager.Instance.SetGraphics(fullscreen, vsync);
        }
    }
}
