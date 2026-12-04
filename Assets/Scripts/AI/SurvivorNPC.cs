using UnityEngine;
using UnityEngine.AI;
using Perimeter.Building;
using Perimeter.Core;
using Perimeter.Interaction;

namespace Perimeter.AI
{
    /// <summary>
    /// Survivor NPC assistant with two-shift duty (day gathering vs night sentry),
    /// fatigue tracking, shelter resting, and watchtower stationing.
    /// Moves between work / guard / rest stations on the baked NavMesh.
    /// Ported directly from Godot's SurvivorNPC.
    /// </summary>
    public class SurvivorNPC : MonoBehaviour, IInteractable
    {
        [Header("Identity & Shift")]
        [SerializeField] private string npcName = "Сергей";
        [SerializeField] private Shift currentShift = Shift.DayShift;
        [SerializeField] private float energy = 100.0f; // 100 = fresh, 0 = exhausted

        [Header("Work & Defense")]
        [SerializeField] private Transform currentStation;
        [SerializeField] private Transform dayWorkStation;
        [SerializeField] private Transform nightPostStation;
        [SerializeField] private Transform restStation;

        [Header("Movement")]
        [SerializeField] private float moveSpeed = 2.2f;
        [SerializeField] private float arriveDistance = 1.2f;

        [Header("Watchtower Climbing")]
        [Tooltip("When no explicit night post overrides it, a completed watchtower becomes the night sentry post.")]
        [SerializeField] private bool useWatchtowerAtNight = true;
        [SerializeField] private float climbSpeed = 1.8f;
        [SerializeField] private float ladderApproachDistance = 1.4f;

        private NavMeshAgent agent;
        private Coroutine climbRoutine;
        private bool isClimbing;
        private bool isOnTower;
        private Watchtower stationedTower;
        private Transform pendingStation;

        /// <summary>Raised when the player talks to this survivor.</summary>
        public event System.Action Interacted;

        public string NpcName => npcName;
        public Shift CurrentShift => currentShift;
        public float Energy => energy;
        public Transform CurrentStation => currentStation;
        public Transform DayWorkStation => dayWorkStation;
        public float MoveSpeed => moveSpeed;
        public bool IsClimbing => isClimbing;
        public bool IsOnTower => isOnTower;
        public bool IsAtWorkStation =>
            dayWorkStation != null &&
            Vector3.Distance(transform.position, dayWorkStation.position) <= Mathf.Max(1.5f, arriveDistance * 1.5f);
        public bool IsMoving => agent != null && agent.isOnNavMesh && agent.hasPath && !agent.isStopped && agent.remainingDistance > arriveDistance;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (agent == null)
            {
                agent = gameObject.AddComponent<NavMeshAgent>();
            }

            agent.speed = moveSpeed;
            agent.acceleration = 10f;
            agent.angularSpeed = 220f;
            agent.stoppingDistance = arriveDistance;
            agent.radius = 0.4f;
            agent.height = 1.8f;
            agent.autoBraking = true;

            WarpToNavMesh();
        }

        private void Start()
        {
            ResolveStations();
            ApplyShiftDestination();
        }

