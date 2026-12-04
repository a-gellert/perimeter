using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Perimeter.Core;
using Perimeter.Player;
using Perimeter.AI;

namespace Perimeter.Environment
{
    /// <summary>
    /// Coordinates nocturnal mutant assaults using the 5-day "Sawtooth" difficulty cycle:
    /// - Days 1-2 (Adaptation): 2-4 basic Sleepers
    /// - Days 3-4 (Escalation): Dual-flank attacks with agile Skinners
    /// - Day 5 (Peak - Blood Eclipse): Full assault led by Geo-Titan Boss
    /// - Day 6 (Respite): Zero nocturnal attacks for repairs and rest.
    /// Ported directly from Godot's NightRaidManager.
    /// </summary>
    public class NightRaidManager : MonoBehaviour
    {
        [Header("Enemy Prefabs")]
        [SerializeField] private GameObject sleeperPrefab;
        [SerializeField] private GameObject skinnerPrefab;
        [SerializeField] private GameObject geoTitanPrefab;

        [Header("Spawn Locations")]
        [Tooltip("Anchor the raid spawns around (usually the outpost/cabin). Falls back to the player, then spawnCenterFallback.")]
        [SerializeField] private Transform raidCenter;
        [Tooltip("Optional explicit spawn locations. When empty, a ring is generated around the raid center.")]
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private float spawnRadius = 45.0f;
        [Tooltip("How far a generated spawn position may be snapped onto the NavMesh.")]
        [SerializeField] private float navMeshSampleRadius = 20.0f;
        [Tooltip("Used only when no raid center or player exists.")]
        [SerializeField] private Vector3 spawnCenterFallback = new Vector3(380f, 16f, 204f);

        // Guards against the manager reacting to the event it raises itself.
        private bool isRaisingRaidStarted;

        // Only enemies spawned by this manager count toward the "raid active"
        // query used by the sleep dialog. The scene contains a few ambient
        // sleeping mutants that must not block resting.
        private readonly List<GameObject> activeRaidEnemies = new List<GameObject>();
        private bool raidActive;

        public static NightRaidManager Instance { get; private set; }

        /// <summary>
        /// True while at least one raid-spawned mutant is still alive.
        /// Ends naturally when the last attacker dies, or at dawn.
        /// </summary>
        public bool IsRaidActive
        {
            get
            {
                if (!raidActive) return false;

                activeRaidEnemies.RemoveAll(enemy => enemy == null);
                foreach (GameObject enemy in activeRaidEnemies)
                {
                    MutantBase mutant = enemy.GetComponent<MutantBase>();
                    if (mutant != null && mutant.IsAlive) return true;
                }

                raidActive = false;
                activeRaidEnemies.Clear();
                return false;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            GameEvents.OnDayPhaseChanged += HandleDayPhaseChanged;
            GameEvents.OnNightRaidStarted += HandleNightRaidStarted;
        }

        private void OnDisable()
        {
            GameEvents.OnDayPhaseChanged -= HandleDayPhaseChanged;
            GameEvents.OnNightRaidStarted -= HandleNightRaidStarted;
        }

        private void HandleDayPhaseChanged(DayPhase phase)
        {
            // Guard against a stale delegate kept alive by a disabled domain reload.
            if (this == null) return;

            if (phase == DayPhase.NIGHT)
            {
                StartNightRaid();
            }
            else if (phase == DayPhase.DAWN)
            {
                raidActive = false;
                activeRaidEnemies.Clear();
                GameEvents.TriggerNightRaidEnded();
            }
        }

        /// <summary>
        /// External raid request (e.g. RescueRadioBeacon SOS). Forces a peak assault
        /// immediately instead of waiting for the next night phase.
        /// </summary>
        private void HandleNightRaidStarted(int wave)
        {
            if (this == null) return; // stale delegate guard
            if (isRaisingRaidStarted) return;

            Debug.Log($"[NightRaidManager] External raid request (wave {wave}) — launching peak assault.");
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX2D("alarm_bell", 1.0f);
            }

            SpawnWave(6, 3, true, wakeImmediately: true);
        }

