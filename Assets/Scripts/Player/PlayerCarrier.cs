using UnityEngine;
using Perimeter.Core;

namespace Perimeter.Player
{
    /// <summary>
    /// Displays physical log models carried on the player's shoulder (up to 3).
    /// Listens to GameEvents.OnLogsCarriedChanged.
    /// </summary>
    public class PlayerCarrier : MonoBehaviour
    {
        [Header("Shoulder Log Meshes")]
        [SerializeField] private GameObject[] logVisuals;

        private void OnEnable()
        {
            GameEvents.OnLogsCarriedChanged += UpdateLogVisuals;
        }

        private void OnDisable()
        {
            GameEvents.OnLogsCarriedChanged -= UpdateLogVisuals;
        }

        private void Start()
        {
            if (EconomyManager.Instance != null)
            {
                UpdateLogVisuals(EconomyManager.Instance.PlayerLogs, EconomyManager.Instance.MaxShoulderLogs);
            }
        }

        public void UpdateLogVisuals(int count, int maxCapacity)
        {
            if (logVisuals == null) return;

            for (int i = 0; i < logVisuals.Length; i++)
            {
                if (logVisuals[i] != null)
                {
                    logVisuals[i].SetActive(i < count);
                }
            }
        }
    }
}
