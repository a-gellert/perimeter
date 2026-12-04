using UnityEngine;
using UnityEngine.UI;
using Perimeter.Core;

namespace Perimeter.UI
{
    /// <summary>
    /// Comprehensive HUD controller for Perimeter.
    /// Displays Player HP/Stamina/Hunger, Carried Logs, Time/Day/Phase, Current Zone,
    /// Weapon Ammo, Context Interaction prompt, and Breach Alarm banner.
    /// Ported directly from Godot's HUDController.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Vitals Elements")]
        [SerializeField] private Slider hpSlider;
        [SerializeField] private Slider staminaSlider;
        [SerializeField] private Slider hungerSlider;
        [SerializeField] private Text hpText;
        [SerializeField] private Text staminaText;

        [Header("Status & Resources")]
        [SerializeField] private Text logsCarriedText;
        [SerializeField] private Text timeDayText;
        [SerializeField] private Text zoneNameText;
        [SerializeField] private Text weaponAmmoText;
        [SerializeField] private Text interactionPromptText;

        [Header("Banners & Warnings")]
        [SerializeField] private GameObject alarmBanner;
        [SerializeField] private Text alarmText;
        [SerializeField] private GameObject architectPillButton;

        private bool isArchitectMode = false;

        private int lastHpInt = int.MinValue;
        private int lastStaminaInt = int.MinValue;
        private string lastAmmoText;
        private string currentWeaponName = "Топор";

        private Image damageOverlay;
        private float damageFlash;
        private float currentHp = 100f;
        private float lowHealthTimer;
        private Text hitMarker;
        private float hitMarkerTimer;
        private const float HitMarkerDuration = 0.18f;

        private void OnEnable()
        {
            GameEvents.OnStatsUpdated += HandleStatsUpdated;
            GameEvents.OnLogsCarriedChanged += HandleLogsCarriedChanged;
            GameEvents.OnTimeUpdated += HandleTimeUpdated;
            GameEvents.OnZoneEntered += HandleZoneEntered;
            GameEvents.OnContextActionUpdated += HandleContextActionUpdated;
            GameEvents.OnResourceChanged += HandleResourceChanged;
            GameEvents.OnBreachAlarmTriggered += HandleBreachAlarm;
            GameEvents.OnNightRaidStarted += HandleNightRaidStarted;
            GameEvents.OnNightRaidEnded += HandleNightRaidEnded;
            GameEvents.OnCameraModeChanged += HandleCameraModeChanged;
            GameEvents.OnPlayerDamaged += HandlePlayerDamaged;
            GameEvents.OnWeaponChanged += HandleWeaponChanged;
            GameEvents.OnHitConfirmed += HandleHitConfirmed;
        }

        private void OnDisable()
        {
            GameEvents.OnStatsUpdated -= HandleStatsUpdated;
            GameEvents.OnLogsCarriedChanged -= HandleLogsCarriedChanged;
            GameEvents.OnTimeUpdated -= HandleTimeUpdated;
            GameEvents.OnZoneEntered -= HandleZoneEntered;
            GameEvents.OnContextActionUpdated -= HandleContextActionUpdated;
            GameEvents.OnResourceChanged -= HandleResourceChanged;
            GameEvents.OnBreachAlarmTriggered -= HandleBreachAlarm;
            GameEvents.OnNightRaidStarted -= HandleNightRaidStarted;
            GameEvents.OnNightRaidEnded -= HandleNightRaidEnded;
            GameEvents.OnCameraModeChanged -= HandleCameraModeChanged;
            GameEvents.OnPlayerDamaged -= HandlePlayerDamaged;
            GameEvents.OnWeaponChanged -= HandleWeaponChanged;
            GameEvents.OnHitConfirmed -= HandleHitConfirmed;
        }

        private void Start()
        {
            if (alarmBanner != null) alarmBanner.SetActive(false);
            if (interactionPromptText != null) interactionPromptText.text = string.Empty;

            ConfigureRaycastTargets();
            BuildDamageOverlay();
            BuildHitMarker();
            WireTabletButton();
            RepositionTabletButton();
            RefreshAmmo();
            UpdateTabletButtonVisibility();
        }

        private void RepositionTabletButton()
        {
            // The scene-authored pill overlaps the progression panel in the
            // top-right corner. Park it above the weapon panel instead so both
            // stay readable on any resolution.
            if (architectPillButton == null) return;

            RectTransform rect = architectPillButton.GetComponent<RectTransform>();
            if (rect == null) return;

            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-25f, 117f);
            rect.sizeDelta = new Vector2(170f, 38f);

