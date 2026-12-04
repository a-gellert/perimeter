using UnityEngine;
using UnityEngine.AI;
using Perimeter.Core;
using Perimeter.Hunting;
using Perimeter.Interaction;
using Perimeter.Player;

namespace Perimeter.Environment
{
    public enum WildlifeKind
    {
        Rabbit,
        Squirrel,
        Deer,
        Boar,
        Wolf,
        Fox,
        Bear,
        Owl,
        Hedgehog
    }

    /// <summary>
    /// Lightweight ambient wildlife. Ground animals wander, flee from the
    /// player, and boars have a 50% chance to charge instead. Squirrels live
    /// on tree trunks and scamper up out of reach when approached.
    ///
    /// Huntable animals can be shot with the bow, crossbow or rifle and then
    /// harvested with [E] for meat and hides. Yields scale with the animal's
    /// individual body size.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class WildlifeAnimal : MonoBehaviour, IInteractable
    {
        [Header("Species")]
        [SerializeField] private WildlifeKind kind = WildlifeKind.Rabbit;
        [SerializeField] private bool arboreal = false;
        [SerializeField] private Transform visual;

        [Header("Movement")]
        [SerializeField] private float wanderSpeed = 1.1f;
        [SerializeField] private float fleeSpeed = 4.2f;
        [SerializeField] private float detectionRadius = 12.0f;
        [SerializeField] private float fleeDistance = 14.0f;
        [SerializeField] private float wanderRadius = 16.0f;
        [SerializeField] private float idleMin = 1.0f;
        [SerializeField] private float idleMax = 4.0f;

        [Header("Boar Aggression")]
        [SerializeField, Range(0f, 1f)] private float attackChance = 0.5f;
        [SerializeField] private float attackSpeed = 5.4f;
        [SerializeField] private float attackDamage = 12.0f;
        [SerializeField] private float attackRange = 1.9f;
        [SerializeField] private float attackCooldown = 1.5f;
        [SerializeField] private float loseInterestDistance = 26.0f;

        [Header("Squirrel")]
        [SerializeField] private float climbHeight = 3.2f;

        [Header("Presentation")]
        [SerializeField] private float bobAmplitude = 0.055f;
        [SerializeField] private float bobFrequency = 8.0f;

        [Header("Hunting")]
        [Tooltip("Base health at size 1.0. Configured per species in Awake.")]
        [SerializeField] private float maxHealth = 40.0f;
        [Tooltip("Random individual size applied by the WildlifeManager (0.8 - 1.3).")]
        [SerializeField] private float sizeScale = 1.0f;
        [SerializeField] private float corpseLifetime = 180.0f;

        /// <summary>Boars, wolves and bears stand their ground and charge.</summary>
        private bool CanCharge =>
            kind == WildlifeKind.Boar || kind == WildlifeKind.Wolf || kind == WildlifeKind.Bear;

        private enum State
        {
            Idle,
            Wander,
            Flee,
            Attack,
            Climb,
            Hidden,
            Dead
        }

        private NavMeshAgent agent;
        private PlayerStats player;
        private State state = State.Idle;
        private Vector3 home;
        private Vector3 visualBase;
        private Vector3 visualBaseScale = Vector3.one;
        private float stateTimer;
        private float nextWanderTime;
        private float lastAttackTime = -10f;
        private bool aggressionDecided;
        private bool aggressive;
        private float nextPlayerSearch;

        private float currentHealth;
        private bool isDead;
        private bool isHarvested;

        public WildlifeKind Kind => kind;
        public bool IsDead => isDead;
        public float SizeScale => sizeScale;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (visual == null)
            {
                Transform found = transform.Find("Visual");
                if (found != null) visual = found;
            }

            if (visual != null)
            {
                visualBase = visual.localPosition;
                visualBaseScale = visual.localScale;
            }

            ConfigureSpeciesDefaults();
            currentHealth = maxHealth;

            home = transform.position;

            if (arboreal)
            {
                if (agent != null)
                {
                    agent.enabled = false;
                }
            }
            else if (agent != null)
            {
                agent.speed = wanderSpeed;
                agent.angularSpeed = 300f;
                agent.acceleration = 12f;
                agent.stoppingDistance = 0.15f;
                agent.autoBraking = true;
            }
        }

