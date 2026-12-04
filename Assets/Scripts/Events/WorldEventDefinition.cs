using System;
using UnityEngine;
using Perimeter.Core;

namespace Perimeter.Events
{
    public enum WorldEventTriggerType
    {
        Manual,
        GameStart,
        DayPhase,
        DayReached,
        Signal,
        QuestCompleted,
        RandomInterval
    }

    public enum WorldEventActionType
    {
        StartQuest,
        CompleteQuest,
        FailQuest,
        AddResource,
        ConsumeResource,
        EmitSignal,
        SetFlag,
        ClearFlag,
        TriggerRaid,
        SpawnPrefabAtPlayer
    }

    [Serializable]
    public class WorldEventTrigger
    {
        public WorldEventTriggerType type = WorldEventTriggerType.Signal;

        [Header("Day Phase")]
        public DayPhase phase = DayPhase.NIGHT;

        [Header("Day Number")]
        [Min(1)] public int day = 1;

        [Tooltip("Signal key for Signal triggers. Quest ID for QuestCompleted triggers.")]
        public string key = string.Empty;

        [Header("Random Interval")]
        [Min(1f)] public float minDelaySeconds = 60f;
        [Min(1f)] public float maxDelaySeconds = 180f;
        [Range(0f, 1f)] public float probability = 1f;

        [Header("Flags")]
        public string requiredFlag = string.Empty;
        public string forbiddenFlag = string.Empty;
    }

    [Serializable]
    public class WorldEventAction
    {
        public WorldEventActionType type = WorldEventActionType.EmitSignal;

        [Tooltip("Quest ID, signal key or flag name depending on the action.")]
        public string stringValue = string.Empty;

        [Tooltip("Amount / raid wave / signal amount.")]
        public int intValue = 1;

        [Tooltip("Resource type for AddResource / ConsumeResource.")]
        public ResourceType resourceType = ResourceType.Scrap;

        [Tooltip("Prefab for SpawnPrefabAtPlayer.")]
        public GameObject prefab;

        [Min(0f)] public float spawnRadius = 2f;
    }

    /// <summary>
    /// Data-driven world event. Create via Assets > Create > Perimeter > Events > World Event.
    /// Keep assets in Assets/Resources/WorldEvents to auto-load them.
    ///
    /// An event can have several triggers; the first matching trigger fires the event.
    /// Triggers can listen to:
    ///  - game start
    ///  - day phase signals (phase.NIGHT, ...)
    ///  - day reached signals (day.reached.3, ...)
    ///  - any custom GameSignals key (night.survived, beacon.sos, ...)
    ///  - quest completion (quest.completed.questId)
    ///  - a random real-time interval
    /// </summary>
    [CreateAssetMenu(fileName = "Event_New", menuName = "Perimeter/Events/World Event")]
    public class WorldEventDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable unique ID used by saves and manual triggers. Auto-filled from asset name if empty.")]
        public string eventId = string.Empty;

        public string title = "Событие";

        [TextArea(2, 6)]
        public string message = string.Empty;

        [Header("Behaviour")]
        public bool oneShot = true;
        public int priority;

        [Header("Triggers")]
        public WorldEventTrigger[] triggers = Array.Empty<WorldEventTrigger>();

        [Header("Actions")]
        public WorldEventAction[] actions = Array.Empty<WorldEventAction>();

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(eventId))
            {
                eventId = name;
            }
        }
    }
}
