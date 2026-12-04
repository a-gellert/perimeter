using UnityEngine;

namespace Perimeter.Core
{
    /// <summary>
    /// Settings Manager for Audio, Graphics, and Controls.
    /// Uses PlayerPrefs for persistence across sessions.
    /// </summary>
    public class SettingsManager : MonoBehaviour
    {
        public static SettingsManager Instance { get; private set; }

        public float MasterVolume { get; private set; } = 1.0f;
        public float MusicVolume { get; private set; } = 0.8f;
        public float SFXVolume { get; private set; } = 1.0f;
        public float MouseSensitivity { get; private set; } = 2.0f;
        public bool Fullscreen { get; private set; } = true;
        public bool VSync { get; private set; } = true;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            LoadSettings();
        }

        public void LoadSettings()
        {
            MasterVolume = PlayerPrefs.GetFloat("Settings_MasterVol", 1.0f);
            MusicVolume = PlayerPrefs.GetFloat("Settings_MusicVol", 0.8f);
            SFXVolume = PlayerPrefs.GetFloat("Settings_SFXVol", 1.0f);
            MouseSensitivity = PlayerPrefs.GetFloat("Settings_MouseSens", 2.0f);
            Fullscreen = PlayerPrefs.GetInt("Settings_Fullscreen", 1) == 1;
            VSync = PlayerPrefs.GetInt("Settings_VSync", 1) == 1;

            ApplySettings();
        }

        public void SaveSettings()
        {
            PlayerPrefs.SetFloat("Settings_MasterVol", MasterVolume);
            PlayerPrefs.SetFloat("Settings_MusicVol", MusicVolume);
            PlayerPrefs.SetFloat("Settings_SFXVol", SFXVolume);
            PlayerPrefs.SetFloat("Settings_MouseSens", MouseSensitivity);
            PlayerPrefs.SetInt("Settings_Fullscreen", Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt("Settings_VSync", VSync ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void SetAudio(float master, float music, float sfx)
        {
            MasterVolume = master;
            MusicVolume = music;
            SFXVolume = sfx;
            AudioListener.volume = MasterVolume;
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SetSfxVolume(sfx);
                AudioManager.Instance.SetMusicVolume(music);
            }
            SaveSettings();
        }

        public void SetMouseSensitivity(float sens)
        {
            MouseSensitivity = sens;
            SaveSettings();
        }

        public void SetGraphics(bool fullscreen, bool vsync)
        {
            Fullscreen = fullscreen;
            VSync = vsync;
            ApplySettings();
            SaveSettings();
        }

        private void ApplySettings()
        {
            Screen.fullScreen = Fullscreen;
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            AudioListener.volume = MasterVolume;

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SetSfxVolume(SFXVolume);
                AudioManager.Instance.SetMusicVolume(MusicVolume);
            }
        }
    }
}
