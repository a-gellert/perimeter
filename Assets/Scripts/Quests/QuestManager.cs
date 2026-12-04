using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Perimeter.Core;

namespace Perimeter.Quests
{
    /// <summary>
    /// Modular quest runtime.
    ///
    /// Quests are ScriptableObjects placed in Assets/Resources/Quests (auto-loaded)
    /// or assigned explicitly to this manager. Objectives listen to string keys from
    /// GameSignals, so new quest content normally requires no code changes.
    /// </summary>
    public class QuestManager : MonoBehaviour
    {
        public static QuestManager Instance { get; private set; }

        public static event Action OnQuestsChanged;
        public static event Action<QuestDefinition> OnQuestStarted;
        public static event Action<QuestDefinition> OnQuestCompleted;
        public static event Action<QuestDefinition, int> OnObjectiveProgressed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            OnQuestsChanged = null;
            OnQuestStarted = null;
            OnQuestCompleted = null;
            OnObjectiveProgressed = null;
        }

        [Header("Quest Content")]
        [SerializeField] private List<QuestDefinition> questDefinitions = new List<QuestDefinition>();
        [SerializeField] private bool autoLoadFromResources = true;
        [SerializeField] private string resourcesFolder = "Quests";

        private readonly Dictionary<string, QuestDefinition> definitionsById = new Dictionary<string, QuestDefinition>();
        private readonly Dictionary<string, QuestRuntimeState> statesById = new Dictionary<string, QuestRuntimeState>();
        private readonly Queue<SignalData> signalQueue = new Queue<SignalData>();

        private bool definitionsLoaded;
        private bool initialized;
        private bool isHandlingSignal;

        private struct SignalData
        {
            public string Key;
            public float Amount;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            LoadDefinitions();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            GameSignals.OnSignal += HandleSignal;
        }

        private void OnDisable()
        {
            GameSignals.OnSignal -= HandleSignal;
        }

        private void Start()
        {
            EnsureInitialized();
            NotifyChanged();
        }

        /// <summary>
        /// Safe to call before Start(). Used by WorldEventManager actions that may
        /// fire from a GameStart event whose Start order is not guaranteed.
        /// </summary>
        public void EnsureInitialized()
        {
            if (initialized) return;

            if (!definitionsLoaded) LoadDefinitions();
            InitializeStates();
            initialized = true;
            StartAutoQuests();
            NotifyChanged();
        }

        #region Content Loading

        public void ReloadDefinitions()
        {
            LoadDefinitions();
            initialized = false;
            EnsureInitialized();
        }

        private void LoadDefinitions()
        {
            definitionsById.Clear();

            if (autoLoadFromResources && !string.IsNullOrWhiteSpace(resourcesFolder))
            {
                QuestDefinition[] assets = Resources.LoadAll<QuestDefinition>(resourcesFolder);
                foreach (QuestDefinition asset in assets)
                {
                    AddDefinition(asset);
                }
            }

            if (questDefinitions != null)
            {
                foreach (QuestDefinition asset in questDefinitions)
                {
                    AddDefinition(asset);
                }
            }

            definitionsLoaded = true;
        }

        private void AddDefinition(QuestDefinition definition)
        {
            if (definition == null) return;

            string id = GetQuestId(definition);
            if (string.IsNullOrWhiteSpace(id)) return;

            if (definitionsById.TryGetValue(id, out QuestDefinition existing))
            {
                if (existing != definition)
                {
                    Debug.LogWarning($"[QuestManager] Duplicate quest ID '{id}' ignored for asset '{definition.name}'.");
                }
                return;
            }

            definitionsById[id] = definition;
        }

        private void InitializeStates()
        {
            statesById.Clear();

            foreach (QuestDefinition definition in definitionsById.Values)
            {
                QuestRuntimeState state = CreateState(definition);
                statesById[state.questId] = state;
            }
        }

        private QuestRuntimeState CreateState(QuestDefinition definition)
        {
            QuestRuntimeState state = new QuestRuntimeState
            {
                questId = GetQuestId(definition),
                definition = definition,
                status = ArePrerequisitesMet(definition) ? QuestStatus.Available : QuestStatus.Locked
            };

            if (definition.objectives != null)
            {
                foreach (QuestObjectiveDefinition _ in definition.objectives)
                {
                    state.objectives.Add(new QuestObjectiveState());
                }
            }

            return state;
        }

        private void StartAutoQuests()
        {
            foreach (QuestRuntimeState state in statesById.Values.ToList())
            {
                if (state.status != QuestStatus.Available) continue;

                QuestDefinition definition = state.definition;
                if (definition.autoStart ||
                    (definition.autoStartWhenPrerequisitesMet && ArePrerequisitesMet(definition)))
                {
                    StartQuest(state.questId);
                }
            }
        }

        #endregion

        #region Queries

        public QuestRuntimeState GetQuestState(string questId)
        {
            if (string.IsNullOrWhiteSpace(questId)) return null;
            statesById.TryGetValue(questId, out QuestRuntimeState state);
            return state;
        }