        public void StartNightRaid()
        {
            int day = TimeManager.Instance != null ? TimeManager.Instance.CurrentDay : 1;
            int cycleDay = ((day - 1) % 6) + 1; // 1 to 6

            Debug.Log($"[NightRaidManager] Starting Night {day} (Cycle Day {cycleDay})");

            isRaisingRaidStarted = true;
            try
            {
                GameEvents.TriggerNightRaidStarted(day);
            }
            finally
            {
                isRaisingRaidStarted = false;
            }

            if (cycleDay == 6)
            {
                Debug.Log("[NightRaidManager] Day 6 Respite Night — No mutant spawns.");
                return;
            }

            // Play alarm bell
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX2D("alarm_bell", 1.0f);
            }

            int sleepersToSpawn = 0;
            int skinnersToSpawn = 0;
            bool spawnBoss = false;

            if (cycleDay <= 2)
            {
                sleepersToSpawn = 3;
            }
            else if (cycleDay <= 4)
            {
                sleepersToSpawn = 5;
                skinnersToSpawn = 2;
            }
            else if (cycleDay == 5)
            {
                sleepersToSpawn = 6;
                skinnersToSpawn = 3;
                spawnBoss = true;
            }

            SpawnWave(sleepersToSpawn, skinnersToSpawn, spawnBoss);
        }

        private void SpawnWave(int sleepers, int skinners, bool boss, bool wakeImmediately = false)
        {
            Vector3 center = ResolveSpawnCenter();
            bool spawnedAny = false;

            for (int i = 0; i < sleepers; i++)
            {
                spawnedAny |= SpawnAtRandomRim(sleeperPrefab, center, wakeImmediately);
            }
            for (int i = 0; i < skinners; i++)
            {
                spawnedAny |= SpawnAtRandomRim(skinnerPrefab, center, wakeImmediately);
            }
            if (boss && geoTitanPrefab != null)
            {
                spawnedAny |= SpawnAtRandomRim(geoTitanPrefab, center, wakeImmediately);
            }

            if (spawnedAny) raidActive = true;
        }

        private Vector3 ResolveSpawnCenter()
        {
            if (raidCenter != null) return raidCenter.position;

            if (spawnPoints != null && spawnPoints.Length > 0 && spawnPoints[0] != null)
            {
                return spawnPoints[0].position;
            }

            PlayerController player = FindFirstObjectByType<PlayerController>();
            if (player != null) return player.transform.position;

            return spawnCenterFallback;
        }

        private bool SpawnAtRandomRim(GameObject prefab, Vector3 center, bool wakeImmediately)
        {
            if (prefab == null)
            {
                Debug.LogWarning("[NightRaidManager] Cannot spawn wave: enemy prefab is not assigned.");
                return false;
            }

            Vector3 spawnPos = PickSpawnPosition(center);

            GameObject spawned = Instantiate(prefab, spawnPos, Quaternion.identity);
            activeRaidEnemies.Add(spawned);

            if (wakeImmediately)
            {
                StartCoroutine(WakeNextFrame(spawned));
            }

            return true;
        }

        private Vector3 PickSpawnPosition(Vector3 center)
        {
            Vector3 candidate;

            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                Transform point = spawnPoints[Random.Range(0, spawnPoints.Length)];
                candidate = point != null ? point.position : RandomRimPosition(center);
            }
            else
            {
                candidate = RandomRimPosition(center);
            }

            // Spawns must sit on the baked NavMesh or the agents will never move.
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, navMeshSampleRadius, NavMesh.AllAreas))
            {
                candidate = hit.position;
            }

            return candidate;
        }

        private Vector3 RandomRimPosition(Vector3 center)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            return center + new Vector3(Mathf.Cos(angle) * spawnRadius, 0f, Mathf.Sin(angle) * spawnRadius);
        }

        private IEnumerator WakeNextFrame(GameObject spawned)
        {
            // Yield so MutantBase.Start (which may put the mutant to sleep during
            // daytime) has already run before we force it awake.
            yield return null;

            if (spawned == null) yield break;

            MutantBase mutant = spawned.GetComponent<MutantBase>();
            if (mutant != null && mutant.IsAlive)
            {
                mutant.WakeUp();
            }
        }
    }
}