        private void OnEnable()
        {
            GameEvents.OnDayPhaseChanged += HandleDayPhaseChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnDayPhaseChanged -= HandleDayPhaseChanged;
            if (climbRoutine != null)
            {
                StopCoroutine(climbRoutine);
                climbRoutine = null;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (currentShift == Shift.Resting)
            {
                // Regain energy
                energy = Mathf.Min(100f, energy + 10.0f * dt);
                if (energy >= 95f)
                {
                    SetShift(Shift.DayShift);
                }
            }
            else
            {
                // Deplete energy on duty
                energy = Mathf.Max(0f, energy - 1.5f * dt);
                if (energy <= 15f)
                {
                    // Exhaustion: go rest
                    Debug.Log($"[SurvivorNPC] {npcName} is exhausted, heading to shelter to rest.");
                    SetShift(Shift.Resting);
                }
            }
        }

        private void HandleDayPhaseChanged(DayPhase phase)
        {
            if (phase == DayPhase.NIGHT && currentShift == Shift.DayShift)
            {
                SetShift(Shift.Resting);
            }
            else if (phase == DayPhase.DAWN && (currentShift == Shift.Resting || currentShift == Shift.NightShift))
            {
                SetShift(Shift.DayShift);
            }
        }

        public void SetShift(Shift shift)
        {
            if (currentShift == shift) return;

            currentShift = shift;
            ResolveStations();
            ApplyShiftDestination();
        }

        public string GetInteractionPrompt()
        {
            string shiftName = currentShift == Shift.DayShift ? "Дневная смена (Лесоруб)" :
                               currentShift == Shift.NightShift ? "Ночная смена (Дозор)" : "Отдых в бараке";
            return $"[E] {npcName}: {shiftName} (Энергия: {Mathf.RoundToInt(energy)}%) — Сменить смену";
        }

        public bool CanInteract(GameObject player) => true;

        public void Interact(GameObject player)
        {
            // Cycle shift
            if (currentShift == Shift.DayShift)
            {
                SetShift(Shift.NightShift);
            }
            else if (currentShift == Shift.NightShift)
            {
                SetShift(Shift.Resting);
            }
            else
            {
                SetShift(Shift.DayShift);
            }

            Debug.Log($"[SurvivorNPC] Switched {npcName}'s shift to: {currentShift}");

            Interacted?.Invoke();
            GameSignals.Emit("npc.talked");
            GameSignals.Emit(GameSignals.NpcTalked(npcName));
        }

        #region Station movement

        private void ResolveStations()
        {
            if (restStation == null)
            {
                GameObject bed = GameObject.Find("WardenBed");
                if (bed != null) restStation = bed.transform;
            }

            if (dayWorkStation == null)
            {
                GameObject workPoint = GameObject.Find("NPC_WorkPoint");
                if (workPoint != null) dayWorkStation = workPoint.transform;
            }

            if (nightPostStation == null)
            {
                GameObject guardPoint = GameObject.Find("NPC_GuardPoint");
                if (guardPoint != null) nightPostStation = guardPoint.transform;
            }

            // A completed watchtower is the natural night post. Climbing there
            // is handled by MoveToStation / ClimbRoutine below.
            if (useWatchtowerAtNight)
            {
                Watchtower nearestTower = FindNearestUsableTower();
                if (nearestTower != null)
                {
                    nightPostStation = nearestTower.SentryPostTransform;
                }
            }
        }

        private Watchtower FindNearestUsableTower()
        {
            Watchtower best = null;
            float bestDistance = float.MaxValue;

            foreach (Watchtower tower in FindObjectsByType<Watchtower>(FindObjectsSortMode.None))
            {
                if (tower == null || !tower.IsCompleted || tower.Ladder == null) continue;

                float distance = Vector3.Distance(transform.position, tower.transform.position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = tower;
                }
            }

            return best;
        }

        private Watchtower FindTowerForStation(Transform station)
        {
            if (station == null) return null;

            Watchtower tower = station.GetComponentInParent<Watchtower>();
            if (tower != null) return tower;

            foreach (Watchtower candidate in FindObjectsByType<Watchtower>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.SentryPostTransform == station) return candidate;
            }

            return null;
        }

        private void ApplyShiftDestination()
        {
            switch (currentShift)
            {
                case Shift.DayShift:
                    currentStation = dayWorkStation;
                    break;
                case Shift.NightShift:
                    currentStation = nightPostStation;
                    break;
                case Shift.Resting:
                    currentStation = restStation;
                    break;
            }

            MoveToStation(currentStation);
        }

        private void MoveToStation(Transform station)
        {
            if (agent == null) return;

            if (station == null)
            {
                if (agent.isOnNavMesh) agent.isStopped = true;
                return;
            }

            // A watchtower post can only be reached by the ladder.
            Watchtower tower = FindTowerForStation(station);
            if (tower != null && tower.Ladder != null)
            {
                if (isOnTower && stationedTower == tower)
                {
                    if (agent != null) agent.enabled = false;
                    transform.position = station.position;
                    return;
                }

                StartClimbTo(tower, station);
                return;
            }

            // If we are currently on a tower deck, climb down first.
            if (isOnTower && stationedTower != null && stationedTower.Ladder != null)
            {
                StartDescend(station);
                return;
            }

            if (isClimbing)
            {
                // Let the current climb finish, then re-route to the new post.
                pendingStation = station;
                return;
            }

            WarpToNavMesh();
            if (!agent.isOnNavMesh) return;

            agent.isStopped = false;
            agent.SetDestination(station.position);
        }

        #region Ladder usage

