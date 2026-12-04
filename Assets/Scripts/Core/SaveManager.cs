using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perimeter.Core
{
    [Serializable]
    public class SaveData
    {
        public int Version;
        public int Slot;
        public int Day;
        public float Hour;
        public int Phase;
        public long SavedAtUtcTicks;

        // Player
        public Vector3 PlayerPosition;
        public float PlayerRotationY;
        public float HP;
        public float Stamina;
        public float Hunger;
        public float Fatigue;
        public int CarriedLogs;
        public int PlayerRations;

        // Base Resources
        public int BaseLogs;
        public int BaseScrap;
        public int BaseFuel;
        public int BaseRations;
        public int BaseAmber;
        public int BaseSpores;
        public int BaseAmmo;
        public int BaseMeat;
        public int BaseHides;

        // Added in save version 4
        public int BaseRawSpores;
        public int BaseArrows;
        public int BaseBolts;
        public int BaseFish;

        // Quest & world event runtime state (JSON payloads keep saves extensible)
        public string QuestStateJson;
        public string WorldEventStateJson;
        public string ProgressionStateJson;
        public string StoryStateJson;
        public string StructureStateJson;
    }

    /// <summary>
    /// Save and Load system for Perimeter with multi-slot support.
    /// Slot 0 = Dawn autosave, Slots 1-3 = Manual saves.
    /// </summary>
    public class SaveManager : MonoBehaviour
    {
        public const int MaxSlots = 4;
        private const int CurrentSaveVersion = 5;
        private const int VitalsVersion = 2;

        public static SaveManager Instance { get; private set; }

        /// <summary>True while a save slot is being loaded, so systems can avoid replaying start events.</summary>
        public static bool IsLoadingSavedGame { get; private set; }

        /// <summary>Slot requested by the main menu; applied after the gameplay scene starts.</summary>
        public static int PendingLoadSlot { get; private set; } = -1;

        public static bool HasPendingLoad => PendingLoadSlot >= 0;

        private bool suppressAutosave;
        private bool autosaveQueued;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // The gameplay scene keeps SaveManager on the shared
                // === CORE_MANAGERS === object. Destroy only this component,
                // never the GameObject that holds the other managers.
                Destroy(this);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Instance = null;
        }

        private void OnEnable()
        {
            GameEvents.OnDayPhaseChanged += HandleDayPhaseChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnDayPhaseChanged -= HandleDayPhaseChanged;
        }

        /// <summary>
        /// Creates a persistent SaveManager when the main menu is loaded directly
        /// (the main menu scene has no gameplay managers of its own).
        /// </summary>
        public static SaveManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            GameObject go = new GameObject("[SaveManager]");
            return go.AddComponent<SaveManager>();
        }

        private void HandleDayPhaseChanged(DayPhase phase)
        {
            // Autosave at DAWN. Defer by one frame so other DAWN listeners
            // (night survived signal, quest completion, world events) finish first.
            if (phase == DayPhase.DAWN && !suppressAutosave && !autosaveQueued)
            {
                StartCoroutine(AutosaveDawnAfterFrame());
            }
        }

        private IEnumerator AutosaveDawnAfterFrame()
        {
            autosaveQueued = true;
            yield return null;
            autosaveQueued = false;

            if (suppressAutosave) yield break;

            SaveGame(0);
            Debug.Log("[SaveManager] Dawn Autosave completed (Slot 0).");
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || !HasPendingLoad) return;

            int slot = PendingLoadSlot;
            PendingLoadSlot = -1;
            StartCoroutine(ApplyPendingSaveAfterStart(slot));
        }

        private IEnumerator ApplyPendingSaveAfterStart(int slot)
        {
            // sceneLoaded fires before scene Start() methods. Wait one frame so
            // TimeManager/PlayerStats Start() cannot overwrite the loaded values.
            yield return null;

            SaveData data = ReadSaveFile(slot);
            if (data == null)
            {
                IsLoadingSavedGame = false;
                yield break;
            }

            try
            {
                ApplyLoadedData(data);
                Debug.Log($"[SaveManager] Continued from slot {slot}.");
            }
            finally
            {
                IsLoadingSavedGame = false;
            }
        }

        private static string GetSavePath(int slot)
        {
            return Path.Combine(Application.persistentDataPath, $"save_slot_{slot}.json");
        }

        public string GetSaveFilePath(int slot)
        {
            return GetSavePath(slot);
        }

        public bool HasSave(int slot)
        {
            return File.Exists(GetSavePath(slot));
        }

        public static bool SaveExists(int slot)
        {
            return File.Exists(GetSavePath(slot));
        }

        /// <summary>Returns the most recently written save slot, or -1 if none exist.</summary>
        public static int GetNewestSaveSlot()
        {
            int newestSlot = -1;
            DateTime newestWrite = DateTime.MinValue;

            for (int i = 0; i < MaxSlots; i++)
            {
                string path = GetSavePath(i);
                if (!File.Exists(path)) continue;

                DateTime writeTime = File.GetLastWriteTimeUtc(path);
                if (writeTime > newestWrite)
                {
                    newestWrite = writeTime;
                    newestSlot = i;
                }
            }

            return newestSlot;
        }

        /// <summary>Queues a slot to be applied once the gameplay scene finishes loading.</summary>
        public static bool RequestLoad(int slot)
        {
            if (!SaveExists(slot))
            {
                Debug.LogWarning($"[SaveManager] Cannot continue: slot {slot} does not exist.");
                return false;
            }

            PendingLoadSlot = slot;
            IsLoadingSavedGame = true;
            return true;
        }

        public static void CancelPendingLoad()
        {
            PendingLoadSlot = -1;
            IsLoadingSavedGame = false;
        }

        /// <summary>
        /// Prepares a clean run. The dawn autosave slot is removed so a death
        /// before the first autosave cannot silently load the previous run.
        /// Manual slots are kept intact.
        /// </summary>
        public static void StartNewRun()
        {
            CancelPendingLoad();

            try
            {
                string autosavePath = GetSavePath(0);
                if (File.Exists(autosavePath))
                {
                    File.Delete(autosavePath);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveManager] Could not clear the autosave slot: {exception.Message}");
            }
        }

        public void SaveGame(int slot)
        {
            SaveData data = new SaveData
            {
                Version = CurrentSaveVersion,
                Slot = slot,
                SavedAtUtcTicks = DateTime.UtcNow.Ticks,
                Day = TimeManager.Instance != null ? TimeManager.Instance.CurrentDay : 1,
                Hour = TimeManager.Instance != null ? TimeManager.Instance.CurrentHour : 7.0f,
                Phase = TimeManager.Instance != null ? (int)TimeManager.Instance.CurrentPhase : 1
            };

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                data.PlayerPosition = player.transform.position;
                data.PlayerRotationY = player.transform.eulerAngles.y;

                var stats = player.GetComponentInChildren<Player.PlayerStats>();
                if (stats != null)
                {
                    data.HP = stats.CurrentHp;
                    data.Stamina = stats.CurrentStamina;
                    data.Hunger = stats.Hunger;
                    data.Fatigue = stats.Fatigue;
                }
            }

            if (EconomyManager.Instance != null)
            {
                data.CarriedLogs = EconomyManager.Instance.PlayerLogs;
                data.PlayerRations = EconomyManager.Instance.PlayerRations;
                data.BaseLogs = EconomyManager.Instance.BaseLogs;
                data.BaseScrap = EconomyManager.Instance.BaseScrap;
                data.BaseFuel = EconomyManager.Instance.BaseFuel;
                data.BaseRations = EconomyManager.Instance.BaseRations;
                data.BaseAmber = EconomyManager.Instance.BaseAmber;
                data.BaseSpores = EconomyManager.Instance.BaseCannedSpores;
                data.BaseRawSpores = EconomyManager.Instance.BaseRawSpores;
                data.BaseAmmo = EconomyManager.Instance.BaseAmmoRifle;
                data.BaseArrows = EconomyManager.Instance.BaseArrows;
                data.BaseBolts = EconomyManager.Instance.BaseBolts;
                data.BaseFish = EconomyManager.Instance.BaseFish;
                data.BaseMeat = EconomyManager.Instance.BaseMeat;
                data.BaseHides = EconomyManager.Instance.BaseHides;
            }

            if (Perimeter.Quests.QuestManager.Instance != null)
            {
                data.QuestStateJson = Perimeter.Quests.QuestManager.Instance.ExportStateJson();
            }

            if (Perimeter.Events.WorldEventManager.Instance != null)
            {
                data.WorldEventStateJson = Perimeter.Events.WorldEventManager.Instance.ExportStateJson();
            }

            if (ProgressionManager.Instance != null)
            {
                data.ProgressionStateJson = ProgressionManager.Instance.ExportStateJson();
            }

            if (StoryDirector.Instance != null)
            {
                data.StoryStateJson = StoryDirector.Instance.ExportStateJson();
            }

            Perimeter.Building.ArchitectBuilder architect = FindFirstObjectByType<Perimeter.Building.ArchitectBuilder>();
            if (architect != null)
            {
                data.StructureStateJson = architect.ExportStructuresJson();
            }

            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(GetSavePath(slot), json);
            Debug.Log($"[SaveManager] Saved game to slot {slot}.");
        }

        public SaveData LoadGame(int slot)
        {
            SaveData data = ReadSaveFile(slot);
            if (data == null)
            {
                Debug.LogWarning($"[SaveManager] No save found for slot {slot}.");
                return null;
            }

            ApplyLoadedData(data);
            Debug.Log($"[SaveManager] Successfully loaded save from slot {slot}.");
            return data;
        }

        /// <summary>Reads a slot without applying it, for menu previews.</summary>
        public SaveData PeekSave(int slot)
        {
            return ReadSaveFile(slot);
        }

        public bool DeleteSave(int slot)
        {
            try
            {
                string path = GetSavePath(slot);
                if (!File.Exists(path)) return false;
                File.Delete(path);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveManager] Could not delete slot {slot}: {exception.Message}");
                return false;
            }
        }

        private static SaveData ReadSaveFile(int slot)
        {
            string path = GetSavePath(slot);
            if (!File.Exists(path)) return null;

            try
            {
                string json = File.ReadAllText(path);
                return JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[SaveManager] Failed to read slot {slot}: {exception.Message}");
                return null;
            }
        }

        private void ApplyLoadedData(SaveData data)
        {
            // Saves created before vitals/rations were serialized contain only
            // zero defaults. Fall back to the starting values in that case.
            bool legacySave = data.Version < VitalsVersion;

            float hp = legacySave ? 100f : data.HP;
            float stamina = legacySave ? 100f : data.Stamina;
            float hunger = legacySave ? 100f : data.Hunger;
            float fatigue = legacySave ? 0f : data.Fatigue;

            int baseRations = data.BaseRations;
            int playerRations = data.PlayerRations;
            if (legacySave)
            {
                if (baseRations <= 0) baseRations = 10;
                if (playerRations <= 0) playerRations = 2;
            }

            suppressAutosave = true;
            try
            {
                if (TimeManager.Instance != null)
                {
                    TimeManager.Instance.SetTime(data.Hour, data.Day);
                }

                if (EconomyManager.Instance != null)
                {
                    bool hasAmmoDetails = data.Version >= 4;
                    EconomyManager.Instance.LoadData(
                        data.BaseLogs,
                        data.BaseScrap,
                        data.BaseFuel,
                        baseRations,
                        data.BaseAmber,
                        data.BaseSpores,
                        data.BaseAmmo,
                        data.CarriedLogs,
                        playerRations,
                        hasAmmoDetails ? data.BaseArrows : -1,
                        hasAmmoDetails ? data.BaseBolts : -1,
                        hasAmmoDetails ? data.BaseFish : -1,
                        data.BaseMeat,
                        data.BaseHides,
                        hasAmmoDetails ? data.BaseRawSpores : -1);
                }

                var player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                {
                    player.transform.position = data.PlayerPosition;
                    player.transform.rotation = Quaternion.Euler(0f, data.PlayerRotationY, 0f);

                    var stats = player.GetComponentInChildren<Player.PlayerStats>();
                    if (stats != null)
                    {
                        stats.LoadState(hp, stamina, hunger, fatigue);
                    }
                }

                if (!string.IsNullOrWhiteSpace(data.QuestStateJson) && Perimeter.Quests.QuestManager.Instance != null)
                {
                    Perimeter.Quests.QuestManager.Instance.ImportStateJson(data.QuestStateJson);
                }

                if (!string.IsNullOrWhiteSpace(data.WorldEventStateJson) && Perimeter.Events.WorldEventManager.Instance != null)
                {
                    Perimeter.Events.WorldEventManager.Instance.ImportStateJson(data.WorldEventStateJson);
                }

                if (!string.IsNullOrWhiteSpace(data.ProgressionStateJson) && ProgressionManager.Instance != null)
                {
                    ProgressionManager.Instance.ImportStateJson(data.ProgressionStateJson);
                }
                else if (ProgressionManager.Instance != null)
                {
                    ProgressionManager.Instance.ApplyProgression();
                }

                if (!string.IsNullOrWhiteSpace(data.StoryStateJson) && StoryDirector.Instance != null)
                {
                    StoryDirector.Instance.ImportStateJson(data.StoryStateJson);
                }

                Perimeter.Building.ArchitectBuilder architect = FindFirstObjectByType<Perimeter.Building.ArchitectBuilder>();
                if (architect != null)
                {
                    architect.ImportStructuresJson(data.StructureStateJson);
                }
            }
            finally
            {
                suppressAutosave = false;
            }
        }
    }
}
