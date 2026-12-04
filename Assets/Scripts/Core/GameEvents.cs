using System;
using UnityEngine;

namespace Perimeter.Core
{
    /// <summary>
    /// Global Event Bus for Perimeter.
    /// Enables decoupled communication between UI, Camera, Player, AI, and World.
    /// </summary>
    public static class GameEvents
    {
        // Camera & Mode
        public static event Action<CameraMode> OnCameraModeChanged;
        public static event Action<CameraMode> OnRequestModeSwitch;

        // Player & Stats
        public static event Action<float, float, float, float, float> OnStatsUpdated; // hp, stamina, maxStamina, hunger, fatigue
        public static event Action<int, int> OnLogsCarriedChanged; // currentCount, maxCapacity
        public static event Action<string, GameObject> OnContextActionUpdated; // promptText, targetObject
        public static event Action OnPlayerDied;
        public static event Action<float> OnPlayerDamaged; // damage amount (for HUD feedback)
        public static event Action<string> OnNotification; // short toast message

        // Economy
        public static event Action<ResourceType, int> OnResourceChanged;

        // Time & Day Cycle
        public static event Action<int, int, DayPhase, int> OnTimeUpdated; // hour, minute, phase, day
        public static event Action<float> OnTimeContinuousUpdated; // exactHour (0.0 .. 24.0)
        public static event Action<DayPhase> OnDayPhaseChanged;
        public static event Action<GameObject> OnRequestSleepDialog;

        // Construction & Base
        public static event Action<GameObject> OnBlueprintPlaced;
        public static event Action<GameObject> OnStructureCompleted;
        public static event Action<Vector3> OnBreachAlarmTriggered;

        // World & Zones
        public static event Action<ZoneType, string> OnZoneEntered;

        // Combat & Raids
        public static event Action<int> OnNightRaidStarted; // waveIndex
        public static event Action OnNightRaidEnded;
        public static event Action<Vector3, float> OnNoiseEmitted; // position, radius
        public static event Action<int, string> OnWeaponChanged; // slot index, display name
        public static event Action<bool> OnHitConfirmed; // true when the target died

        // First-person viewmodel feedback. These are intentionally separate
        // from gameplay events so the hands can react to swings, recoil and
        // landings without owning a reference to the player rig.
        public static event Action<WeaponAction, float> OnWeaponAction;
        public static event Action<float> OnPlayerLanded; // impact speed (m/s)
        public static event Action OnPlayerJumped;

        /// <summary>
        /// Clears every subscription before the first scene loads. Required when the
        /// project runs with "Enter Play Mode Options -> Disable Domain Reload":
        /// without it, static delegates from a previous play session survive and can
        /// point at destroyed objects (causing MissingReferenceExceptions on invoke).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            OnCameraModeChanged = null;
            OnRequestModeSwitch = null;
            OnStatsUpdated = null;
            OnLogsCarriedChanged = null;
            OnContextActionUpdated = null;
            OnPlayerDied = null;
            OnPlayerDamaged = null;
            OnNotification = null;
            OnResourceChanged = null;
            OnTimeUpdated = null;
            OnTimeContinuousUpdated = null;
            OnDayPhaseChanged = null;
            OnRequestSleepDialog = null;
            OnBlueprintPlaced = null;
            OnStructureCompleted = null;
            OnBreachAlarmTriggered = null;
            OnZoneEntered = null;
            OnNightRaidStarted = null;
            OnNightRaidEnded = null;
            OnNoiseEmitted = null;
            OnWeaponChanged = null;
            OnHitConfirmed = null;
            OnWeaponAction = null;
            OnPlayerLanded = null;
            OnPlayerJumped = null;
        }

        #region Invokers
        public static void TriggerCameraModeChanged(CameraMode mode) => OnCameraModeChanged?.Invoke(mode);
        public static void TriggerRequestModeSwitch(CameraMode mode) => OnRequestModeSwitch?.Invoke(mode);

        public static void TriggerStatsUpdated(float hp, float stamina, float maxStamina, float hunger, float fatigue) =>
            OnStatsUpdated?.Invoke(hp, stamina, maxStamina, hunger, fatigue);

