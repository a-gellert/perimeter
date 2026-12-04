using System;
using System.Collections.Generic;
using UnityEngine;
using Perimeter.Player;

namespace Perimeter.Core
{
    /// <summary>
    /// Persistent character progression for the Perimeter run.
    ///
    /// Experience is awarded by gameplay signals and by completed quests.
    /// Levels unlock stat upgrades and Architect blueprints. The state is
    /// serialized by SaveManager so a run can be continued from any slot.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class ProgressionManager : MonoBehaviour
    {
        public static ProgressionManager Instance { get; private set; }

        public static event Action<int, int, int> OnExperienceChanged; // level, xp, xpToNext
        public static event Action<int> OnLevelUp;
        public static event Action OnPerksChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            OnExperienceChanged = null;
            OnLevelUp = null;
            OnPerksChanged = null;
        }

        [Header("Start")]
        [SerializeField] private int startingLevel = 1;
        [SerializeField] private int startingExperience = 0;

        [Header("State")]
        [SerializeField] private int level = 1;
        [SerializeField] private int experience = 0;
        [SerializeField] private int totalExperience = 0;
        [SerializeField] private List<string> visitedZones = new List<string>();

        private bool applyingProgression;
        private bool npcTalkExperienceAwarded;

        public int Level => level;
        public int Experience => experience;
        public int TotalExperience => totalExperience;
        public int ExperienceToNextLevel => GetExperienceToNextLevel(level);

        /// <summary>Extra logs the player can carry at the current level.</summary>
        public int BonusCarryLogs =>
            (level >= 4 ? 1 : 0) +
            (level >= 7 ? 1 : 0) +
            (level >= 10 ? 1 : 0);

        public float BonusMaxHp =>
            (level >= 2 ? 10f : 0f) +
            (level >= 5 ? 10f : 0f) +
            (level >= 8 ? 10f : 0f);

        public float BonusMaxStamina =>
            (level >= 3 ? 10f : 0f) +
            (level >= 6 ? 10f : 0f) +
            (level >= 9 ? 10f : 0f);

