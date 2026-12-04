using UnityEngine;
using UnityEngine.AI;
using Perimeter.Core;

namespace Perimeter.AI
{
    /// <summary>
    /// Lightweight Animator bridge for the survivor NPC. It uses a single
    /// Speed blend (Idle/Walk/Run), a sitting state while resting, and short
    /// one-shot work/wave clips when the player talks to the survivor.
    /// </summary>
    [RequireComponent(typeof(SurvivorNPC))]
    public class SurvivorAnimationDriver : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Animator animator;
        [SerializeField] private NavMeshAgent agent;

        [Header("Parameters")]
        [SerializeField] private string speedParameter = "Speed";
        [SerializeField] private string sittingParameter = "Sitting";
        [SerializeField] private string workTrigger = "Work";
        [SerializeField] private string waveTrigger = "Wave";
        [SerializeField] private float speedDamping = 0.12f;

        [Header("Work Idle")]
        [SerializeField] private float minWorkInterval = 3.5f;
        [SerializeField] private float maxWorkInterval = 6.5f;

        private SurvivorNPC npc;
        private int speedHash;
        private int sittingHash;
        private int workHash;
        private int waveHash;
        private float nextWorkTime;

        public Animator Animator => animator;

        private void Awake()
        {
            npc = GetComponent<SurvivorNPC>();
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (agent == null) agent = GetComponent<NavMeshAgent>();

            speedHash = Animator.StringToHash(speedParameter);
            sittingHash = Animator.StringToHash(sittingParameter);
            workHash = Animator.StringToHash(workTrigger);
            waveHash = Animator.StringToHash(waveTrigger);

            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }

            nextWorkTime = Time.time + Random.Range(minWorkInterval, maxWorkInterval);
        }

        private void OnEnable()
        {
            if (npc == null) npc = GetComponent<SurvivorNPC>();
            if (npc != null) npc.Interacted += HandleInteracted;
        }

        private void OnDisable()
        {
            if (npc != null) npc.Interacted -= HandleInteracted;
        }

        private void Update()
        {
            if (animator == null || npc == null) return;

            bool resting = npc.CurrentShift == Shift.Resting;
            float baseSpeed = npc != null ? Mathf.Max(0.1f, npc.MoveSpeed) : 2.2f;
            float normalizedSpeed = 0f;
            if (npc.IsClimbing)
            {
                normalizedSpeed = 0.6f;
            }
            else if (!resting && agent != null && agent.isOnNavMesh)
            {
                normalizedSpeed = Mathf.Clamp01(agent.velocity.magnitude / baseSpeed);
            }

            animator.SetFloat(speedHash, normalizedSpeed, speedDamping, Time.deltaTime);
            animator.SetBool(sittingHash, resting);

            if (!resting &&
                npc.CurrentShift == Shift.DayShift &&
                npc.IsAtWorkStation &&
                agent != null && agent.velocity.sqrMagnitude < 0.04f &&
                Time.time >= nextWorkTime)
            {
                animator.SetTrigger(workHash);
                nextWorkTime = Time.time + Random.Range(minWorkInterval, maxWorkInterval);
            }
        }

        private void HandleInteracted()
        {
            if (animator == null) return;
            animator.SetTrigger(waveHash);
        }
    }
}
