using System;
using UnityEngine;
using UnityEngine.AI;
using Perimeter.Core;
using Perimeter.Interaction;

namespace Perimeter.AI
{
    public enum MutantState
    {
        Sleeping,
        Chasing,
        Attacking,
        Rooted,
        Dead
    }

    /// <summary>
    /// Base class for all photo-sensitive infected mutants in Perimeter.
    /// Handles day/night sleeping, daytime stealth harvesting, NavMesh pathfinding,
    /// UV thermal scorch damage, and wall assault.
    /// Ported directly from Godot's MutantBase.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class MutantBase : MonoBehaviour, IInteractable
    {
        [Header("Stats")]
        [SerializeField] protected float maxHealth = 70.0f;
        [SerializeField] protected float currentHealth = 70.0f;
        [SerializeField] protected float attackDamage = 15.0f;
        [SerializeField] protected float attackRate = 1.2f;
        [SerializeField] protected float attackRange = 2.0f;
        [SerializeField] protected float baseSpeed = 4.0f;

        [Header("State")]
        [SerializeField] protected MutantState currentState = MutantState.Sleeping;
        [SerializeField] protected bool isGlandHarvested = false;

        [Header("Loot")]
        [SerializeField] protected GameObject sporeGlandPrefab;

        protected NavMeshAgent agent;
        protected Transform targetTransform;
        protected float lastAttackTime = -10f;
        protected float rootTimer = 0f;

        // Shared wall cache: rebuilding FindObjectsByType every frame for every
        // chasing mutant is expensive. Refresh occasionally instead.
        private static Building.GhostWall[] cachedWalls;
        private static float nextWallCacheRefresh;
        private const float WallCacheRefreshInterval = 2.0f;

        // Repath throttling and player transform caching for movement.
        private float nextDestinationTime;
        private float nextTargetSearchTime;
        private Vector3 lastDestination;
        private static Transform cachedPlayer;

        /// <summary>Raised every time the mutant lands an attack. Used by the view layer.</summary>
        public event Action AttackPerformed;
        /// <summary>Raised once when the mutant dies. Used by the view layer.</summary>
        public event Action Died;

        public bool IsAlive => currentState != MutantState.Dead && currentHealth > 0f;
        public MutantState CurrentState => currentState;
        public float CurrentHealth => currentHealth;
        public float BaseSpeed => baseSpeed;

        protected virtual void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            currentHealth = maxHealth;
            if (agent != null)
            {
                agent.speed = baseSpeed;
                agent.stoppingDistance = Mathf.Max(0.2f, attackRange * 0.7f);
                agent.autoBraking = true;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            }
            WarpToNavMesh();
        }

        protected virtual void Start()
        {
            gameObject.tag = "Enemy";
            WarpToNavMesh();

            // If spawned during night, wake up immediately
            if (TimeManager.Instance != null && TimeManager.Instance.CurrentPhase == DayPhase.NIGHT)
            {
                WakeUp();
            }
            else
            {
                currentState = MutantState.Sleeping;
                if (agent != null && agent.isOnNavMesh) agent.isStopped = true;
            }
        }