        private void Start()
        {
            // Body size is applied by the spawner right after Instantiate, so
            // health is finalised here rather than in Awake.
            currentHealth = maxHealth * Mathf.Lerp(0.85f, 1.25f, Mathf.InverseLerp(0.8f, 1.3f, sizeScale));

            FindPlayer();
            if (arboreal)
            {
                state = State.Idle;
                stateTimer = Random.Range(1.0f, 3.0f);
            }
            else
            {
                PickWanderDestination();
            }
        }

        private void ConfigureSpeciesDefaults()
        {
            switch (kind)
            {
                case WildlifeKind.Rabbit:
                    maxHealth = 30f;
                    break;
                case WildlifeKind.Squirrel:
                    maxHealth = 14f;
                    break;
                case WildlifeKind.Deer:
                    maxHealth = 100f;
                    break;
                case WildlifeKind.Boar:
                    maxHealth = 175f;
                    break;
                case WildlifeKind.Wolf:
                    maxHealth = 130f;
                    break;
                case WildlifeKind.Fox:
                    maxHealth = 45f;
                    break;
                case WildlifeKind.Bear:
                    maxHealth = 340f;
                    break;
                case WildlifeKind.Owl:
                    maxHealth = 24f;
                    break;
                case WildlifeKind.Hedgehog:
                    maxHealth = 22f;
                    break;
            }
        }

