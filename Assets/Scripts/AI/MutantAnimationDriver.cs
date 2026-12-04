using UnityEngine;
using UnityEngine.AI;

namespace Perimeter.AI
{
    /// <summary>
    /// Bridges the MutantBase state machine to a lightweight Generic-rig
    /// Animator. The controller only contains Idle/Walk/Run plus attack and
    /// death, so the animation cost stays low even during large night raids.
    /// </summary>
    [RequireComponent(typeof(MutantBase))]
    public class MutantAnimationDriver : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Animator animator;
        [SerializeField] private NavMeshAgent agent;

        [Header("Parameters")]
        [SerializeField] private string speedParameter = "Speed";
        [SerializeField] private string attackTrigger = "Attack";
        [SerializeField] private string deathTrigger = "Death";
        [SerializeField] private float speedDamping = 0.12f;

        [Header("Sleeping")]
        [Tooltip("Animators play the idle clip slowly while a mutant is dormant.")]
        [SerializeField] private float sleepingAnimatorSpeed = 0.35f;

        private MutantBase mutant;
        private int speedHash;
        private int attackHash;
        private int deathHash;
        private bool isDead;

        public Animator Animator => animator;
        public bool IsDead => isDead;

        private void Awake()
        {
            mutant = GetComponent<MutantBase>();
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (agent == null) agent = GetComponent<NavMeshAgent>();

            speedHash = Animator.StringToHash(speedParameter);
            attackHash = Animator.StringToHash(attackTrigger);
            deathHash = Animator.StringToHash(deathTrigger);

            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
        }

        private void OnEnable()
        {
            if (mutant == null) mutant = GetComponent<MutantBase>();
            if (mutant == null) return;

            mutant.AttackPerformed += HandleAttackPerformed;
            mutant.Died += HandleDied;
        }

        private void OnDisable()
        {
            if (mutant == null) return;

            mutant.AttackPerformed -= HandleAttackPerformed;
            mutant.Died -= HandleDied;
        }

        private void Update()
        {
            if (animator == null || isDead) return;

            bool sleeping = mutant != null && mutant.CurrentState == MutantState.Sleeping;
            bool attacking = mutant != null && mutant.CurrentState == MutantState.Attacking;

            float normalizedSpeed = 0f;
            if (!sleeping && !attacking && agent != null && agent.isOnNavMesh)
            {
                float baseSpeed = mutant != null ? mutant.BaseSpeed : 3.5f;
                normalizedSpeed = Mathf.Clamp01(agent.velocity.magnitude / Mathf.Max(0.1f, baseSpeed));
            }

            animator.SetFloat(speedHash, normalizedSpeed, speedDamping, Time.deltaTime);
            animator.speed = sleeping ? sleepingAnimatorSpeed : 1f;
        }

        /// <summary>Attack animation for special moves (e.g. the Skinner leap).</summary>
        public void TriggerAttackAnimation()
        {
            if (animator == null || isDead) return;
            animator.SetTrigger(attackHash);
        }

        private void HandleAttackPerformed()
        {
            TriggerAttackAnimation();
        }

        private void HandleDied()
        {
            if (animator == null || isDead) return;

            isDead = true;
            animator.speed = 1f;
            animator.SetTrigger(deathHash);
        }
    }
}