            // The weapon panel carries the slot name plus two ammo rows. Give
            // it enough room on the bottom-right instead of clipping the text.
            if (weaponAmmoText != null)
            {
                RectTransform panel = weaponAmmoText.transform.parent as RectTransform;
                if (panel != null)
                {
                    panel.sizeDelta = new Vector2(300f, 80f);
                }
            }
        }

        private void BuildDamageOverlay()
        {
            if (damageOverlay != null) return;

            var overlayGo = new GameObject("DamageOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            overlayGo.transform.SetParent(transform, false);
            overlayGo.transform.SetAsFirstSibling();

            RectTransform rect = (RectTransform)overlayGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            damageOverlay = overlayGo.GetComponent<Image>();
            damageOverlay.color = new Color(0.72f, 0.08f, 0.05f, 0f);
            damageOverlay.raycastTarget = false;
        }

        private void Update()
        {
            UpdateDamageOverlay();
            UpdateHitMarker();
        }

        private void BuildHitMarker()
        {
            if (hitMarker != null) return;

            var markerGo = new GameObject("HitMarker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            markerGo.transform.SetParent(transform, false);

            RectTransform rect = (RectTransform)markerGo.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 0f);
            rect.sizeDelta = new Vector2(56f, 56f);

            hitMarker = markerGo.GetComponent<Text>();
            hitMarker.text = "✕";
            hitMarker.fontSize = 30;
            hitMarker.fontStyle = FontStyle.Bold;
            hitMarker.alignment = TextAnchor.MiddleCenter;
            hitMarker.raycastTarget = false;
            hitMarker.horizontalOverflow = HorizontalWrapMode.Overflow;
            hitMarker.verticalOverflow = VerticalWrapMode.Overflow;
            hitMarker.color = new Color(1f, 0.92f, 0.55f, 0f);

            Text fontSource = hpText != null ? hpText : GetComponentInChildren<Text>(true);
            if (fontSource != null) hitMarker.font = fontSource.font;
        }

        private void HandleHitConfirmed(bool killed)
        {
            if (hitMarker == null) return;

            hitMarkerTimer = HitMarkerDuration;
            hitMarker.color = killed
                ? new Color(1f, 0.55f, 0.18f, 1f)
                : new Color(1f, 0.92f, 0.55f, 0.9f);
            hitMarker.fontSize = killed ? 34 : 28;
        }

        private void UpdateHitMarker()
        {
            if (hitMarker == null || hitMarkerTimer <= 0f) return;

            hitMarkerTimer -= Time.unscaledDeltaTime;
            if (hitMarkerTimer <= 0f)
            {
                hitMarker.color = new Color(hitMarker.color.r, hitMarker.color.g, hitMarker.color.b, 0f);
                return;
            }

            float alpha = Mathf.Clamp01(hitMarkerTimer / HitMarkerDuration);
            hitMarker.color = new Color(hitMarker.color.r, hitMarker.color.g, hitMarker.color.b, alpha);
        }

        private void UpdateDamageOverlay()
        {
            if (damageOverlay == null) return;

            damageFlash = Mathf.MoveTowards(damageFlash, 0f, Time.unscaledDeltaTime * 2.2f);

            float alpha = damageFlash * 0.42f;

            // Soft red pulse while critically wounded, so low HP is readable
            // without adding another permanent HUD widget.
            if (currentHp > 0f && currentHp < 30f)
            {
                lowHealthTimer += Time.unscaledDeltaTime;
                float pulse = 0.06f + (0.5f + 0.5f * Mathf.Sin(lowHealthTimer * 3.4f)) * 0.07f;
                pulse *= 1f - Mathf.Clamp01(currentHp / 30f);
                alpha = Mathf.Max(alpha, pulse);
            }
            else
            {
                lowHealthTimer = 0f;
            }

            if (alpha <= 0.001f)
            {
                if (damageOverlay.color.a > 0f) damageOverlay.color = new Color(0.72f, 0.08f, 0.05f, 0f);
                return;
            }

            damageOverlay.color = new Color(0.72f, 0.08f, 0.05f, alpha);
        }

        private void HandlePlayerDamaged(float amount)
        {
            damageFlash = Mathf.Clamp01(damageFlash + 0.35f + amount * 0.01f);
        }

        private void HandleWeaponChanged(int slot, string displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName)) return;
            currentWeaponName = displayName;
            UpdateAmmoText();
        }

        private void ConfigureRaycastTargets()
        {
            // HUD is display-only. Keep only the tablet button clickable so the
            // top-left/top-centre panels do not swallow architect placement clicks.
            foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
            {
                if (architectPillButton != null && graphic.transform.IsChildOf(architectPillButton.transform))
                {
                    continue;
                }

                graphic.raycastTarget = false;
            }
        }

        private void WireTabletButton()
        {
            if (architectPillButton == null) return;

            Button button = architectPillButton.GetComponent<Button>();
            if (button != null)
            {
                // Safe if the scene already has this listener: the handler toggles
                // the current mode instead of always requesting Architect Mode.
                button.onClick.RemoveListener(OnToggleTabletClicked);
                button.onClick.AddListener(OnToggleTabletClicked);
            }

            Text label = architectPillButton.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.text = "[TAB / B] ПЛАНШЕТ";
            }
        }

        private void RefreshAmmo()
        {
            if (EconomyManager.Instance != null)
            {
                UpdateAmmoText();
            }
        }

        private void HandleResourceChanged(ResourceType type, int newAmount)
        {
            if (type == ResourceType.RifleAmmo || type == ResourceType.Arrow ||
                type == ResourceType.Bolt || type == ResourceType.Fish ||
                type == ResourceType.Meat || type == ResourceType.Hide)
            {
                UpdateAmmoText();
            }
        }

        private void UpdateAmmoText()
        {
            if (weaponAmmoText == null || EconomyManager.Instance == null) return;

            EconomyManager eco = EconomyManager.Instance;
            string text = $"{currentWeaponName}\nТОЗ: {eco.BaseAmmoRifle}  СТРЕЛЫ: {eco.BaseArrows}  БОЛТЫ: {eco.BaseBolts}" +
                          $"\nРЫБА: {eco.BaseFish}  МЯСО: {eco.BaseMeat}  ШКУРЫ: {eco.BaseHides}";

            if (text == lastAmmoText) return;
            lastAmmoText = text;
            weaponAmmoText.text = text;
        }

        private void HandleStatsUpdated(float hp, float stamina, float maxStamina, float hunger, float fatigue)
        {
            currentHp = hp;

            if (hpSlider != null) hpSlider.value = hp / 100.0f;
            if (staminaSlider != null && maxStamina > 0.01f) staminaSlider.value = stamina / maxStamina;
            if (hungerSlider != null) hungerSlider.value = hunger / 100.0f;

            int hpInt = Mathf.CeilToInt(hp);
            if (hpText != null && hpInt != lastHpInt)
            {
                lastHpInt = hpInt;
                hpText.text = $"HP: {hpInt}";
            }

            int staminaInt = Mathf.CeilToInt(stamina);
            if (staminaText != null && staminaInt != lastStaminaInt)
            {
                lastStaminaInt = staminaInt;
                staminaText.text = $"СТАМИНА: {staminaInt}";
            }
        }

        private void HandleLogsCarriedChanged(int count, int maxCapacity)
        {
            if (logsCarriedText != null)
            {
                logsCarriedText.text = $"Брёвна на плече: {count} / {maxCapacity}";
            }
        }

        private void HandleTimeUpdated(int hour, int minute, DayPhase phase, int day)
        {
            if (timeDayText != null)
            {
                string phaseStr = phase == DayPhase.DAWN ? "Рассвет" :
                                 phase == DayPhase.DAY ? "День" :
                                 phase == DayPhase.DUSK ? "Сумерки" : "НОЧЬ";
                timeDayText.text = $"День {day} — {hour:00}:{minute:00} [{phaseStr}]";
            }
        }

        private void HandleZoneEntered(ZoneType zone, string zoneName)
        {
            if (zoneNameText != null)
            {
                zoneNameText.text = zoneName;
            }
        }

        private void HandleContextActionUpdated(string text, GameObject target)
        {
            if (interactionPromptText == null) return;
            text ??= string.Empty;

            // PlayerInteraction already suppresses duplicates, but guard here
            // too so other callers cannot force a UI rebuild every frame.
            if (interactionPromptText.text == text) return;
            interactionPromptText.text = text;
        }

        private void HandleBreachAlarm(Vector3 pos)
        {
            if (alarmBanner != null)
            {
                alarmBanner.SetActive(true);
                if (alarmText != null) alarmText.text = "ТРЕВОГА! ПЕРИМЕТР ПРОБИТ!";
                CancelInvoke(nameof(HideAlarm));
                Invoke(nameof(HideAlarm), 8.0f);
            }
        }

        private void HandleNightRaidStarted(int wave)
        {
            if (alarmBanner != null)
            {
                alarmBanner.SetActive(true);
                if (alarmText != null) alarmText.text = $"НОЧНОЙ ШТУРМ! ВОЛНА {wave}";
                CancelInvoke(nameof(HideAlarm));
                Invoke(nameof(HideAlarm), 6.0f);
            }
        }

        private void HandleNightRaidEnded()
        {
            if (alarmBanner != null)
            {
                alarmBanner.SetActive(true);
                if (alarmText != null) alarmText.text = "РАССВЕТ: ШТУРМ ОТБИТ";
                CancelInvoke(nameof(HideAlarm));
                Invoke(nameof(HideAlarm), 4.0f);
            }
        }

        private void HandleCameraModeChanged(CameraMode mode)
        {
            isArchitectMode = (mode == CameraMode.ARCHITECT);
            bool isFpv = !isArchitectMode;

            // Toggle visibility of FPV HUD vs Architect UI
            if (interactionPromptText != null) interactionPromptText.gameObject.SetActive(isFpv);
            UpdateTabletButtonVisibility();

            // Do not leave ADS zoom active when entering the tablet view.
            if (isArchitectMode)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void UpdateTabletButtonVisibility()
        {
            if (architectPillButton != null)
            {
                architectPillButton.SetActive(!isArchitectMode);
            }
        }

        private void HideAlarm()
        {
            if (alarmBanner != null) alarmBanner.SetActive(false);
        }

        public void OnToggleTabletClicked()
        {
            CameraMode targetMode = isArchitectMode ? CameraMode.FPV : CameraMode.ARCHITECT;
            GameEvents.TriggerRequestModeSwitch(targetMode);
        }
    }
}
