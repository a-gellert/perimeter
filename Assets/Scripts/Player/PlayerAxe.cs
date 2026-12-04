using System.Collections;
using UnityEngine;
using Perimeter.Core;
using Perimeter.Environment;
using Perimeter.Hunting;

namespace Perimeter.Player
{
    /// <summary>
    /// Player axe. A heavy two-handed overhead chop is used against trees
    /// (with wood chips and falling needles), while normal melee uses a fast
    /// diagonal slash. Damage and feedback land on the strike frame.
    /// </summary>
    public class PlayerAxe : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private float attackRange = 2.9f;
        [SerializeField] private float damage = 25.0f;
        [SerializeField] private float attackCooldown = 0.62f;
        [SerializeField] private float noiseRadius = 22.0f;

        [Header("Animation Transform")]
        [SerializeField] private Transform weaponModel;
        private Vector3 initialLocalPos;
        private Quaternion initialLocalRot;

        private bool isSwinging = false;
        private float lastAttackTime = -10f;

        public bool CanSwing => Time.time >= lastAttackTime + attackCooldown && !isSwinging;

        private void Start()
        {
            if (weaponModel == null) weaponModel = transform;
            initialLocalPos = weaponModel.localPosition;
            initialLocalRot = weaponModel.localRotation;
        }

        /// <summary>Restores the resting pose for editor previews.</summary>
        public void ApplyEditorRestPose()
        {
            if (weaponModel == null) weaponModel = transform;
            weaponModel.localPosition = initialLocalPos;
            weaponModel.localRotation = initialLocalRot;
        }

        public void SwingAxe()
        {
            if (!CanSwing) return;

            lastAttackTime = Time.time;

            Camera cam = Camera.main;
            RaycastHit hit = default;
            bool hasHit = false;

            if (cam != null)
            {
                Ray ray = new Ray(cam.transform.position, cam.transform.forward);
                int mask = ~((1 << 2) | (1 << 7));
                hasHit = Physics.Raycast(ray, out hit, attackRange, mask, QueryTriggerInteraction.Ignore);

                // Animal bodies are triggers; check them separately and keep
                // whichever target is closer to the camera.
                WildlifeAnimal animal = WildlifeHitUtility.SphereCastAnimal(
                    cam.transform.position, 0.35f, cam.transform.forward, attackRange, out RaycastHit animalHit);
                if (animal != null && (!hasHit || animalHit.distance <= hit.distance))
                {
                    hit = animalHit;
                    hasHit = true;
                }
            }

            // One swing animation for both chopping and combat. Feedback
            // (wood chips, leaves, damage) still depends on what was hit.
            AudioManager.Instance?.PlaySFX3D("swing", transform.position, 0.4f, 16f);
            StartCoroutine(PerformSlashAnimation(hit, hasHit));
        }

        private IEnumerator PerformSlashAnimation(RaycastHit hit, bool hasHit)
        {
            isSwinging = true;
            GameEvents.TriggerWeaponAction(WeaponAction.AxeWindup, hasHit ? 1f : 0.85f);

            // 1. Anticipation windup: raise high-right and pull elbow back
            Vector3 windupPos = initialLocalPos + new Vector3(0.22f, 0.14f, -0.15f);
            Quaternion windupRot = initialLocalRot * Quaternion.Euler(-24f, -48f, -34f);

            // 2. Strike apex: heavy diagonal chop across the center view
            Vector3 strikePos = initialLocalPos + new Vector3(-0.24f, -0.16f, 0.25f);
            Quaternion strikeRot = initialLocalRot * Quaternion.Euler(46f, 52f, 28f);

            // 3. Follow-through drop before settling back to guard
            Vector3 followPos = initialLocalPos + new Vector3(-0.18f, -0.22f, 0.14f);
            Quaternion followRot = initialLocalRot * Quaternion.Euler(52f, 44f, 22f);

            Vector3 settlePos = initialLocalPos + new Vector3(0.025f, 0.01f, -0.02f);
            Quaternion settleRot = initialLocalRot * Quaternion.Euler(-2f, -6f, -4f);

            float t = 0f;
            const float windupDur = 0.13f;
            while (t < windupDur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / windupDur);
                // Ease-out anticipation
                float k = 1f - (1f - u) * (1f - u);
                weaponModel.localPosition = Vector3.Lerp(initialLocalPos, windupPos, k);
                weaponModel.localRotation = Quaternion.Slerp(initialLocalRot, windupRot, k);
                yield return null;
            }

