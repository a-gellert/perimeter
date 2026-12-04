using UnityEngine;
using UnityEngine.SceneManagement;
using Perimeter.UI;

namespace Perimeter.Core
{
    /// <summary>
    /// Run-level flow: player death, reload, ending hand-off and return to menu.
    /// Keeps scene transitions in one place so UI buttons do not duplicate logic.
    /// </summary>
    public class GameFlowController : MonoBehaviour
    {
        public static GameFlowController Instance { get; private set; }

        public bool IsBlocking { get; private set; }

        private bool deathHandled;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerDied += HandlePlayerDied;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerDied -= HandlePlayerDied;
        }

        private void HandlePlayerDied()
        {
            if (deathHandled) return;
            deathHandled = true;
            IsBlocking = true;

            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (GameUIRoot.Instance != null)
            {
                GameUIRoot.Instance.ShowDeathScreen();
            }
            else
            {
                Debug.LogWarning("[GameFlow] Player died, but no GameUIRoot is present in the scene.");
            }
        }

        /// <summary>Loads the most recent save (autosave at dawn or a manual slot).</summary>
        public void LoadLastSave()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            int slot = SaveManager.GetNewestSaveSlot();
            if (slot < 0)
            {
                RestartRun();
                return;
            }

            SaveManager.RequestLoad(slot);
            ReloadGameplayScene();
        }

        /// <summary>Starts a clean run, ignoring any existing save until the next autosave.</summary>
        public void RestartRun()
        {
            Time.timeScale = 1f;
            SaveManager.StartNewRun();
            ReloadGameplayScene();
        }

        public void ContinueAfterEnding()
        {
            IsBlocking = false;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (GameUIRoot.Instance != null)
            {
                GameUIRoot.Instance.HideEndingScreen();
            }
        }

        public void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SaveManager.CancelPendingLoad();
            SceneManager.LoadScene(0);
        }

        private static void ReloadGameplayScene()
        {
            Scene active = SceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(active.name) && active.name == "Main")
            {
                SceneManager.LoadScene("Main");
                return;
            }

            int buildIndex = active.buildIndex;
            SceneManager.LoadScene(buildIndex >= 0 ? buildIndex : 1);
        }
    }
}
