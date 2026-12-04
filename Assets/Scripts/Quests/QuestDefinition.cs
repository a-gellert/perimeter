using System;
using UnityEngine;
using Perimeter.Core;

namespace Perimeter.Quests
{
    [Serializable]
    public class QuestObjectiveDefinition
    {
        [Tooltip("Text shown in the tracker and journal.")]
        public string description = "Новая цель";

        [Tooltip("Gameplay signal key. Examples: night.survived, resource.gain.Scrap, structure.completed.GhostWall, zone.enter.NorthAmberQuarry.")]
        public string signalKey = string.Empty;

        [Min(1)]
        public int requiredAmount = 1;

        [Tooltip("Optional objectives are displayed but are not required to complete the quest.")]
        public bool optional;
    }

    [Serializable]
    public class QuestReward
    {
        public ResourceType resourceType = ResourceType.Scrap;

        [Min(1)]
        public int amount = 5;
    }

    /// <summary>
    /// Data-driven quest definition. Create via Assets > Create > Perimeter > Quests > Quest Definition.
    /// Keep assets in Assets/Resources/Quests so they are discovered automatically,
    /// or add them to QuestManager's explicit list.
    /// </summary>
    [CreateAssetMenu(fileName = "Quest_New", menuName = "Perimeter/Quests/Quest Definition")]
    public class QuestDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable unique ID used by saves and signals. Auto-filled from the asset name if empty.")]
        public string questId = string.Empty;

        public string title = "Новое задание";

        [TextArea(2, 5)]
        public string description = string.Empty;

        public QuestCategory category = QuestCategory.Side;

        [Tooltip("Higher priority quests are shown first in the tracker.")]
        public int priority;

        [Header("Availability")]
        public bool autoStart;
        public bool autoStartWhenPrerequisitesMet;

        [Tooltip("Quest IDs that must be completed before this quest can start.")]
        public string[] prerequisiteQuestIds = Array.Empty<string>();

        [Header("Objectives")]
        public QuestObjectiveDefinition[] objectives = Array.Empty<QuestObjectiveDefinition>();

        [Header("Completion")]
        public QuestReward[] rewards = Array.Empty<QuestReward>();

        [Min(0)]
        [Tooltip("Experience granted by ProgressionManager when this quest is completed. 0 falls back to 100.")]
        public int experienceReward = 100;

        [TextArea(1, 3)]
        public string completionMessage = string.Empty;

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(questId))
            {
                questId = name;
            }
        }
    }
}