        /// <summary>
        /// Guarantees the agent is attached to the baked NavMesh before it starts chasing.
        /// Spawned or prefab-placed mutants can otherwise sit off-mesh and never move.
        /// </summary>
        private void WarpToNavMesh()
        {
            if (agent == null || agent.isOnNavMesh) return;

            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 6f, NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
            }
            else
            {
                Debug.LogWarning($"[MutantBase] {name} could not find a NavMesh position near {transform.position}.");
            }
        }

        protected virtual void OnEnable()
        {
            GameEvents.OnDayPhaseChanged += HandleDayPhaseChanged;
            GameEvents.OnNoiseEmitted += HandleNoiseEmitted;
        }

        protected virtual void OnDisable()
        {
            GameEvents.OnDayPhaseChanged -= HandleDayPhaseChanged;
            GameEvents.OnNoiseEmitted -= HandleNoiseEmitted;
        }

        protected virtual void Update()
        {
            if (!IsAlive) return;

            if (currentState == MutantState.Rooted)
            {
                rootTimer -= Time.deltaTime;
                if (rootTimer <= 0f)
                {
                    currentState = MutantState.Chasing;
                    if (agent != null && agent.isOnNavMesh) agent.isStopped = false;
                }
                return;
            }

            if (currentState == MutantState.Chasing)
            {
                UpdateChasing();
            }
            else if (currentState == MutantState.Attacking)
            {
                UpdateAttacking();
            }
        }

        protected virtual void UpdateChasing()
        {
            FindBestTarget();

            if (targetTransform == null || agent == null || !agent.isOnNavMesh) return;

            Vector3 targetPosition = targetTransform.position;

            // Re-path only when the target moved meaningfully or the path is stale.
            if (Time.time >= nextDestinationTime || (targetPosition - lastDestination).sqrMagnitude > 0.25f)
            {
                agent.SetDestination(targetPosition);
                lastDestination = targetPosition;
                nextDestinationTime = Time.time + 0.25f;
            }

            float dist = Vector3.Distance(transform.position, targetPosition);
            if (dist <= attackRange)
            {
                currentState = MutantState.Attacking;
                agent.isStopped = true;
            }
        }

        protected virtual void UpdateAttacking()
        {
            if (targetTransform == null)
            {
                currentState = MutantState.Chasing;
                if (agent != null && agent.isOnNavMesh) agent.isStopped = false;
                return;
            }

            float dist = Vector3.Distance(transform.position, targetTransform.position);
            if (dist > attackRange * 1.3f)
            {
                currentState = MutantState.Chasing;
                if (agent != null && agent.isOnNavMesh) agent.isStopped = false;
                return;
            }

            if (Time.time >= lastAttackTime + attackRate)
            {
                lastAttackTime = Time.time;
                PerformAttack();
            }
        }

        protected virtual void PerformAttack()
        {
            AttackPerformed?.Invoke();

            // Attack player
            Player.PlayerStats playerStats = targetTransform.GetComponent<Player.PlayerStats>();
            if (playerStats != null)
            {
                playerStats.TakeDamage(attackDamage);
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3D("chop", transform.position, 0.7f);
                return;
            }

            // Attack wall
            Building.GhostWall wall = targetTransform.GetComponent<Building.GhostWall>();
            if (wall != null)
            {
                wall.TakeDamage(attackDamage);
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3D("chop", transform.position, 0.9f);
                return;
            }

            // Attack gate
            Building.FortifiedGate gate = targetTransform.GetComponent<Building.FortifiedGate>();
            if (gate != null)
            {
                gate.TakeDamage(attackDamage);
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3D("chop", transform.position, 0.9f);
                return;
            }
        }

        protected virtual void FindBestTarget()
        {
            // Throttle target acquisition; the wall cache is refreshed separately.
            if (Time.time < nextTargetSearchTime && targetTransform != null) return;
            nextTargetSearchTime = Time.time + 0.2f;

            Transform player = GetPlayerTransform();

            // Prioritize player if within 25m
            if (player != null && (transform.position - player.position).sqrMagnitude <= 625f)
            {
                targetTransform = player;
                return;
            }

            // Otherwise target the closest completed wall
            RefreshWallCacheIfNeeded();

            float closestDistSq = float.MaxValue;
            Transform closestTarget = player;

            if (cachedWalls != null)
            {
                Vector3 position = transform.position;
                foreach (var w in cachedWalls)
                {
                    if (w == null || !w.IsCompleted) continue;

                    float d = (position - w.transform.position).sqrMagnitude;
                    if (d < closestDistSq)
                    {
                        closestDistSq = d;
                        closestTarget = w.transform;
                    }
                }
            }

            targetTransform = closestTarget;
        }

        private static Transform GetPlayerTransform()
        {
            if (cachedPlayer != null) return cachedPlayer;

            if (Player.PlayerStats.Instance != null)
            {
                cachedPlayer = Player.PlayerStats.Instance.transform;
                return cachedPlayer;
            }

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) cachedPlayer = player.transform;
            return cachedPlayer;
        }

        private static void RefreshWallCacheIfNeeded()
        {
            if (cachedWalls != null && Time.time < nextWallCacheRefresh) return;

            cachedWalls = FindObjectsByType<Building.GhostWall>(FindObjectsSortMode.None);
            nextWallCacheRefresh = Time.time + WallCacheRefreshInterval;
        }

        private void HandleDayPhaseChanged(DayPhase phase)
        {
            if (phase == DayPhase.NIGHT)
            {
                WakeUp();
            }
            else if (phase == DayPhase.DAY)
            {
                // Retreat to sleep if not under attack
                currentState = MutantState.Sleeping;
                if (agent != null && agent.isOnNavMesh) agent.isStopped = true;
            }
        }

        private void HandleNoiseEmitted(Vector3 noisePos, float radius)
        {
            if (currentState == MutantState.Sleeping)
            {
                if (Vector3.Distance(transform.position, noisePos) <= radius)
                {
                    WakeUp();
                }
            }
        }

        public void WakeUp()
        {
            if (!IsAlive) return;

            WarpToNavMesh();
            currentState = MutantState.Chasing;
            if (agent != null && agent.isOnNavMesh) agent.isStopped = false;

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX3D("mutant_growl", transform.position, 1.0f);
            }
        }

        public virtual void TakeDamage(float amount, Vector3 hitPoint)
        {
            if (!IsAlive) return;

            currentHealth -= amount;
            if (currentState == MutantState.Sleeping)
            {
                WakeUp();
            }

            if (currentHealth <= 0f)
            {
                Die();
            }
        }

        public virtual void TakeThermalDamage(float damage)
        {
            if (!IsAlive) return;

            currentHealth -= damage;
            // UV thermal burn slows down speed
            if (agent != null) agent.speed = baseSpeed * 0.45f;

            if (currentHealth <= 0f)
            {
                Die();
            }
        }

        public void ApplyRoot(float duration)
        {
            currentState = MutantState.Rooted;
            rootTimer = duration;
            if (agent != null && agent.isOnNavMesh) agent.isStopped = true;
        }

        protected virtual void Die()
        {
            Died?.Invoke();
            currentState = MutantState.Dead;
            if (agent != null && agent.isOnNavMesh) agent.isStopped = true;

            GameSignals.Emit("mutant.killed");
            GameSignals.Emit($"mutant.killed.{GameSignals.NormalizeId(GetType().Name)}");

            // Spawn spore gland loot if not harvested
            if (!isGlandHarvested && EconomyManager.Instance != null)
            {
                EconomyManager.Instance.AddResource(ResourceType.SporeGland, 1);
            }

            Destroy(gameObject, 1.5f);
        }

        #region Stealth Harvest (IInteractable)
        public string GetInteractionPrompt()
        {
            if (currentState == MutantState.Sleeping && !isGlandHarvested)
            {
                return "[E] Скрытно срезать споровую железу (Стелс)";
            }
            return string.Empty;
        }

        public bool CanInteract(GameObject player)
        {
            return currentState == MutantState.Sleeping && !isGlandHarvested;
        }

        public void Interact(GameObject player)
        {
            if (currentState == MutantState.Sleeping && !isGlandHarvested)
            {
                isGlandHarvested = true;
                if (EconomyManager.Instance != null)
                {
                    EconomyManager.Instance.AddResource(ResourceType.SporeGland, 1);
                }
                TakeDamage(maxHealth, transform.position); // Stealth instant kill!
                Debug.Log("[MutantBase] Successfully harvested spore gland via stealth!");
            }
        }
        #endregion
    }
}
