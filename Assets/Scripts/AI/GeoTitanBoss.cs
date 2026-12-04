using UnityEngine;
using Perimeter.Core;

namespace Perimeter.AI
{
    /// <summary>
    /// Geo-Titan Boss (colossal biomechanical mutant appearing on Night 5).
    /// Rams gates and palisades, enters rage phase, stuns on impact with solid defenses.
    /// Ported directly from Godot's GeoTitanBoss.
    /// </summary>
    public class GeoTitanBoss : MutantBase
    {
        [Header("Boss Mechanics")]
        [SerializeField] private float ramDamage = 95.0f;
        [SerializeField] private float chargeSpeed = 8.5f;
        [SerializeField] private bool isCharging = false;
        [SerializeField] private bool isStunned = false;

        protected override void Awake()
        {
            maxHealth = 500.0f;
            baseSpeed = 2.8f;
            attackDamage = 45.0f;
            attackRate = 2.0f;
            attackRange = 3.5f;
            base.Awake();
        }

        protected override void FindBestTarget()
        {
            // Geo-Titan prioritizes the Fortified Gate first!
            Building.FortifiedGate gate = FindFirstObjectByType<Building.FortifiedGate>();
            if (gate != null && gate.IsCompleted)
            {
                targetTransform = gate.transform;
                return;
            }

            base.FindBestTarget();
        }

        protected override void UpdateChasing()
        {
            if (isStunned) return;

            base.UpdateChasing();

            // Charge if within 15 meters of gate or wall
            if (targetTransform != null && !isCharging)
            {
                float dist = Vector3.Distance(transform.position, targetTransform.position);
                if (dist <= 15.0f && dist > attackRange)
                {
                    StartCharge();
                }
            }
        }

        private void StartCharge()
        {
            isCharging = true;
            if (agent != null && agent.isOnNavMesh)
            {
                agent.speed = chargeSpeed;
            }
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX3D("mutant_growl", transform.position, 1.8f);
            }
        }

        protected override void PerformAttack()
        {
            if (isStunned) return;

            float dealtDamage = isCharging ? ramDamage : attackDamage;

            base.PerformAttack();

            if (isCharging)
            {
                isCharging = false;
                if (agent != null && agent.isOnNavMesh) agent.speed = baseSpeed;
                // Self-stun after massive ram
                ApplyStun(3.0f);
            }
        }

        public void ApplyStun(float duration)
        {
            isStunned = true;
            if (agent != null && agent.isOnNavMesh) agent.isStopped = true;
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX3D("chop", transform.position, 1.5f);
            }
            Invoke(nameof(EndStun), duration);
        }

        private void EndStun()
        {
            isStunned = false;
            if (agent != null && agent.isOnNavMesh && currentState == MutantState.Chasing)
            {
                agent.isStopped = false;
            }
        }
    }
}