        /// <summary>Called by the spawner to give each animal its own body size.</summary>
        public void ApplySizeVariation(float scale)
        {
            sizeScale = Mathf.Clamp(scale, 0.8f, 1.3f);

            if (visual != null)
            {
                visual.localScale = visualBaseScale * sizeScale;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (isDead) return;

            if (player == null && Time.time >= nextPlayerSearch)
            {
                FindPlayer();
            }

            if (arboreal)
            {
                UpdateSquirrel(dt);
                return;
            }

            if (player == null || agent == null || !agent.isOnNavMesh)
            {
                return;
            }

            float distanceToPlayer = Vector3.Distance(transform.position, player.transform.position);
            if (distanceToPlayer > 130f)
            {
                // Off-screen animals do not need pathfinding every frame.
                return;
            }

            if (distanceToPlayer <= detectionRadius &&
                state != State.Flee && state != State.Attack && state != State.Climb)
            {
                DecideFleeOrAttack();
            }

            switch (state)
            {
                case State.Idle:
                    stateTimer -= dt;
                    UpdateBob(0f);
                    if (stateTimer <= 0f) PickWanderDestination();
                    break;

                case State.Wander:
                    UpdateBob(agent.velocity.magnitude);
                    if (Time.time >= nextWanderTime || (!agent.pathPending && agent.remainingDistance <= 0.8f))
                    {
                        state = State.Idle;
                        stateTimer = Random.Range(idleMin, idleMax);
                    }
                    break;

                case State.Flee:
                    stateTimer -= dt;
                    UpdateBob(agent.velocity.magnitude);
                    if (stateTimer <= 0f || distanceToPlayer > detectionRadius * 1.8f)
                    {
                        state = State.Idle;
                        stateTimer = Random.Range(idleMin, idleMax);
                        // Roll the boar's 50% aggression again on the next approach.
                        aggressionDecided = false;
                        aggressive = false;
                    }
                    break;

                case State.Attack:
                    UpdateBob(agent.velocity.magnitude);
                    if (distanceToPlayer > loseInterestDistance)
                    {
                        state = State.Idle;
                        agent.speed = wanderSpeed;
                        aggressive = false;
                        aggressionDecided = false;
                        PickWanderDestination();
                        break;
                    }

                    if (distanceToPlayer <= attackRange)
                    {
                        agent.isStopped = true;
                        FacePoint(player.transform.position);
                        if (Time.time >= lastAttackTime + attackCooldown)
                        {
                            lastAttackTime = Time.time;
                            AttackPlayer();
                        }
                    }
                    else
                    {
                        agent.isStopped = false;
                        agent.speed = attackSpeed;
                        agent.SetDestination(player.transform.position);
                    }
                    break;
            }
        }

        private void UpdateSquirrel(float dt)
        {
            if (isDead) return;

            if (player == null)
            {
                state = State.Idle;
                return;
            }

            float distance = Vector3.Distance(transform.position, player.transform.position);

            if (state == State.Climb)
            {
                UpdateBob(2.5f);
                if (stateTimer <= 0f)
                {
                    state = State.Hidden;
                }
                return;
            }

            if (state == State.Hidden)
            {
                if (distance > detectionRadius * 1.6f && stateTimer <= 0f)
                {
                    // Climb back down after the player has moved away.
                    transform.position = home;
                    state = State.Idle;
                    stateTimer = Random.Range(idleMin, idleMax);
                }
                else
                {
                    stateTimer -= dt;
                }
                return;
            }

            stateTimer -= dt;
            if (distance <= detectionRadius)
            {
                BeginSquirrelClimb();
                return;
            }

            if (stateTimer <= 0f)
            {
                // Tiny shuffle around the trunk while idle.
                Vector3 offset = new Vector3(Random.Range(-0.18f, 0.18f), Random.Range(-0.12f, 0.12f),
                    Random.Range(-0.18f, 0.18f));
                transform.position = home + offset;
                stateTimer = Random.Range(idleMin, idleMax);
            }

            UpdateBob(0.3f);
        }

        private void BeginSquirrelClimb()
        {
            state = State.Climb;
            stateTimer = 1.35f;
            Vector3 away = transform.position - player.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            Vector3 target = home + away.normalized * 0.45f + Vector3.up * climbHeight;
            StartCoroutine(ClimbRoutine(target));
        }

        private System.Collections.IEnumerator ClimbRoutine(Vector3 target)
        {
            Vector3 start = transform.position;
            float time = 0f;
            while (time < 1.0f)
            {
                time += Time.deltaTime;
                transform.position = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, time));
                yield return null;
            }
            transform.position = target;
        }

        private void DecideFleeOrAttack()
        {
            if (!aggressionDecided)
            {
                aggressionDecided = true;
                aggressive = CanCharge && Random.value < attackChance;
            }

            if (aggressive)
            {
                state = State.Attack;
                agent.isStopped = false;
                agent.speed = attackSpeed;
                agent.SetDestination(player.transform.position);
            }
            else
            {
                BeginFlee();
            }
        }

        private void BeginFlee()
        {
            BeginFleeFrom(player != null ? player.transform.position : transform.position + transform.forward);
        }

        private void BeginFleeFrom(Vector3 threatPosition)
        {
            if (agent == null || !agent.isOnNavMesh) return;

            state = State.Flee;
            stateTimer = Random.Range(3.0f, 5.0f);
            agent.isStopped = false;
            agent.speed = fleeSpeed;

            Vector3 away = transform.position - threatPosition;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = transform.forward;
            away.Normalize();

            Vector3 desired = transform.position + away * fleeDistance;
            if (NavMesh.SamplePosition(desired, out NavMeshHit hit, 8f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
            }
            else
            {
                PickWanderDestination();
            }
        }

        private void PickWanderDestination()
        {
            if (agent == null || !agent.isOnNavMesh) return;

            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 circle = Random.insideUnitCircle * wanderRadius;
                Vector3 candidate = home + new Vector3(circle.x, 0f, circle.y);
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                {
                    state = State.Wander;
                    nextWanderTime = Time.time + Random.Range(4.0f, 8.0f);
                    agent.isStopped = false;
                    agent.speed = wanderSpeed;
                    agent.SetDestination(hit.position);
                    return;
                }
            }

            state = State.Idle;
            stateTimer = Random.Range(idleMin, idleMax);
        }

        private void AttackPlayer()
        {
            if (player == null) return;
            player.TakeDamage(attackDamage);
            AudioManager.Instance?.PlaySFX3D("swing_heavy", transform.position, 0.55f, 18f);
        }

        private void FacePoint(Vector3 point)
        {
            Vector3 flat = point - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(flat.normalized), Time.deltaTime * 8f);
        }

        private void UpdateBob(float speed)
        {
            if (visual == null || isDead) return;
            Vector3 pos = visualBase;
            if (speed > 0.1f)
            {
                float amount = Mathf.Clamp01(speed / Mathf.Max(0.1f, fleeSpeed));
                pos.y += Mathf.Abs(Mathf.Sin(Time.time * bobFrequency + (GetHashCode() & 0xFF))) *
                         bobAmplitude * amount;
            }
            visual.localPosition = Vector3.Lerp(visual.localPosition, pos, Time.deltaTime * 12f);
        }

        private void FindPlayer()
        {
            nextPlayerSearch = Time.time + 1.0f;
            player = Object.FindFirstObjectByType<PlayerStats>();
        }

        #region Hunting

        /// <summary>Called by arrows, bolts, bullets and melee.</summary>
        public void TakeDamage(float amount, Vector3 hitPoint)
        {
            if (isDead || amount <= 0f) return;

            currentHealth -= amount;

            if (currentHealth <= 0f)
            {
                Die(hitPoint);
                return;
            }

            ReactToHit(hitPoint);
        }

        private void ReactToHit(Vector3 hitPoint)
        {
            if (player == null) FindPlayer();

            if (arboreal)
            {
                BeginSquirrelClimb();
                return;
            }

            Vector3 threat = player != null ? player.transform.position : hitPoint;

            // Wounded boars are much more likely to turn and charge.
            if (CanCharge && Random.value < 0.75f)
            {
                aggressive = true;
                aggressionDecided = true;
                if (agent != null && agent.isOnNavMesh)
                {
                    state = State.Attack;
                    agent.isStopped = false;
                    agent.speed = attackSpeed;
                    agent.SetDestination(threat);
                    return;
                }
            }

            BeginFleeFrom(threat);
        }

        private void Die(Vector3 hitPoint)
        {
            isDead = true;
            state = State.Dead;
            StopAllCoroutines();

            if (agent != null)
            {
                if (agent.isOnNavMesh) agent.isStopped = true;
                agent.enabled = false;
            }

            // Keep the trigger collider so the corpse can be harvested, but
            // tip the body over so it reads as dead from a distance.
            Vector3 fallenPosition = transform.position + Vector3.up * 0.22f;
            transform.rotation = Quaternion.Euler(78f, transform.eulerAngles.y, 0f);
            transform.position = fallenPosition;

            if (visual != null)
            {
                visual.localPosition = visualBase + Vector3.down * 0.04f;
            }

            HuntingManager manager = HuntingManager.EnsureInstance();
            if (manager != null)
            {
                manager.NotifyKilled(kind, sizeScale, hitPoint);
            }

            AudioManager.Instance?.PlaySFX3D("chop", hitPoint, 0.55f, 18f);

            // Unharvested carcasses do not litter the world forever.
            Destroy(gameObject, Mathf.Max(20f, corpseLifetime));
        }

        public HuntingYield GetHuntingYield()
        {
            return HuntingManager.GetYield(kind, sizeScale);
        }

        public string GetInteractionPrompt()
        {
            if (!isDead || isHarvested) return string.Empty;

            HuntingYield yield = GetHuntingYield();
            string species = HuntingManager.GetSpeciesName(kind);
            string yieldText = yield.Meat > 0
                ? $"мясо ×{yield.Meat}, шкура ×{yield.Hide}"
                : $"шкура ×{yield.Hide}";
            return $"[E] Освежевать: {species} — {yieldText}";
        }

        public bool CanInteract(GameObject interactor)
        {
            return isDead && !isHarvested;
        }

        public void Interact(GameObject interactor)
        {
            if (!isDead || isHarvested) return;

            isHarvested = true;
            HuntingYield yield = GetHuntingYield();

            if (EconomyManager.Instance != null)
            {
                if (yield.Meat > 0)
                {
                    EconomyManager.Instance.AddResource(ResourceType.Meat, yield.Meat);
                }

                if (yield.Hide > 0)
                {
                    EconomyManager.Instance.AddResource(ResourceType.Hide, yield.Hide);
                }
            }

            HuntingManager.EnsureInstance()?.NotifyHarvested(kind, yield);
            AudioManager.Instance?.PlaySFX3D("chop", transform.position, 0.45f, 14f);

            Destroy(gameObject, 0.2f);
        }

        #endregion
    }
}