        public float StaminaRegenMultiplier =>
            Mathf.Min(1.5f, 1f + 0.1f * Mathf.Floor((level - 1) * 0.5f));

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            level = Mathf.Max(1, startingLevel);
            experience = Mathf.Max(0, startingExperience);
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
            ApplyProgression();
            Publish();
        }

        #region Experience

        public void AddExperience(int amount, string source = null)
        {
            if (amount <= 0) return;

            experience += amount;
            totalExperience += amount;

            int levelsGained = 0;
            while (experience >= GetExperienceToNextLevel(level) && level < 100)
            {
                experience -= GetExperienceToNextLevel(level);
                level++;
                levelsGained++;
            }

            ApplyProgression();
            Publish();

            if (levelsGained > 0)
            {
                for (int i = 0; i < levelsGained; i++)
                {
                    int gainedLevel = level - levelsGained + i + 1;
                    GameSignals.Emit($"progression.level.{gainedLevel}", 1f);
                    OnLevelUp?.Invoke(gainedLevel);
                }

                GameSignals.Emit("progression.levelup", levelsGained);
                Debug.Log($"[Progression] Level {level} reached from '{source ?? "gameplay"}'.");
            }
        }

        public void SetLevelAndExperience(int newLevel, int newExperience, int newTotalExperience)
        {
            level = Mathf.Clamp(newLevel, 1, 100);
            experience = Mathf.Max(0, newExperience);
            if (experience >= GetExperienceToNextLevel(level))
            {
                experience = GetExperienceToNextLevel(level) - 1;
            }

            totalExperience = Mathf.Max(totalExperience, Mathf.Max(0, newTotalExperience));
            ApplyProgression();
            Publish();
        }

        public static int GetExperienceToNextLevel(int currentLevel)
        {
            return 100 + Mathf.Max(0, currentLevel - 1) * 75;
        }

        public static int GetBlueprintUnlockLevel(int blueprintIndex)
        {
            switch (blueprintIndex)
            {
                case 0: return 1; // Palisade
                case 1: return 1; // Gate
                case 2: return 2; // Watchtower
                case 3: return 3; // Amber spotlight
                case 4: return 5; // Barracks
                case 5: return 4; // Bear trap
                default: return 1;
            }
        }

        public bool IsBlueprintUnlocked(int blueprintIndex)
        {
            return level >= GetBlueprintUnlockLevel(blueprintIndex);
        }

        public string GetNextPerkText()
        {
            int next = level + 1;
            string perk = GetPerkForLevel(next);
            return string.IsNullOrEmpty(perk)
                ? "Все улучшения открыты"
                : $"Ур. {next}: {perk}";
        }

        public static string GetPerkForLevel(int targetLevel)
        {
            switch (targetLevel)
            {
                case 2: return "+10 HP · чертёж смотровой вышки";
                case 3: return "+10 стамины · чертёж УФ-прожектора";
                case 4: return "+1 бревно на плече · чертёж капкана";
                case 5: return "+10 HP · чертёж барака";
                case 6: return "+10 стамины";
                case 7: return "+1 бревно на плече";
                case 8: return "+10 HP";
                case 9: return "+10 стамины";
                case 10: return "+1 бревно на плече";
                default: return string.Empty;
            }
        }

        #endregion

        #region Wiring to gameplay

        public void ApplyProgression()
        {
            if (applyingProgression) return;
            applyingProgression = true;

            try
            {
                if (EconomyManager.Instance != null)
                {
                    EconomyManager.Instance.SetMaxShoulderLogs(3 + BonusCarryLogs);
                }

                PlayerStats stats = PlayerStats.Instance;
                if (stats == null)
                {
                    GameObject player = GameObject.FindGameObjectWithTag("Player");
                    if (player != null)
                    {
                        stats = player.GetComponent<PlayerStats>();
                        if (stats == null) stats = player.GetComponentInChildren<PlayerStats>();
                    }
                }

                if (stats != null)
                {
                    stats.ApplyMaxVitals(100f + BonusMaxHp, 100f + BonusMaxStamina);
                }            }
            finally
            {
                applyingProgression = false;
            }

            OnPerksChanged?.Invoke();
            GameSignals.Emit("progression.changed", level);
        }

        private void HandleSignal(string key, float amount)
        {
            if (string.IsNullOrWhiteSpace(key)) return;

            if (key == "mutant.killed")
            {
                AddExperience(Mathf.RoundToInt(20f * Mathf.Max(1f, amount)), key);
            }
            else if (key == "structure.completed")
            {
                AddExperience(Mathf.RoundToInt(15f * Mathf.Max(1f, amount)), key);
            }
            else if (key == "night.survived")
            {
                AddExperience(150, key);
            }
            else if (key == "beacon.sos")
            {
                AddExperience(250, key);
            }
            else if (key == "npc.talked")
            {
                if (!npcTalkExperienceAwarded)
                {
                    npcTalkExperienceAwarded = true;
                    AddExperience(40, key);
                }
            }
            else if (key.StartsWith("resource.gain.", StringComparison.Ordinal))
            {
                AddExperience(GetResourceExperience(key) * Mathf.Max(1, Mathf.RoundToInt(amount)), key);
            }
            else if (key.StartsWith("zone.enter.", StringComparison.Ordinal))
            {
                if (!visitedZones.Contains(key))
                {
                    visitedZones.Add(key);
                    AddExperience(75, key);
                }
            }
            else if (key.StartsWith("day.reached.", StringComparison.Ordinal))
            {
                AddExperience(30, key);
            }
        }

        private static int GetResourceExperience(string signalKey)
        {
            if (signalKey.EndsWith(nameof(ResourceType.TectonicAmber), StringComparison.Ordinal)) return 15;
            if (signalKey.EndsWith(nameof(ResourceType.SporeGland), StringComparison.Ordinal)) return 10;
            if (signalKey.EndsWith(nameof(ResourceType.SporeJar), StringComparison.Ordinal)) return 12;
            if (signalKey.EndsWith(nameof(ResourceType.Scrap), StringComparison.Ordinal)) return 2;
            if (signalKey.EndsWith(nameof(ResourceType.Fuel), StringComparison.Ordinal)) return 2;
            if (signalKey.EndsWith(nameof(ResourceType.Provisions), StringComparison.Ordinal)) return 2;
            if (signalKey.EndsWith(nameof(ResourceType.Fish), StringComparison.Ordinal)) return 5;
            if (signalKey.EndsWith(nameof(ResourceType.Meat), StringComparison.Ordinal)) return 4;
            if (signalKey.EndsWith(nameof(ResourceType.Hide), StringComparison.Ordinal)) return 6;
            if (signalKey.EndsWith(nameof(ResourceType.RifleAmmo), StringComparison.Ordinal)) return 1;
            if (signalKey.EndsWith(nameof(ResourceType.Arrow), StringComparison.Ordinal)) return 1;
            if (signalKey.EndsWith(nameof(ResourceType.Bolt), StringComparison.Ordinal)) return 1;
            return 1;
        }

        private void Publish()
        {
            OnExperienceChanged?.Invoke(level, experience, ExperienceToNextLevel);
        }

        #endregion

        #region Save / Load

        [Serializable]
        private class ProgressionSaveData
        {
            public int level = 1;
            public int experience;
            public int totalExperience;
            public bool npcTalkExperienceAwarded;
            public List<string> visitedZones = new List<string>();
        }

        public string ExportStateJson()
        {
            ProgressionSaveData data = new ProgressionSaveData
            {
                level = level,
                experience = experience,
                totalExperience = totalExperience,
                npcTalkExperienceAwarded = npcTalkExperienceAwarded,
                visitedZones = new List<string>(visitedZones)
            };
            return JsonUtility.ToJson(data);
        }

        public void ImportStateJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;

            ProgressionSaveData data = JsonUtility.FromJson<ProgressionSaveData>(json);
            if (data == null) return;

            visitedZones.Clear();
            if (data.visitedZones != null)
            {
                foreach (string zone in data.visitedZones)
                {
                    if (!string.IsNullOrWhiteSpace(zone)) visitedZones.Add(zone);
                }
            }

            npcTalkExperienceAwarded = data.npcTalkExperienceAwarded;
            SetLevelAndExperience(data.level, data.experience, data.totalExperience);
        }

        #endregion
    }
}