            t = 0f;
            const float strikeDur = 0.12f;
            bool impactDone = false;
            while (t < strikeDur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / strikeDur);
                // Accelerating power stroke (cubic ease-in)
                float k = u * u * (2.2f - 1.2f * u);
                weaponModel.localPosition = Vector3.Lerp(windupPos, strikePos, k);
                weaponModel.localRotation = Quaternion.Slerp(windupRot, strikeRot, k);

                if (!impactDone && t >= 0.065f)
                {
                    impactDone = true;
                    GameEvents.TriggerWeaponAction(WeaponAction.AxeStrike, hasHit ? 1.2f : 0.9f);
                    ApplyHit(hit, hasHit, false);
                    if (hasHit)
                    {
                        // Brief tactile hit-stop on wood/flesh impact
                        yield return new WaitForSeconds(0.032f);
                    }
                }
                yield return null;
            }

            if (!impactDone)
            {
                GameEvents.TriggerWeaponAction(WeaponAction.AxeStrike, hasHit ? 1.2f : 0.9f);
                ApplyHit(hit, hasHit, false);
            }

            t = 0f;
            const float followDur = 0.08f;
            while (t < followDur)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / followDur);
                weaponModel.localPosition = Vector3.Lerp(strikePos, followPos, k);
                weaponModel.localRotation = Quaternion.Slerp(strikeRot, followRot, k);
                yield return null;
            }

            t = 0f;
            const float returnDur = 0.22f;
            while (t < returnDur)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / returnDur);
                weaponModel.localPosition = Vector3.Lerp(followPos, settlePos, k);
                weaponModel.localRotation = Quaternion.Slerp(followRot, settleRot, k);
                yield return null;
            }

            t = 0f;
            while (t < 0.09f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 0.09f);
                weaponModel.localPosition = Vector3.Lerp(settlePos, initialLocalPos, k);
                weaponModel.localRotation = Quaternion.Slerp(settleRot, initialLocalRot, k);
                yield return null;
            }

            weaponModel.localPosition = initialLocalPos;
            weaponModel.localRotation = initialLocalRot;
            isSwinging = false;
        }

        private void ApplyHit(RaycastHit hit, bool hasHit, bool chopping)
        {
            if (!hasHit) return;

            Vector3 point = hit.point;
            Vector3 normal = hit.normal.sqrMagnitude > 0.01f ? hit.normal : Vector3.up;

            ChoppableTree tree = hit.collider.GetComponentInParent<ChoppableTree>();
            MultiMeshTreeTarget mmTarget = hit.collider.GetComponentInParent<MultiMeshTreeTarget>();

            if (tree != null)
            {
                tree.HitByAxe(damage, point);
                PlayWoodHit(point, normal);
                return;
            }

            if (mmTarget != null)
            {
                mmTarget.HitByAxe(damage, point);
                PlayWoodHit(point, normal);
                RuntimeFX.SpawnLeafBurst(point, new Color(0.22f, 0.38f, 0.16f), 8);
                return;
            }

            AI.MutantBase mutant = hit.collider.GetComponentInParent<AI.MutantBase>();
            if (mutant != null)
            {
                mutant.TakeDamage(damage, point);
                GameEvents.TriggerHitConfirmed(!mutant.IsAlive);
                AudioManager.Instance?.PlaySFX3D("chop", point, 0.85f);
                GameEvents.TriggerNoiseEmitted(transform.position, noiseRadius);
                return;
            }

            WildlifeAnimal wildlife = hit.collider.GetComponentInParent<WildlifeAnimal>();
            if (wildlife != null)
            {
                wildlife.TakeDamage(damage, point);
                GameEvents.TriggerHitConfirmed(wildlife.IsDead);
                AudioManager.Instance?.PlaySFX3D("chop", point, 0.65f);
                GameEvents.TriggerNoiseEmitted(transform.position, noiseRadius);
                return;
            }

            if (chopping)
            {
                PlayWoodHit(point, normal);
            }
            else
            {
                AudioManager.Instance?.PlaySFX3D("chop", point, 0.55f);
            }
        }

        private void PlayWoodHit(Vector3 point, Vector3 normal)
        {
            RuntimeFX.SpawnWoodChips(point, normal, 12, 1.0f);
            AudioManager.Instance?.PlaySFX3D("chop", point, 1.0f);
            GameEvents.TriggerNoiseEmitted(transform.position, noiseRadius);
        }
    }
}
