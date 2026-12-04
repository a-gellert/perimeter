using System;
using UnityEngine;

namespace Perimeter.Core
{
    /// <summary>
    /// Lightweight, string-keyed gameplay signal bus.
    ///
    /// This is the extension point for quests and world events. Gameplay code can
    /// emit any signal without adding new fields to GameEvents, and designers can
    /// point quest objectives or event triggers at that key.
    ///
    /// Examples:
    ///   GameSignals.Emit("beacon.sos");
    ///   GameSignals.Emit(GameSignals.ResourceGain(ResourceType.Scrap), 5f);
    ///   GameSignals.Emit(GameSignals.ZoneEntered(ZoneType.NorthAmberQuarry));
    /// </summary>
    public static class GameSignals
    {
        public static event Action<string, float> OnSignal;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            OnSignal = null;
        }

        public static void Emit(string key, float amount = 1f)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            OnSignal?.Invoke(key.Trim(), amount);
        }

        public static string ResourceGain(ResourceType resource) => $"resource.gain.{resource}";
        public static string ResourcePickup(ResourceType resource) => $"resource.pickup.{resource}";
        public static string StructureCompleted(string structureName) => $"structure.completed.{NormalizeId(structureName)}";
        public static string StructurePlaced(string structureName) => $"structure.placed.{NormalizeId(structureName)}";
        public static string ZoneEntered(ZoneType zone) => $"zone.enter.{zone}";
        public static string QuestCompleted(string questId) => $"quest.completed.{NormalizeId(questId)}";
        public static string PhaseChanged(DayPhase phase) => $"phase.{phase}";
        public static string DayReached(int day) => $"day.reached.{day}";
        public static string NpcTalked(string npcName) => $"npc.talked.{NormalizeId(npcName)}";

        public static string NormalizeId(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;

            string value = raw.Replace("(Clone)", string.Empty).Trim();

            // Unity may name duplicates "Object (1)", "Object (2)" etc.
            int suffixStart = value.LastIndexOf(" (", StringComparison.Ordinal);
            if (suffixStart > 0 && value.EndsWith(")", StringComparison.Ordinal))
            {
                value = value.Substring(0, suffixStart).Trim();
            }

            return value.Replace(' ', '_');
        }
    }
}
