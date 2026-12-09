using System.Collections;
using UnityEngine;
using Perimeter.Core;
using Perimeter.Combat;

namespace Perimeter.Player
{
    /// <summary>
    /// Crossbow with a Mount &amp; Blade style reload: after every shot the
    /// weapon drops out of the aim line, the string is hauled back in stages,
    /// a new bolt is seated, and the crossbow comes back up ready to fire.
    /// </summary>
    public class PlayerCrossbow : MonoBehaviour
    {
        [Header("Weapon Model")]
        [SerializeField] private Transform weaponModel;
        [SerializeField] private GameObject boltPrefab;
        [SerializeField] private Transform boltVisual;
        [SerializeField] private LineRenderer bowString;

        [Header("Pose")]
        [SerializeField] private Vector3 restLocalPosition = new Vector3(0.10f, -0.05f, 0.22f);
        [SerializeField] private Vector3 restLocalEuler = new Vector3(-4f, 0f, 0f);
        [SerializeField] private Vector3 reloadLocalPosition = new Vector3(0.12f, -0.18f, 0.12f);
        [SerializeField] private Vector3 reloadLocalEuler = new Vector3(-35f, -15f, 12f);

        [Header("Ballistics")]
        [SerializeField] private float damage = 135.0f;
        [SerializeField] private float boltSpeed = 86.0f;
        [SerializeField] private float reloadDuration = 2.35f;
        [SerializeField] private float fireCooldown = 0.55f;
        [SerializeField] private float noiseRadius = 28.0f;

        [Header("String")]
        [SerializeField] private float limbHalfSpan = 0.485f;
        [SerializeField] private float stringFrontZ = 0.48f;
        [SerializeField] private float stringLoadedZ = 0.01f;
        [SerializeField] private float stringHeight = 0.02f;
        [SerializeField] private Vector3 boltLocalPosition = new Vector3(0f, 0.10f, 0.02f);
        [SerializeField] private Vector3 boltLocalEuler = new Vector3(90f, 0f, 0f);

        [Header("Ammo")]
        [SerializeField] private bool startLoaded = true;

        private Camera playerCamera;
        private bool isLoaded;
        private bool isReloading;
        private float reloadTimer;
        private float reloadNock;
        private float lastFireTime = -10f;
        private Vector3 recoilOffset;
        private Quaternion recoilRotation = Quaternion.identity;
        private float recoilKick;

        public bool IsLoaded => isLoaded;
        public bool IsReloading => isReloading;
        public float ReloadProgress => isReloading ? Mathf.Clamp01(reloadTimer / Mathf.Max(0.01f, reloadDuration)) : (isLoaded ? 1f : 0f);

        private void Awake()
        {
            if (weaponModel == null) weaponModel = transform;
            transform.localPosition = restLocalPosition;
            transform.localRotation = Quaternion.Euler(restLocalEuler);

            if (bowString == null) bowString = GetComponentInChildren<LineRenderer>(true);
            if (boltVisual == null)
            {
                Transform found = transform.Find("NockedBolt");
                if (found != null) boltVisual = found;
            }

            if (bowString != null)
            {
                bowString.useWorldSpace = false;
                bowString.positionCount = 3;
                bowString.startWidth = 0.009f;
                bowString.endWidth = 0.009f;
            }

            isLoaded = startLoaded;
            reloadNock = isLoaded ? stringLoadedZ : stringFrontZ;
            UpdateBoltVisual();
        }

        private void OnEnable()
        {
            reloadTimer = 0f;
            reloadNock = isLoaded ? stringLoadedZ : stringFrontZ;
            UpdateBoltVisual();
            if (!isLoaded && !isReloading) StartCoroutine(ReloadRoutine(true));
        }

        /// <summary>Applies the runtime rest pose in the editor preview.</summary>
        public void ApplyEditorRestPose()
        {
            transform.localPosition = restLocalPosition;
            transform.localRotation = Quaternion.Euler(restLocalEuler);
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            isReloading = false;
            if (boltVisual != null) boltVisual.gameObject.SetActive(false);
            if (bowString != null) bowString.enabled = false;
        }

        private void Update()
        {
            if (playerCamera == null) playerCamera = Camera.main;

            if (isReloading)
            {
                reloadTimer += Time.deltaTime;
                float progress = Mathf.Clamp01(reloadTimer / Mathf.Max(0.01f, reloadDuration));
                float poke = Mathf.Sin(Time.time * 24f) * 0.004f * (1f - Mathf.Abs(progress * 2f - 1f));

                Vector3 pos = Vector3.Lerp(reloadLocalPosition, restLocalPosition, Mathf.SmoothStep(0f, 1f, progress));
                Quaternion rot = Quaternion.Slerp(Quaternion.Euler(reloadLocalEuler), Quaternion.Euler(restLocalEuler), Mathf.SmoothStep(0f, 1f, progress));

                weaponModel.localPosition = pos + new Vector3(poke, 0f, 0f);
                weaponModel.localRotation = rot;
            }
            else
            {
                recoilKick = Mathf.MoveTowards(recoilKick, 0f, Time.deltaTime * 7f);
                recoilOffset = Vector3.Lerp(recoilOffset, Vector3.zero, Time.deltaTime * 14f);
                recoilRotation = Quaternion.Slerp(recoilRotation, Quaternion.identity, Time.deltaTime * 14f);

                weaponModel.localPosition = restLocalPosition + recoilOffset;
                weaponModel.localRotation = Quaternion.Euler(restLocalEuler) * recoilRotation;
            }

            UpdateString();
        }

