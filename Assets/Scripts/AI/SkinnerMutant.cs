using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Perimeter.Core;

namespace Perimeter.AI
{
    /// <summary>
    /// Skinner Mutant (mutated taiga predator).
    /// High speed, flanking tactics, and leap attacks.
    /// Ported directly from Godot's SkinnerMutant.
    /// </summary>
    public class SkinnerMutant : MutantBase
    {
        [Header("Leap Attack")]
        [SerializeField] private float leapCooldown = 4.0f;
        [SerializeField] private float leapDistanceMin = 4.0f;
        [SerializeField] private float leapDistanceMax = 10.0f;
        [SerializeField] private float leapDuration = 0.55f;
        [SerializeField] private float leapArcHeight = 2.2f;

        private float lastLeapTime = -10f;
        private bool isLeaping = false;

        protected override void Awake()
        {
            maxHealth = 85.0f;
            baseSpeed = 6.0f;
            attackDamage = 22.0f;
            attackRate = 0.9f;
            base.Awake();
        }

        protected override void UpdateChasing()
        {
            if (isLeaping) return;

            base.UpdateChasing();

            if (targetTransform != null && Time.time >= lastLeapTime + leapCooldown && !isLeaping)
            {
                float dist = Vector3.Distance(transform.position, targetTransform.position);
                if (dist >= leapDistanceMin && dist <= leapDistanceMax)
                {
                    PerformLeap();
                }
            }
        }

        private void PerformLeap()
        {
            lastLeapTime = Time.time;
            isLeaping = true;

            Vector3 start = transform.position;
            Vector3 toTarget = targetTransform.position - start;
            toTarget.y = 0f;

            float distance = Mathf.Min(toTarget.magnitude, leapDistanceMax);
            Vector3 landing = start + toTarget.normalized * distance;

            NavMeshHit hit;
            if (NavMesh.SamplePosition(landing, out hit, 4f, NavMesh.AllAreas))
            {
                landing = hit.position;
            }

            if (agent != null && agent.isOnNavMesh)
            {
                agent.isStopped = true;
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX3D("mutant_growl", transform.position, 1.3f);
            }

            MutantAnimationDriver animationDriver = GetComponent<MutantAnimationDriver>();
            if (animationDriver != null)
            {
                animationDriver.TriggerAttackAnimation();
            }

            StartCoroutine(LeapRoutine(start, landing));
        }

        private IEnumerator LeapRoutine(Vector3 start, Vector3 landing)
        {
            if (agent != null)
            {
                agent.ResetPath();
                agent.updatePosition = false;
                agent.updateRotation = false;
            }

            Vector3 flatDir = landing - start;
            flatDir.y = 0f;
            Quaternion lookRotation = flatDir.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(flatDir)
                : transform.rotation;

            float elapsed = 0f;
            while (elapsed < leapDuration)
            {
                if (!IsAlive)
                {
                    RestoreAgentAfterLeap();
                    yield break;
                }

                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / leapDuration);

                Vector3 position = Vector3.Lerp(start, landing, t);
                position.y += Mathf.Sin(t * Mathf.PI) * leapArcHeight;
                transform.position = position;
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, Time.deltaTime * 12f);

                yield return null;
            }

            RestoreAgentAfterLeap();
        }

        private void RestoreAgentAfterLeap()
        {
            if (agent != null)
            {
                agent.Warp(transform.position);
                agent.updatePosition = true;
                agent.updateRotation = true;
            }

            isLeaping = false;

            if (currentState == MutantState.Chasing && agent != null && agent.isOnNavMesh)
            {
                agent.isStopped = false;
            }
        }
    }
}
