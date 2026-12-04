using UnityEngine;
using UnityEngine.UI;
using Perimeter.Core;
using Perimeter.Environment;
using Perimeter.Player;

namespace Perimeter.UI
{
    /// <summary>
    /// Sleep duration dialog with 1-12 hour slider and risk assessment.
    /// Ported directly from Godot's SleepDialog.
    /// </summary>
    public class SleepDialog : MonoBehaviour
    {
        [Header("Dialog Elements")]
        [SerializeField] private GameObject dialogPanel;
        [SerializeField] private Slider hoursSlider;
        [SerializeField] private Text hoursLabel;
        [SerializeField] private Button sleepButton;
        [SerializeField] private Button cancelButton;

        public static bool IsOpen { get; private set; }

        private int selectedHours = 8;
        private const int MaxSleepHours = 12;
        private float nextAvailabilityRefresh;

        private void OnEnable()
        {
            GameEvents.OnRequestSleepDialog += OpenDialog;
        }

        private void OnDisable()
        {
            GameEvents.OnRequestSleepDialog -= OpenDialog;
            IsOpen = false;
        }

        private void Start()
        {
            if (dialogPanel != null) dialogPanel.SetActive(false);

            if (hoursSlider != null)
            {
                hoursSlider.minValue = 1;
                hoursSlider.maxValue = 12;
                hoursSlider.value = selectedHours;
                hoursSlider.onValueChanged.AddListener(OnSliderChanged);
            }

            if (sleepButton != null) sleepButton.onClick.AddListener(ConfirmSleep);
            if (cancelButton != null) cancelButton.onClick.AddListener(CloseDialog);

            UpdateHoursLabel();
            UpdateSleepButtonState();
        }

        private void Update()
        {
            if (dialogPanel == null || !dialogPanel.activeSelf) return;
            if (Time.unscaledTime < nextAvailabilityRefresh) return;

            nextAvailabilityRefresh = Time.unscaledTime + 0.5f;

            int maxHours = GetMaxSleepHours();
            int sliderMax = Mathf.Max(1, maxHours);
            if (hoursSlider != null && !Mathf.Approximately(hoursSlider.maxValue, sliderMax))
            {
                hoursSlider.maxValue = sliderMax;
            }

            if (selectedHours > sliderMax)
            {
                selectedHours = sliderMax;
                if (hoursSlider != null) hoursSlider.SetValueWithoutNotify(selectedHours);
            }

            UpdateHoursLabel();
            UpdateSleepButtonState();
        }

        public void OpenDialog(GameObject bed)
        {
            RefreshSleepWindow();
            IsOpen = true;

            if (dialogPanel != null)
            {
                dialogPanel.SetActive(true);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public void CloseDialog()
        {
            IsOpen = false;

            if (dialogPanel != null)
            {
                dialogPanel.SetActive(false);
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void OnSliderChanged(float val)
        {
            selectedHours = Mathf.RoundToInt(val);
            UpdateHoursLabel();
            UpdateSleepButtonState();
        }

        private void RefreshSleepWindow()
        {
            int sliderMax = Mathf.Max(1, GetMaxSleepHours());
            if (hoursSlider != null)
            {
                hoursSlider.maxValue = sliderMax;
                selectedHours = Mathf.Clamp(selectedHours, 1, sliderMax);
                hoursSlider.SetValueWithoutNotify(selectedHours);
            }

            UpdateHoursLabel();
            UpdateSleepButtonState();
        }

        private void UpdateSleepButtonState()
        {
            if (sleepButton != null)
            {
                sleepButton.interactable = string.IsNullOrEmpty(GetSleepBlockReason(selectedHours));
            }
        }

        private int GetMaxSleepHours()
        {
            if (TimeManager.Instance == null) return MaxSleepHours;
            return GetMaxSleepHours(TimeManager.Instance.CurrentHour, TimeManager.Instance.CurrentPhase);
        }

        /// <summary>
        /// Latest allowed wake-up is 21:00, so a rest can never skip the night
        /// raid. Kept public/static so the gameplay verification suite can
        /// check the rule without entering play mode.
        /// </summary>
        public static int GetMaxSleepHours(float hour, DayPhase phase)
        {
            if (phase == DayPhase.NIGHT || hour >= 21f || hour < 5f)
            {
                return 0;
            }

            int hoursUntilNight = Mathf.FloorToInt(21f - hour);
            return Mathf.Clamp(hoursUntilNight, 0, MaxSleepHours);
        }

        private string GetSleepBlockReason(int hours)
        {
            if (TimeManager.Instance == null) return null;

            if (NightRaidManager.Instance != null && NightRaidManager.Instance.IsRaidActive)
            {
                return "Идёт ночной штурм — сначала отбейте атаку.";
            }

            if (TimeManager.Instance.CurrentPhase == DayPhase.NIGHT)
            {
                return "Ночью спать нельзя: мутанты идут на свет.";
            }

            int maxHours = GetMaxSleepHours();
            if (maxHours <= 0)
            {
                return "До ночи слишком мало времени. Переждите ночь на ногах.";
            }

            if (hours > maxHours)
            {
                return $"Сон до ночи невозможен. Сейчас можно спать не больше {maxHours} ч.";
            }

            return null;
        }

        private void UpdateHoursLabel()
        {
            if (hoursLabel == null) return;

            string text = $"Длительность сна: {selectedHours} ч. (Восстановит ~{selectedHours * 12}% сил)";
            string reason = GetSleepBlockReason(selectedHours);
            if (!string.IsNullOrEmpty(reason))
            {
                text += $"\n{reason}";
            }

            hoursLabel.text = text;
        }

        public void ConfirmSleep()
        {
            string reason = GetSleepBlockReason(selectedHours);
            if (!string.IsNullOrEmpty(reason))
            {
                GameEvents.TriggerNotification(reason);
                UpdateHoursLabel();
                UpdateSleepButtonState();
                return;
            }

            CloseDialog();

            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.SkipHours(selectedHours);
            }

            // Restore player vitals
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                PlayerStats stats = player.GetComponent<PlayerStats>();
                if (stats != null)
                {
                    stats.RestoreFatigue(selectedHours * 12.0f);
                    stats.Heal(selectedHours * 5.0f);
                }
            }

            Debug.Log($"[SleepDialog] Player rested for {selectedHours} hours.");
        }
    }
}