        public QuestDefinition GetQuestDefinition(string questId)
        {
            if (string.IsNullOrWhiteSpace(questId)) return null;
            definitionsById.TryGetValue(questId, out QuestDefinition definition);
            return definition;
        }

        public bool IsQuestCompleted(string questId)
        {
            QuestRuntimeState state = GetQuestState(questId);
            return state != null && state.status == QuestStatus.Completed;
        }

        public bool IsQuestActive(string questId)
        {
            QuestRuntimeState state = GetQuestState(questId);
            return state != null && state.status == QuestStatus.Active;
        }

        public List<QuestRuntimeState> GetActiveQuestStates()
        {
            return statesById.Values
                .Where(state => state.status == QuestStatus.Active)
                .OrderByDescending(state => state.definition != null ? state.definition.priority : 0)
                .ThenBy(state => state.Title)
                .ToList();
        }

        public List<QuestRuntimeState> GetAllQuestStates()
        {
            return statesById.Values
                .OrderByDescending(state => state.definition != null ? state.definition.priority : 0)
                .ThenBy(state => state.Title)
                .ToList();
        }

        #endregion

        #region State Changes

        public bool StartQuest(string questId)
        {
            EnsureInitialized();

            QuestRuntimeState state = GetQuestState(questId);
            if (state == null) return false;
            if (state.status == QuestStatus.Active || state.status == QuestStatus.Completed) return false;
            if (!ArePrerequisitesMet(state.definition)) return false;

            state.status = QuestStatus.Active;
            ResetObjectives(state);

            OnQuestStarted?.Invoke(state.definition);
            NotifyChanged();
            return true;
        }

        public bool FailQuest(string questId, string reason = "")
        {
            QuestRuntimeState state = GetQuestState(questId);
            if (state == null || state.status != QuestStatus.Active) return false;

            state.status = QuestStatus.Failed;
            GameSignals.Emit($"quest.failed.{GameSignals.NormalizeId(questId)}", 1f);

            if (!string.IsNullOrWhiteSpace(reason))
            {
                Debug.Log($"[QuestManager] Quest '{questId}' failed: {reason}");
            }

            NotifyChanged();
            return true;
        }

        public bool ForceCompleteQuest(string questId)
        {
            QuestRuntimeState state = GetQuestState(questId);
            if (state == null || state.status == QuestStatus.Completed) return false;
            if (state.status != QuestStatus.Active)
            {
                if (!StartQuest(questId)) return false;
                state = GetQuestState(questId);
                if (state == null) return false;
            }

            if (state.definition.objectives != null)
            {
                for (int i = 0; i < state.objectives.Count && i < state.definition.objectives.Length; i++)
                {
                    state.objectives[i].progress = state.definition.objectives[i].requiredAmount;
                    state.objectives[i].completed = true;
                }
            }

            CompleteQuest(state);
            return true;
        }

        private void HandleSignal(string key, float amount)
        {
            if (string.IsNullOrWhiteSpace(key)) return;

            if (isHandlingSignal)
            {
                signalQueue.Enqueue(new SignalData { Key = key, Amount = amount });
                return;
            }

            isHandlingSignal = true;
            try
            {
                ProcessSignal(key, amount);

                while (signalQueue.Count > 0)
                {
                    SignalData queued = signalQueue.Dequeue();
                    ProcessSignal(queued.Key, queued.Amount);
                }
            }
            finally
            {
                isHandlingSignal = false;
            }
        }

        private void ProcessSignal(string key, float amount)
        {
            bool changed = false;
            List<QuestRuntimeState> completedNow = null;

            foreach (QuestRuntimeState state in statesById.Values)
            {
                if (state.status != QuestStatus.Active) continue;
                if (state.definition == null || state.definition.objectives == null) continue;

                bool questChanged = false;

                for (int i = 0; i < state.definition.objectives.Length && i < state.objectives.Count; i++)
                {
                    QuestObjectiveDefinition objective = state.definition.objectives[i];
                    if (objective == null || objective.signalKey != key) continue;

                    QuestObjectiveState objectiveState = state.objectives[i];
                    if (objectiveState.completed) continue;

                    int delta = Mathf.Max(1, Mathf.RoundToInt(amount));
                    objectiveState.progress = Mathf.Min(objective.requiredAmount, objectiveState.progress + delta);

                    if (objectiveState.progress >= objective.requiredAmount)
                    {
                        objectiveState.completed = true;
                    }

                    OnObjectiveProgressed?.Invoke(state.definition, i);
                    questChanged = true;
                }

                if (questChanged)
                {
                    changed = true;

                    if (IsReadyToComplete(state))
                    {
                        if (completedNow == null) completedNow = new List<QuestRuntimeState>();
                        completedNow.Add(state);
                    }
                }
            }

            if (completedNow != null)
            {
                foreach (QuestRuntimeState state in completedNow)
                {
                    CompleteQuest(state);
                }
            }

            if (changed) NotifyChanged();
        }

