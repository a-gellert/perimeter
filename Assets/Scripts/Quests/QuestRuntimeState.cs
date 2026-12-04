using System;
using System.Collections.Generic;

namespace Perimeter.Quests
{
    [Serializable]
    public class QuestObjectiveState
    {
        public int progress;
        public bool completed;
    }

    [Serializable]
    public class QuestRuntimeState
    {
        public string questId;
        public QuestStatus status;
        public List<QuestObjectiveState> objectives = new List<QuestObjectiveState>();

        [NonSerialized] public QuestDefinition definition;

        public string Title => definition != null ? definition.title : questId;
        public bool IsActive => status == QuestStatus.Active;
        public bool IsCompleted => status == QuestStatus.Completed;

        public int GetProgress(int objectiveIndex)
        {
            if (objectiveIndex < 0 || objectiveIndex >= objectives.Count) return 0;
            return objectives[objectiveIndex].progress;
        }

        public bool IsObjectiveComplete(int objectiveIndex)
        {
            if (objectiveIndex < 0 || objectiveIndex >= objectives.Count) return false;
            return objectives[objectiveIndex].completed;
        }
    }
}
