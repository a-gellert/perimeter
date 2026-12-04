using System.Collections;
using UnityEngine;
using Perimeter.Core;
using Perimeter.Environment;
using Perimeter.Hunting;

namespace Perimeter.Player
{
    /// <summary>
    /// Warden's hunting carbine ТОЗ-16.
    /// Handles ADS aiming zoom, procedural recoil, gunshot audio, and ballistics.
    /// Ported directly from Godot's PlayerRifle.
    /// </summary>
    public class PlayerRifle : MonoBehaviour
    {
        [Header("Weapon Stats")]
        [SerializeField] private float damage = 80.0f;
        [SerializeField] private float fireRate = 0.85f;
        [SerializeField] private float maxRange = 120.0f;
        [SerializeField] private float noiseRadius = 45.0f;

        [Header("Aiming (ADS)")]
        [SerializeField] private float defaultFov = 75.0f;
        [SerializeField] private float adsFov = 48.0f;
        [SerializeField] private float adsSpeed = 10.0f;
        [SerializeField] private Vector3 hipPosition = new Vector3(0.25f, -0.2f, 0.5f);
        [SerializeField] private Vector3 adsPosition = new Vector3(0.0f, -0.12f, 0.4f);

        [Header("References")]
        [SerializeField] private Transform weaponTransform;

        private Camera playerCamera;
        private bool isAiming = false;
        private float lastFireTime = -10f;
        private bool isRecoiling = false;

        public bool IsAiming => isAiming;

        private void Start()
        {
            playerCamera = Camera.main;
            if (weaponTransform == null) weaponTransform = transform;
            weaponTransform.localPosition = hipPosition;
        }

        /// <summary>Applies the runtime rest pose in the editor preview.</summary>
        public void ApplyEditorRestPose()
        {
            if (weaponTransform == null) weaponTransform = transform;
            weaponTransform.localPosition = hipPosition;
        }

        private void Update()
        {
            if (playerCamera == null) playerCamera = Camera.main;

            // Handle ADS FOV and positioning
            float targetFov = isAiming ? adsFov : defaultFov;
            Vector3 targetPos = isAiming ? adsPosition : hipPosition;

            if (playerCamera != null)
            {
                playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, Time.deltaTime * adsSpeed);
            }

            if (!isRecoiling)
            {
                weaponTransform.localPosition = Vector3.Lerp(weaponTransform.localPosition, targetPos, Time.deltaTime * adsSpeed);
            }
        }

        public void SetAiming(bool aiming)
        {
            isAiming = aiming;
        }

        public bool CanShoot => Time.time >= lastFireTime + fireRate;

        public bool Shoot()
        {
            if (!CanShoot) return false;

            // Check ammo in EconomyManager
            if (EconomyManager.Instance != null && !EconomyManager.Instance.ConsumeResource(ResourceType.RifleAmmo, 1))
            {
                Debug.Log("[PlayerRifle] Out of rifle ammo!");
                return false;
            }

            lastFireTime = Time.time;

            // Play gunshot sound
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX3D("gunshot", transform.position, 1.2f, 60.0f);
            }

            // Alert nearby sleeping mutants
            GameEvents.TriggerNoiseEmitted(transform.position, noiseRadius);

            // Recoil kickback
            GameEvents.TriggerWeaponAction(WeaponAction.RifleShot, 1f);
            StartCoroutine(PerformRecoilAnimation());

            // Raycast hit detection. Solid geometry blocks the shot; animal
            // bodies use trigger colliders, so they are checked separately.
            if (playerCamera != null)
            {
                Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

                bool hasSolidHit = Physics.Raycast(ray, out RaycastHit solidHit, maxRange, ~0,
                    QueryTriggerInteraction.Ignore);

                WildlifeAnimal animal = WildlifeHitUtility.RaycastAnimal(ray, maxRange, out RaycastHit animalHit);
                if (animal != null && (!hasSolidHit || animalHit.distance <= solidHit.distance))
                {
                    animal.TakeDamage(damage, animalHit.point);
                    GameEvents.TriggerHitConfirmed(animal.IsDead);
                }
                else if (hasSolidHit)
                {
                    AI.MutantBase mutant = solidHit.collider.GetComponentInParent<AI.MutantBase>();
                    if (mutant != null)
                    {
                        mutant.TakeDamage(damage, solidHit.point);
                        GameEvents.TriggerHitConfirmed(!mutant.IsAlive);
                    }
                }
            }

            return true;
        }

        private IEnumerator PerformRecoilAnimation()
        {
            isRecoiling = true;
            Vector3 startPos = weaponTransform.localPosition;
            Vector3 kickPos = startPos - new Vector3(0f, -0.045f, 0.105f);
            Quaternion startRot = weaponTransform.localRotation;
            Quaternion kickRot = startRot * Quaternion.Euler(-9f, 0.8f, 0f);
            Quaternion settleRot = startRot * Quaternion.Euler(1.2f, 0f, 0f);

            float kickTime = 0.055f;
            float elapsed = 0f;

            // Kick
            while (elapsed < kickTime)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / kickTime);
                float k = 1f - (1f - t) * (1f - t);
                weaponTransform.localPosition = Vector3.Lerp(startPos, kickPos, k);
                weaponTransform.localRotation = Quaternion.Slerp(startRot, kickRot, k);
                yield return null;
            }

            // Recovery with a small settle so the muzzle does not snap back.
            float recoverTime = 0.26f;
            elapsed = 0f;
            while (elapsed < recoverTime)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / recoverTime);
                float k = Mathf.SmoothStep(0f, 1f, t);
                Vector3 pos = t < 0.78f
                    ? Vector3.Lerp(kickPos, startPos, k)
                    : Vector3.Lerp(startPos, startPos + new Vector3(0f, 0.004f, -0.012f), Mathf.Sin((t - 0.78f) / 0.22f * Mathf.PI));
                weaponTransform.localPosition = pos;
                weaponTransform.localRotation = Quaternion.Slerp(kickRot, settleRot, k);
                yield return null;
            }

            weaponTransform.localPosition = startPos;
            weaponTransform.localRotation = startRot;
            isRecoiling = false;
        }
    }
}