        private bool IsReadyToComplete(QuestRuntimeState state)
        {
            QuestDefinition definition = state.definition;
            if (definition == null || definition.objectives == null || definition.objectives.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < definition.objectives.Length && i < state.objectives.Count; i++)
            {
                QuestObjectiveDefinition objective = definition.objectives[i];
                if (objective == null) continue;
                if (objective.optional) continue;
                if (!state.objectives[i].completed) return false;
            }

            return true;
        }

        private void CompleteQuest(QuestRuntimeState state)
        {
            if (state == null || state.status == QuestStatus.Completed) return;

            state.status = QuestStatus.Completed;

            QuestDefinition definition = state.definition;
            if (definition != null && definition.rewards != null && EconomyManager.Instance != null)
            {
                foreach (QuestReward reward in definition.rewards)
                {
                    if (reward == null || reward.amount <= 0) continue;
                    EconomyManager.Instance.AddResource(reward.resourceType, reward.amount);
                }
            }

            if (ProgressionManager.Instance != null)
            {
                int experience = definition != null && definition.experienceReward > 0
                    ? definition.experienceReward
                    : 100;
                ProgressionManager.Instance.AddExperience(experience, $"quest:{state.questId}");
            }

            GameSignals.Emit(GameSignals.QuestCompleted(state.questId), 1f);
            OnQuestCompleted?.Invoke(definition);
            UpdateAvailableStates();
            NotifyChanged();
        }

        private void UpdateAvailableStates()
        {
            foreach (QuestRuntimeState state in statesById.Values.ToList())
            {
                if (state.status != QuestStatus.Locked) continue;
                if (!ArePrerequisitesMet(state.definition)) continue;

                state.status = QuestStatus.Available;

                if (state.definition.autoStartWhenPrerequisitesMet)
                {
                    StartQuest(state.questId);
                }
            }
        }

        private void ResetObjectives(QuestRuntimeState state)
        {
            foreach (QuestObjectiveState objectiveState in state.objectives)
            {
                objectiveState.progress = 0;
                objectiveState.completed = false;
            }
        }

        private bool ArePrerequisitesMet(QuestDefinition definition)
        {
            if (definition == null || definition.prerequisiteQuestIds == null) return true;

            foreach (string prerequisiteId in definition.prerequisiteQuestIds)
            {
                if (string.IsNullOrWhiteSpace(prerequisiteId)) continue;
                if (!IsQuestCompleted(prerequisiteId)) return false;
            }

            return true;
        }

        private string GetQuestId(QuestDefinition definition)
        {
            if (definition == null) return string.Empty;
            return string.IsNullOrWhiteSpace(definition.questId)
                ? GameSignals.NormalizeId(definition.name)
                : definition.questId.Trim();
        }

        private static void NotifyChanged()
        {
            OnQuestsChanged?.Invoke();
        }

        #endregion

        #region Save / Load

        [Serializable]
        private class QuestProgressEntry
        {
            public string questId;
            public int status;
            public int[] progress;
        }

        [Serializable]
        private class QuestSaveFile
        {
            public List<QuestProgressEntry> quests = new List<QuestProgressEntry>();
        }

        public string ExportStateJson()
        {
            QuestSaveFile saveFile = new QuestSaveFile();

            foreach (QuestRuntimeState state in statesById.Values)
            {
                QuestProgressEntry entry = new QuestProgressEntry
                {
                    questId = state.questId,
                    status = (int)state.status,
                    progress = new int[state.objectives.Count]
                };

                for (int i = 0; i < state.objectives.Count; i++)
                {
                    entry.progress[i] = state.objectives[i].progress;
                }

                saveFile.quests.Add(entry);
            }

            return JsonUtility.ToJson(saveFile);
        }

        public void ImportStateJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;
            EnsureInitialized();

            QuestSaveFile saveFile = JsonUtility.FromJson<QuestSaveFile>(json);
            if (saveFile == null || saveFile.quests == null) return;

            foreach (QuestProgressEntry entry in saveFile.quests)
            {
                QuestRuntimeState state = GetQuestState(entry.questId);
                if (state == null) continue;

                state.status = (QuestStatus)entry.status;

                if (entry.progress == null || state.definition == null || state.definition.objectives == null) continue;

                for (int i = 0; i < state.objectives.Count && i < entry.progress.Length && i < state.definition.objectives.Length; i++)
                {
                    QuestObjectiveDefinition objective = state.definition.objectives[i];
                    state.objectives[i].progress = Mathf.Clamp(entry.progress[i], 0, objective != null ? objective.requiredAmount : entry.progress[i]);
                    state.objectives[i].completed = objective != null && state.objectives[i].progress >= objective.requiredAmount;
                }
            }

            UpdateAvailableStates();
            NotifyChanged();
        }

        #endregion
    }
}
