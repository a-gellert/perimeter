using System;
using UnityEngine;
using Perimeter.Core;

namespace Perimeter.Player
{
    /// <summary>
    /// Manages player vitals: Health, Stamina, Hunger, and Fatigue.
    /// Ported directly from Godot's PlayerStats.
    /// </summary>
    public class PlayerStats : MonoBehaviour
    {
        /// <summary>Cached reference so gameplay code never has to Find the player.</summary>
        public static PlayerStats Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => Instance = null;

        [Header("Limits")]
        [SerializeField] private float maxHp = 100.0f;
        [SerializeField] private float maxStamina = 100.0f;

        [Header("Current Vitals")]
        [SerializeField] private float currentHp = 100.0f;
        [SerializeField] private float currentStamina = 100.0f;
        [SerializeField] private float hunger = 100.0f;    // 100 = full, 0 = starving
        [SerializeField] private float fatigue = 0.0f;     // 0 = energetic, 100 = exhausted

        [Header("Rates")]
        [SerializeField] private float staminaRegenRate = 18.0f;
        [SerializeField] private float hungerDepletionRate = 0.08f; // per second
        [SerializeField] private float fatigueAccumulationRate = 0.05f; // per second

        public float CurrentHp => currentHp;
        public float MaxHp => maxHp;
        public float CurrentStamina => currentStamina;
        public float MaxStamina => maxStamina;
        public float Hunger => hunger;
        public float Fatigue => fatigue;
        public bool IsDead => currentHp <= 0f;

        private bool statsDirty;
        private float publishTimer;
        private const float PublishInterval = 0.1f;

        [Header("Warnings")]
        [SerializeField] private float hungerWarningThreshold = 25f;
        [SerializeField] private float hungerWarningCooldown = 75f;
        private float nextHungerWarningTime;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            currentHp = maxHp;
            currentStamina = maxStamina;
            PublishStats();
        }

        private void Update()
        {
            if (IsDead) return;

            float dt = Time.deltaTime;

            // Passive hunger and fatigue
            hunger = Mathf.Max(0f, hunger - hungerDepletionRate * dt);
            fatigue = Mathf.Min(100f, fatigue + fatigueAccumulationRate * dt);

            if (hunger <= hungerWarningThreshold && Time.time >= nextHungerWarningTime)
            {
                nextHungerWarningTime = Time.time + Mathf.Max(10f, hungerWarningCooldown);
                GameEvents.TriggerNotification("Сильный голод. Вернитесь на кордон и перекусите [H].");
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlaySFX2D("bow_empty", 0.3f);
                }
            }

            // Health regeneration when well-fed
            if (hunger > 50f && currentHp < maxHp)
            {
                currentHp = Mathf.Min(maxHp, currentHp + 1.5f * dt);
                statsDirty = true;
            }
            // Health damage if starving
            else if (hunger <= 0f)
            {
                TakeDamage(1.0f * dt, false);
            }
            else
            {
                statsDirty = true; // hunger/fatigue bars still need to move
            }

            // The HUD does not need a rebuild every frame. Batching the vitals
            // event to 10 Hz removes a large amount of string/UI churn.
            if (!statsDirty) return;

            publishTimer -= dt;
            if (publishTimer > 0f) return;

            publishTimer = PublishInterval;
            statsDirty = false;
            PublishStats();
        }

        public void ConsumeStamina(float amount)
        {
            currentStamina = Mathf.Max(0f, currentStamina - amount);
            statsDirty = true;
        }

        public void RegenerateStamina(float dt)
        {
            if (currentStamina < maxStamina)
            {
                float rate = staminaRegenRate;
                if (fatigue > 70f) rate *= 0.5f; // Exhaustion penalty
                if (ProgressionManager.Instance != null)
                {
                    rate *= ProgressionManager.Instance.StaminaRegenMultiplier;
                }
                currentStamina = Mathf.Min(maxStamina, currentStamina + rate * dt);
                statsDirty = true;
            }
        }

        /// <summary>
        /// Applies the progression bonuses to the maximum vitals without
        /// resetting the current health/stamina to full.
        /// </summary>
        public void ApplyMaxVitals(float newMaxHp, float newMaxStamina)
        {
            maxHp = Mathf.Max(1f, newMaxHp);
            maxStamina = Mathf.Max(1f, newMaxStamina);
            currentHp = Mathf.Clamp(currentHp, 0f, maxHp);
            currentStamina = Mathf.Clamp(currentStamina, 0f, maxStamina);
            PublishStats();
        }

        public void TakeDamage(float amount, bool playSound = true)
        {
            if (IsDead) return;
            if (amount <= 0f) return;

            currentHp = Mathf.Max(0f, currentHp - amount);

            if (amount >= 0.25f)
            {
                PublishStats();
                GameEvents.TriggerPlayerDamaged(amount);

                if (playSound && amount >= 1f && AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlaySFX2D("player_hurt", Mathf.Clamp01(0.35f + amount * 0.02f));
                }
            }
            else
            {
                statsDirty = true;
            }

            if (currentHp <= 0f)
            {
                PublishStats();
                GameEvents.TriggerPlayerDied();
            }
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            currentHp = Mathf.Min(maxHp, currentHp + amount);
            PublishStats();
        }

        public void RestoreFatigue(float amount)
        {
            fatigue = Mathf.Max(0f, fatigue - amount);
            PublishStats();
        }

        public void EatFood(float hungerAmount, float hpAmount = 10f)
        {
            hunger = Mathf.Min(100f, hunger + hungerAmount);
            if (hpAmount > 0f)
            {
                currentHp = Mathf.Min(maxHp, currentHp + hpAmount);
            }
            PublishStats();
        }

        /// <summary>
        /// Restores vitals from a save file after Start() has reset the defaults.
        /// </summary>
        public void LoadState(float hp, float stamina, float savedHunger, float savedFatigue)
        {
            currentHp = Mathf.Clamp(hp, 0f, maxHp);
            currentStamina = Mathf.Clamp(stamina, 0f, maxStamina);
            hunger = Mathf.Clamp(savedHunger, 0f, 100f);
            fatigue = Mathf.Clamp(savedFatigue, 0f, 100f);
            PublishStats();
        }

        public void PublishStats()
        {
            statsDirty = false;
            publishTimer = PublishInterval;
            GameEvents.TriggerStatsUpdated(currentHp, currentStamina, maxStamina, hunger, fatigue);
        }
    }
}
