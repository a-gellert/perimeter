using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Perimeter.Core;
using Perimeter.Mobile;

namespace Perimeter.UI
{
    /// <summary>
    /// Pause Menu triggered by [Escape].
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject settingsPanel;

        [Header("Buttons")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button saveButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button mainMenuButton;

        private bool isPaused = false;

        private void Start()
        {
            if (pausePanel != null) pausePanel.SetActive(false);

            if (PerimeterInput.IsMobile && settingsPanel != null)
            {
                settingsPanel.transform.localScale = Vector3.one * 0.85f;
            }

            if (resumeButton != null) resumeButton.onClick.AddListener(ResumeGame);
            if (saveButton != null) saveButton.onClick.AddListener(SaveCurrentGame);
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(QuitToMainMenu);
        }

        private void Update()
        {
            if (GameUIRoot.Instance != null && GameUIRoot.Instance.IsModalOpen)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (settingsPanel != null && settingsPanel.activeSelf)
                {
                    settingsPanel.SetActive(false);
                }
                else
                {
                    TogglePause();
                }
            }
        }

        public void TogglePause()
        {
            isPaused = !isPaused;
            Time.timeScale = isPaused ? 0f : 1f;

            if (pausePanel != null) pausePanel.SetActive(isPaused);

            Cursor.lockState = isPaused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = isPaused;
        }

        public void ResumeGame()
        {
            isPaused = false;
            Time.timeScale = 1f;
            if (pausePanel != null) pausePanel.SetActive(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void SaveCurrentGame()
        {
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.SaveGame(1); // Manual Slot 1
                Debug.Log("[PauseMenu] Game saved manually to Slot 1.");
            }
        }

        public void OpenSettings()
        {
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        public void QuitToMainMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(0); // Main Menu
        }
    }
}
