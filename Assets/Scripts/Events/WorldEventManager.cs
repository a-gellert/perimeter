using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Perimeter.Core;
using Perimeter.Quests;

namespace Perimeter.Events
{
    /// <summary>
    /// Modular world event runtime.
    ///
    /// Event content lives in WorldEventDefinition assets (Resources/WorldEvents).
    /// Events can react to GameSignals, day phases, day numbers, quest completions,
    /// game start, or a random interval, and execute a configurable action list.
    /// </summary>
    public class WorldEventManager : MonoBehaviour
    {
        public static WorldEventManager Instance { get; private set; }

        public static event Action<WorldEventDefinition> OnWorldEventTriggered;
        public static event Action OnWorldEventsChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            OnWorldEventTriggered = null;
            OnWorldEventsChanged = null;
        }

        [Header("Event Content")]
        [SerializeField] private List<WorldEventDefinition> eventDefinitions = new List<WorldEventDefinition>();
        [SerializeField] private bool autoLoadFromResources = true;
        [SerializeField] private string resourcesFolder = "WorldEvents";

        private readonly Dictionary<string, WorldEventDefinition> definitionsById = new Dictionary<string, WorldEventDefinition>();
        private readonly HashSet<string> firedEventIds = new HashSet<string>();
        private readonly HashSet<string> flags = new HashSet<string>();
        private readonly Dictionary<string, float> randomTimers = new Dictionary<string, float>();
        private readonly Queue<SignalData> signalQueue = new Queue<SignalData>();
        private readonly List<RandomEventEntry> randomEntries = new List<RandomEventEntry>();

        private bool definitionsLoaded;
        private bool isHandlingSignal;

        private struct SignalData
        {
            public string Key;
            public float Amount;
        }

        private struct RandomEventEntry
        {
            public WorldEventDefinition Definition;
            public int TriggerIndex;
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
            if (!definitionsLoaded) LoadDefinitions();

            ScheduleRandomEvents();

            // When a save is being applied, GameStart events must not replay before
            // the saved fired-event state is imported.
            if (!SaveManager.IsLoadingSavedGame)
            {
                FireGameStartEvents();
            }

            NotifyChanged();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || !definitionsLoaded || randomEntries.Count == 0) return;