        /// <summary>Used by Watchtower.StationSentry to send an NPC up the ladder.</summary>
        public void ClimbTo(ClimbableLadder ladder, Transform station)
        {
            Watchtower tower = ladder != null ? ladder.GetComponentInParent<Watchtower>() : null;
            if (tower == null) return;
            StartClimbTo(tower, station);
        }

        private void StartClimbTo(Watchtower tower, Transform station)
        {
            if (tower == null || tower.Ladder == null) return;
            if (isClimbing && stationedTower == tower) return;
            if (climbRoutine != null) StopCoroutine(climbRoutine);
            climbRoutine = StartCoroutine(ClimbRoutine(tower, station));
        }

        private System.Collections.IEnumerator ClimbRoutine(Watchtower tower, Transform station)
        {
            isClimbing = true;
            stationedTower = tower;
            ClimbableLadder ladder = tower.Ladder;

            // Walk to the ladder base using the NavMesh, then take over.
            if (agent != null && agent.enabled)
            {
                if (agent.isOnNavMesh)
                {
                    agent.isStopped = false;
                    agent.SetDestination(ladder.BottomPoint);
                }

                float timeout = Time.time + 10f;
                while (agent.isOnNavMesh &&
                       Vector3.Distance(transform.position, ladder.BottomPoint) > ladderApproachDistance &&
                       Time.time < timeout)
                {
                    yield return null;
                }

                if (agent.isOnNavMesh) agent.isStopped = true;
                agent.enabled = false;
            }

            // Small step from the approach point onto the ladder line.
            Vector3 start = transform.position;
            Vector3 bottom = ladder.BottomPoint;
            float stepTime = 0f;
            while (stepTime < 0.45f)
            {
                stepTime += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, stepTime / 0.45f);
                transform.position = Vector3.Lerp(start, bottom, k);
                transform.rotation = Quaternion.Slerp(transform.rotation, ladder.FacingRotation, Time.deltaTime * 8f);
                yield return null;
            }

            // Climb the ladder line.
            float t = 0f;
            float rate = climbSpeed / Mathf.Max(0.1f, ladder.Height);
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + rate * Time.deltaTime);
                transform.position = ladder.GetPoint(t);
                transform.rotation = Quaternion.Slerp(transform.rotation, ladder.FacingRotation, Time.deltaTime * 8f);
                yield return null;
            }

            // Final position on the deck/sentry post.
            if (station != null) transform.position = station.position;

            isOnTower = true;
            isClimbing = false;
            climbRoutine = null;
            ResolvePendingStation();
        }

        private void StartDescend(Transform destination)
        {
            if (stationedTower == null || stationedTower.Ladder == null) return;
            if (climbRoutine != null) StopCoroutine(climbRoutine);
            climbRoutine = StartCoroutine(DescendRoutine(stationedTower, destination));
        }

        private System.Collections.IEnumerator DescendRoutine(Watchtower tower, Transform destination)
        {
            isClimbing = true;
            ClimbableLadder ladder = tower.Ladder;

            if (agent != null) agent.enabled = false;

            float t = 1f;
            float rate = climbSpeed / Mathf.Max(0.1f, ladder.Height);
            while (t > 0f)
            {
                t = Mathf.Max(0f, t - rate * Time.deltaTime);
                transform.position = ladder.GetPoint(t);
                transform.rotation = Quaternion.Slerp(transform.rotation, ladder.FacingRotation, Time.deltaTime * 8f);
                yield return null;
            }

            // Step away from the ladder so the agent can be re-enabled safely.
            Vector3 away = ladder.BottomPoint - ladder.TopPoint;
            away.y = 0f;
            if (away.sqrMagnitude > 0.001f) away.Normalize();
            transform.position = ladder.BottomPoint + away * 0.45f;

            isOnTower = false;
            stationedTower = null;
            isClimbing = false;
            climbRoutine = null;

            if (agent != null)
            {
                agent.enabled = true;
                WarpToNavMesh();
                if (agent.isOnNavMesh && destination != null)
                {
                    agent.isStopped = false;
                    agent.SetDestination(destination.position);
                }
            }

            ResolvePendingStation();
        }

        private void ResolvePendingStation()
        {
            if (pendingStation == null) return;
            Transform next = pendingStation;
            pendingStation = null;
            MoveToStation(next);
        }

        #endregion

        private void WarpToNavMesh()
        {
            if (agent == null || agent.isOnNavMesh) return;

            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
            }
        }

        #endregion
    }
}