        public bool Fire()
        {
            if (isReloading || !isLoaded || Time.time < lastFireTime + fireCooldown) return false;

            if (EconomyManager.Instance != null && !EconomyManager.Instance.ConsumeResource(ResourceType.Bolt, 1))
            {
                AudioManager.Instance?.PlaySFX2D("crossbow_empty", 0.55f);
                StartCoroutine(ReloadRoutine(true));
                return false;
            }

            lastFireTime = Time.time;
            isLoaded = false;
            reloadNock = stringFrontZ;
            UpdateBoltVisual();

            if (playerCamera == null) playerCamera = Camera.main;
            if (playerCamera != null && boltPrefab != null)
            {
                Vector3 origin = playerCamera.transform.position
                                 + playerCamera.transform.forward * 0.75f
                                 + playerCamera.transform.right * 0.06f
                                 - playerCamera.transform.up * 0.08f;
                origin = StickProjectile.UnobstructedOrigin(playerCamera.transform.position, origin);
                Vector3 direction = playerCamera.transform.forward;
                direction += playerCamera.transform.right * Random.Range(-0.0025f, 0.0025f);
                direction += playerCamera.transform.up * Random.Range(-0.0025f, 0.0025f);
                direction.Normalize();

                GameObject go = Instantiate(boltPrefab, origin, Quaternion.LookRotation(direction));
                StickProjectile projectile = go.GetComponent<StickProjectile>();
                if (projectile != null)
                {
                    projectile.Launch(origin, direction, boltSpeed, damage, 0.22f, gameObject);
                }
            }

            recoilOffset = new Vector3(0f, 0.035f, -0.11f);
            recoilRotation = Quaternion.Euler(-14f, 2f, 0f);
            recoilKick = 1f;
            GameEvents.TriggerWeaponAction(WeaponAction.CrossbowFire, 1f);

            AudioManager.Instance?.PlaySFX3D("crossbow_fire", transform.position, 1.0f, 45.0f);
            GameEvents.TriggerNoiseEmitted(transform.position, noiseRadius);

            StartCoroutine(ReloadAfterShot());
            return true;
        }

        private IEnumerator ReloadAfterShot()
        {
            yield return new WaitForSeconds(0.28f);
            if (isActiveAndEnabled && !isLoaded && !isReloading)
            {
                StartCoroutine(ReloadRoutine(false));
            }
        }

        public void StartReload()
        {
            if (!isReloading && !isLoaded) StartCoroutine(ReloadRoutine(false));
        }

        private IEnumerator ReloadRoutine(bool immediate)
        {
            if (isReloading) yield break;
            isReloading = true;
            reloadTimer = 0f;
            isLoaded = false;
            reloadNock = stringFrontZ;
            UpdateBoltVisual();
            GameEvents.TriggerWeaponAction(WeaponAction.CrossbowReload, 0.75f);

            if (!immediate)
            {
                yield return new WaitForSeconds(0.06f);
            }
            else
            {
                yield return new WaitForSeconds(0.35f);
            }

            AudioManager.Instance?.PlaySFX2D("crossbow_crank", 0.6f);

            float workTime = Mathf.Max(0.4f, reloadDuration - 0.35f);
            float elapsed = 0f;
            float lastStage = -1f;
            while (elapsed < workTime)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / workTime);

                // Three distinct heaves on the string, like a windlass ratchet.
                float stepped = progress < 0.33f ? Mathf.SmoothStep(0f, 0.38f, progress / 0.33f)
                              : progress < 0.66f ? Mathf.SmoothStep(0.38f, 0.72f, (progress - 0.33f) / 0.33f)
                              : Mathf.SmoothStep(0.72f, 1f, (progress - 0.66f) / 0.34f);

                reloadNock = Mathf.Lerp(stringFrontZ, stringLoadedZ, stepped);

                float stage = Mathf.Floor(progress * 3f);
                if (stage != lastStage && stage > 0f)
                {
                    lastStage = stage;
                    AudioManager.Instance?.PlaySFX2D("crossbow_load", 0.45f);
                }

                yield return null;
            }

            reloadNock = stringLoadedZ;
            isLoaded = true;
            isReloading = false;
            reloadTimer = reloadDuration;
            UpdateBoltVisual();
            AudioManager.Instance?.PlaySFX2D("crossbow_ready", 0.55f);
        }

        private void UpdateString()
        {
            if (bowString == null) return;

            bowString.enabled = true;
            Matrix4x4 modelToLine = bowString.transform.worldToLocalMatrix * transform.localToWorldMatrix;
            Vector3 left = modelToLine.MultiplyPoint3x4(new Vector3(-limbHalfSpan, stringHeight, stringFrontZ));
            Vector3 right = modelToLine.MultiplyPoint3x4(new Vector3(limbHalfSpan, stringHeight, stringFrontZ));
            Vector3 nock = modelToLine.MultiplyPoint3x4(new Vector3(0f, stringHeight, reloadNock));

            bowString.SetPosition(0, left);
            bowString.SetPosition(1, nock);
            bowString.SetPosition(2, right);
        }

        private void UpdateBoltVisual()
        {
            if (boltVisual == null) return;
            boltVisual.gameObject.SetActive(isLoaded);
            boltVisual.localPosition = boltLocalPosition;
            boltVisual.localRotation = Quaternion.Euler(boltLocalEuler);
        }
    }
}