        public static void TriggerLogsCarriedChanged(int current, int max) =>
            OnLogsCarriedChanged?.Invoke(current, max);

        public static void TriggerContextActionUpdated(string text, GameObject target) =>
            OnContextActionUpdated?.Invoke(text, target);

        public static void TriggerPlayerDied()
        {
            OnPlayerDied?.Invoke();
            GameSignals.Emit("player.died");
        }

        public static void TriggerPlayerDamaged(float amount) =>
            OnPlayerDamaged?.Invoke(amount);

        public static void TriggerNotification(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            OnNotification?.Invoke(message);
        }

        public static void TriggerResourceChanged(ResourceType type, int newAmount) =>
            OnResourceChanged?.Invoke(type, newAmount);

        public static void TriggerTimeUpdated(int h, int m, DayPhase phase, int day) =>
            OnTimeUpdated?.Invoke(h, m, phase, day);

        public static void TriggerTimeContinuousUpdated(float exactHour) =>
            OnTimeContinuousUpdated?.Invoke(exactHour);

        public static void TriggerDayPhaseChanged(DayPhase phase)
        {
            OnDayPhaseChanged?.Invoke(phase);
            GameSignals.Emit(GameSignals.PhaseChanged(phase));
        }

        public static void TriggerRequestSleepDialog(GameObject bed) =>
            OnRequestSleepDialog?.Invoke(bed);

        public static void TriggerBlueprintPlaced(GameObject bp)
        {
            OnBlueprintPlaced?.Invoke(bp);

            if (bp != null)
            {
                GameSignals.Emit(GameSignals.StructurePlaced(bp.name));
                EmitStructureTypeSignals("structure.placed", bp);
            }
        }

        public static void TriggerStructureCompleted(GameObject structure)
        {
            OnStructureCompleted?.Invoke(structure);

            if (structure != null)
            {
                GameSignals.Emit(GameSignals.StructureCompleted(structure.name));
                EmitStructureTypeSignals("structure.completed", structure);
            }

            GameSignals.Emit("structure.completed");
        }

        private static void EmitStructureTypeSignals(string prefix, GameObject structure)
        {
            if (structure == null) return;

            MonoBehaviour[] behaviours = structure.GetComponents<MonoBehaviour>();
            foreach (MonoBehaviour behaviour in behaviours)
            {
                if (behaviour == null) continue;
                GameSignals.Emit($"{prefix}.{GameSignals.NormalizeId(behaviour.GetType().Name)}");
            }
        }

        public static void TriggerBreachAlarm(Vector3 pos)
        {
            OnBreachAlarmTriggered?.Invoke(pos);
            GameSignals.Emit("base.breached");
        }

        public static void TriggerZoneEntered(ZoneType zone, string name)
        {
            OnZoneEntered?.Invoke(zone, name);
            GameSignals.Emit(GameSignals.ZoneEntered(zone));
        }

        public static void TriggerNightRaidStarted(int wave)
        {
            OnNightRaidStarted?.Invoke(wave);
            GameSignals.Emit("night.raid.started", wave);
        }

        public static void TriggerNightRaidEnded()
        {
            OnNightRaidEnded?.Invoke();
            GameSignals.Emit("night.survived");
        }

        public static void TriggerNoiseEmitted(Vector3 pos, float radius) =>
            OnNoiseEmitted?.Invoke(pos, radius);

        public static void TriggerWeaponChanged(int slot, string displayName) =>
            OnWeaponChanged?.Invoke(slot, displayName);

        public static void TriggerWeaponAction(WeaponAction action, float intensity = 1f) =>
            OnWeaponAction?.Invoke(action, Mathf.Max(0f, intensity));

        public static void TriggerPlayerLanded(float impactSpeed) =>
            OnPlayerLanded?.Invoke(Mathf.Max(0f, impactSpeed));

        public static void TriggerPlayerJumped() =>
            OnPlayerJumped?.Invoke();

        public static void TriggerHitConfirmed(bool killed = false) =>
            OnHitConfirmed?.Invoke(killed);
        #endregion
    }
}