            for (int entryIndex = 0; entryIndex < randomEntries.Count; entryIndex++)
            {
                RandomEventEntry entry = randomEntries[entryIndex];
                WorldEventDefinition definition = entry.Definition;
                if (definition == null || definition.triggers == null) continue;
                if (entry.TriggerIndex < 0 || entry.TriggerIndex >= definition.triggers.Length) continue;
                if (definition.oneShot && firedEventIds.Contains(definition.eventId)) continue;

                WorldEventTrigger trigger = definition.triggers[entry.TriggerIndex];
                if (trigger == null || trigger.type != WorldEventTriggerType.RandomInterval) continue;

                string timerKey = GetTimerKey(definition, entry.TriggerIndex);
                if (!randomTimers.TryGetValue(timerKey, out float fireAt))
                {
                    randomTimers[timerKey] = ScheduleNext(trigger);
                    continue;
                }

                if (Time.unscaledTime < fireAt) continue;

                if (PassesTrigger(trigger) && UnityEngine.Random.value <= trigger.probability)
                {
                    FireEvent(definition, trigger);
                }

                if (definition.oneShot && firedEventIds.Contains(definition.eventId)) continue;
                randomTimers[timerKey] = ScheduleNext(trigger);
            }
        }

        #region Content Loading

        public void ReloadDefinitions()
        {
            LoadDefinitions();
            ScheduleRandomEvents();
            NotifyChanged();
        }

        private void LoadDefinitions()
        {
            definitionsById.Clear();

            if (autoLoadFromResources && !string.IsNullOrWhiteSpace(resourcesFolder))
            {
                WorldEventDefinition[] assets = Resources.LoadAll<WorldEventDefinition>(resourcesFolder);
                foreach (WorldEventDefinition asset in assets)
                {
                    AddDefinition(asset);
                }
            }

            if (eventDefinitions != null)
            {
                foreach (WorldEventDefinition asset in eventDefinitions)
                {
                    AddDefinition(asset);
                }
            }

            definitionsLoaded = true;
        }

        private void AddDefinition(WorldEventDefinition definition)
        {
            if (definition == null) return;

            string id = GetEventId(definition);
            if (string.IsNullOrWhiteSpace(id)) return;

            if (definitionsById.TryGetValue(id, out WorldEventDefinition existing))
            {
                if (existing != definition)
                {
                    Debug.LogWarning($"[WorldEventManager] Duplicate event ID '{id}' ignored for asset '{definition.name}'.");
                }
                return;
            }

            definitionsById[id] = definition;
        }

        #endregion

        #region Triggers

        private void FireGameStartEvents()
        {
            foreach (WorldEventDefinition definition in definitionsById.Values.ToList())
            {
                if (definition == null || definition.triggers == null) continue;

                for (int i = 0; i < definition.triggers.Length; i++)
                {
                    WorldEventTrigger trigger = definition.triggers[i];
                    if (trigger == null || trigger.type != WorldEventTriggerType.GameStart) continue;
                    if (!PassesTrigger(trigger)) continue;

                    FireEvent(definition, trigger);
                    break;
                }
            }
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
                ProcessSignal(key);

                while (signalQueue.Count > 0)
                {
                    SignalData queued = signalQueue.Dequeue();
                    ProcessSignal(queued.Key);
                }
            }
            finally
            {
                isHandlingSignal = false;
            }
        }

        private void ProcessSignal(string key)
        {
            foreach (WorldEventDefinition definition in definitionsById.Values.ToList())
            {
                if (definition == null || definition.triggers == null) continue;
                if (definition.oneShot && firedEventIds.Contains(definition.eventId)) continue;

                bool fired = false;

                for (int i = 0; i < definition.triggers.Length; i++)
                {
                    WorldEventTrigger trigger = definition.triggers[i];
                    if (trigger == null || !TriggerMatchesSignal(trigger, key)) continue;
                    if (!PassesTrigger(trigger)) continue;
                    if (UnityEngine.Random.value > trigger.probability) continue;

                    FireEvent(definition, trigger);
                    fired = true;
                    break;
                }

                if (fired) continue;
            }
        }

        private bool TriggerMatchesSignal(WorldEventTrigger trigger, string signalKey)
        {
            switch (trigger.type)
            {
                case WorldEventTriggerType.DayPhase:
                    return signalKey == GameSignals.PhaseChanged(trigger.phase);
                case WorldEventTriggerType.DayReached:
                    return signalKey == GameSignals.DayReached(trigger.day);
                case WorldEventTriggerType.Signal:
                    return !string.IsNullOrWhiteSpace(trigger.key) && signalKey == trigger.key.Trim();
                case WorldEventTriggerType.QuestCompleted:
                    return !string.IsNullOrWhiteSpace(trigger.key) &&
                           signalKey == GameSignals.QuestCompleted(trigger.key);
                default:
                    return false;
            }
        }

        private bool PassesTrigger(WorldEventTrigger trigger)
        {
            if (!string.IsNullOrWhiteSpace(trigger.requiredFlag) && !flags.Contains(trigger.requiredFlag.Trim()))
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(trigger.forbiddenFlag) && flags.Contains(trigger.forbiddenFlag.Trim()))
            {
                return false;
            }

            return true;
        }

        private void FireEvent(WorldEventDefinition definition, WorldEventTrigger trigger)
        {
            if (definition == null) return;
            if (definition.oneShot && firedEventIds.Contains(definition.eventId)) return;

            if (definition.oneShot)
            {
                firedEventIds.Add(definition.eventId);
            }

            ExecuteActions(definition);
            OnWorldEventTriggered?.Invoke(definition);
            NotifyChanged();
        }

        private void ExecuteActions(WorldEventDefinition definition)
        {
            if (definition.actions == null) return;

            foreach (WorldEventAction action in definition.actions)
            {
                if (action == null) continue;

                switch (action.type)
                {
                    case WorldEventActionType.StartQuest:
                        if (QuestManager.Instance != null) QuestManager.Instance.StartQuest(action.stringValue);
                        break;

                    case WorldEventActionType.CompleteQuest:
                        if (QuestManager.Instance != null) QuestManager.Instance.ForceCompleteQuest(action.stringValue);
                        break;

                    case WorldEventActionType.FailQuest:
                        if (QuestManager.Instance != null) QuestManager.Instance.FailQuest(action.stringValue);
                        break;

                    case WorldEventActionType.AddResource:
                        if (EconomyManager.Instance != null) EconomyManager.Instance.AddResource(action.resourceType, action.intValue);
                        break;

                    case WorldEventActionType.ConsumeResource:
                        if (EconomyManager.Instance != null) EconomyManager.Instance.ConsumeResource(action.resourceType, action.intValue);
                        break;

                    case WorldEventActionType.EmitSignal:
                        GameSignals.Emit(action.stringValue, Mathf.Max(1, action.intValue));
                        break;

                    case WorldEventActionType.SetFlag:
                        SetFlag(action.stringValue);
                        break;

                    case WorldEventActionType.ClearFlag:
                        ClearFlag(action.stringValue);
                        break;

                    case WorldEventActionType.TriggerRaid:
                        GameEvents.TriggerNightRaidStarted(Mathf.Max(1, action.intValue));
                        break;

                    case WorldEventActionType.SpawnPrefabAtPlayer:
                        SpawnAtPlayer(action);
                        break;
                }
            }
        }

        private void SpawnAtPlayer(WorldEventAction action)
        {
            if (action.prefab == null) return;

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            Vector3 center = player != null ? player.transform.position : Vector3.zero;
            Vector2 offset = UnityEngine.Random.insideUnitCircle * action.spawnRadius;
            Vector3 position = center + new Vector3(offset.x, 0f, offset.y);

            Instantiate(action.prefab, position, Quaternion.identity);
        }

        private void ScheduleRandomEvents()
        {
            randomTimers.Clear();
            randomEntries.Clear();

            foreach (WorldEventDefinition definition in definitionsById.Values)
            {
                if (definition == null || definition.triggers == null) continue;

                for (int i = 0; i < definition.triggers.Length; i++)
                {
                    WorldEventTrigger trigger = definition.triggers[i];
                    if (trigger == null || trigger.type != WorldEventTriggerType.RandomInterval) continue;

                    randomEntries.Add(new RandomEventEntry
                    {
                        Definition = definition,
                        TriggerIndex = i
                    });
                    randomTimers[GetTimerKey(definition, i)] = ScheduleNext(trigger);
                }
            }
        }

        private float ScheduleNext(WorldEventTrigger trigger)
        {
            float min = Mathf.Max(1f, trigger.minDelaySeconds);
            float max = Mathf.Max(min, trigger.maxDelaySeconds);
            return Time.unscaledTime + UnityEngine.Random.Range(min, max);
        }

        private string GetTimerKey(WorldEventDefinition definition, int triggerIndex)
        {
            return $"{GetEventId(definition)}#{triggerIndex}";
        }

        #endregion

        #region Public API

        public bool TriggerEvent(string eventId)
        {
            if (string.IsNullOrWhiteSpace(eventId)) return false;
            if (!definitionsById.TryGetValue(eventId.Trim(), out WorldEventDefinition definition)) return false;
            if (definition.oneShot && firedEventIds.Contains(definition.eventId)) return false;

            FireEvent(definition, null);
            return true;
        }

        public bool IsEventFired(string eventId)
        {
            return !string.IsNullOrWhiteSpace(eventId) && firedEventIds.Contains(eventId.Trim());
        }

        public bool HasFlag(string flag)
        {
            return !string.IsNullOrWhiteSpace(flag) && flags.Contains(flag.Trim());
        }

        public void SetFlag(string flag)
        {
            if (string.IsNullOrWhiteSpace(flag)) return;
            flags.Add(flag.Trim());
            NotifyChanged();
        }

        public void ClearFlag(string flag)
        {
            if (string.IsNullOrWhiteSpace(flag)) return;
            if (flags.Remove(flag.Trim())) NotifyChanged();
        }

        public WorldEventDefinition GetDefinition(string eventId)
        {
            if (string.IsNullOrWhiteSpace(eventId)) return null;
            definitionsById.TryGetValue(eventId.Trim(), out WorldEventDefinition definition);
            return definition;
        }

        public List<WorldEventDefinition> GetAllDefinitions()
        {
            return definitionsById.Values
                .OrderByDescending(definition => definition.priority)
                .ThenBy(definition => definition.title)
                .ToList();
        }

        #endregion

        #region Save / Load

        [Serializable]
        private class WorldEventSaveFile
        {
            public List<string> firedEventIds = new List<string>();
            public List<string> flags = new List<string>();
        }

        public string ExportStateJson()
        {
            WorldEventSaveFile saveFile = new WorldEventSaveFile
            {
                firedEventIds = firedEventIds.ToList(),
                flags = flags.ToList()
            };

            return JsonUtility.ToJson(saveFile);
        }

        public void ImportStateJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;

            WorldEventSaveFile saveFile = JsonUtility.FromJson<WorldEventSaveFile>(json);
            if (saveFile == null) return;

            firedEventIds.Clear();
            if (saveFile.firedEventIds != null)
            {
                foreach (string eventId in saveFile.firedEventIds)
                {
                    if (!string.IsNullOrWhiteSpace(eventId)) firedEventIds.Add(eventId);
                }
            }

            flags.Clear();
            if (saveFile.flags != null)
            {
                foreach (string flag in saveFile.flags)
                {
                    if (!string.IsNullOrWhiteSpace(flag)) flags.Add(flag);
                }
            }

            NotifyChanged();
        }

        private string GetEventId(WorldEventDefinition definition)
        {
            if (definition == null) return string.Empty;
            return string.IsNullOrWhiteSpace(definition.eventId)
                ? GameSignals.NormalizeId(definition.name)
                : definition.eventId.Trim();
        }

        private static void NotifyChanged()
        {
            OnWorldEventsChanged?.Invoke();
        }

        #endregion
    }
}
