using System.Collections;
using UnityEngine;
using Perimeter.Core;
using Perimeter.Combat;

namespace Perimeter.Player
{
    /// <summary>
    /// Recurve hunting bow. Hold LMB to draw the string, release to loose an
    /// arrow. Arrows are physical projectiles that stick into surfaces and can
    /// be pulled back out and reused.
    /// </summary>
    public class PlayerBow : MonoBehaviour
    {
        [Header("Weapon Model")]
        [SerializeField] private Transform weaponModel;
        [SerializeField] private GameObject arrowPrefab;
        [SerializeField] private Transform arrowVisual;
        [SerializeField] private LineRenderer bowString;
        [SerializeField] private Transform nockTransform;
        [SerializeField] private SkinnedMeshRenderer limbs;
        [SerializeField] private Vector3 arrowAlignment = new Vector3(90f, 0f, 0f);

        [Header("Pose")]
        [SerializeField] private Vector3 restLocalPosition = new Vector3(0.14f, 0.22f, 0.16f);
        [SerializeField] private Vector3 restLocalEuler = new Vector3(-2f, -20f, 7f);
        [SerializeField] private Vector3 drawLocalPosition = new Vector3(0.06f, 0.24f, 0.10f);
        [SerializeField] private Vector3 drawLocalEuler = new Vector3(-1f, -8f, 3f);

        [Header("Ballistics")]
        [SerializeField] private float drawDuration = 0.85f;
        [SerializeField] private float minSpeed = 24.0f;
        [SerializeField] private float maxSpeed = 64.0f;
        [SerializeField] private float damage = 55.0f;
        [SerializeField] private float noiseRadius = 24.0f;
        [SerializeField] private float aimFov = 59.0f;
        [SerializeField] private float defaultFov = 75.0f;

        [Header("String")]
        [SerializeField] private float bowHalfHeight = 0.342f;
        [SerializeField] private float stringTipZ = -0.114f;
        [SerializeField] private float stringPull = 0.144f;
        [SerializeField] private float limbTipTravel;
        [SerializeField] private float limbHeightTravel;

        private Camera playerCamera;
        private float draw;
        private bool isDrawing;
        private float releaseTime;
        private float releasedDraw;
        private float lastShotTime = -10f;

        public bool IsDrawing => isDrawing;
        public float DrawAmount => draw;
        public bool CanDraw => !isDrawing && Time.time >= lastShotTime + 0.18f;

        private void Awake()
        {
            if (weaponModel == null) weaponModel = transform;
            transform.localPosition = restLocalPosition;
            transform.localRotation = Quaternion.Euler(restLocalEuler);

            if (bowString == null) bowString = GetComponentInChildren<LineRenderer>(true);
            if (arrowVisual == null)
            {
                Transform found = transform.Find("NockedArrow");
                if (found != null) arrowVisual = found;
            }

            if (bowString != null)
            {
                bowString.useWorldSpace = false;
                bowString.positionCount = 3;
                bowString.startWidth = 0.0045f;
                bowString.endWidth = 0.0045f;
            }

            if (arrowVisual != null) arrowVisual.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            draw = 0f;
            isDrawing = false;
            releaseTime = 0f;
            ApplyPose(0f);
        }

        /// <summary>Applies the runtime rest pose in the editor preview.</summary>
        public void ApplyEditorRestPose()
        {
            transform.localPosition = restLocalPosition;
            transform.localRotation = Quaternion.Euler(restLocalEuler);
        }

        private void OnDisable()
        {
            isDrawing = false;
            draw = 0f;
            releaseTime = 0f;
            if (playerCamera == null) playerCamera = Camera.main;
            if (playerCamera != null) playerCamera.fieldOfView = defaultFov;
            if (arrowVisual != null) arrowVisual.gameObject.SetActive(false);
            if (bowString != null) bowString.enabled = false;
        }

        private void Update()
        {
            if (playerCamera == null) playerCamera = Camera.main;

            if (isDrawing)
                draw = Mathf.Clamp01(draw + Time.deltaTime / Mathf.Max(0.05f, drawDuration));
            else if (draw > 0f)
                draw = Mathf.MoveTowards(draw, 0f, Time.deltaTime * 5.0f);

            ApplyPose(draw);
            releaseTime = Mathf.Max(0f, releaseTime - Time.deltaTime);

            if (playerCamera != null)
            {
                float target = isDrawing ? Mathf.Lerp(defaultFov, aimFov, Mathf.InverseLerp(0.0f, 0.55f, draw)) : defaultFov;
                playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, target, Time.deltaTime * 8.0f);
            }
        }

        public void BeginDraw()
        {
            if (!CanDraw) return;

            if (EconomyManager.Instance != null && EconomyManager.Instance.GetResourceCount(ResourceType.Arrow) <= 0)
            {
                AudioManager.Instance?.PlaySFX2D("bow_empty", 0.55f);
                return;
            }

            isDrawing = true;
            draw = 0f;
            releaseTime = 0f;

            if (arrowVisual != null) arrowVisual.gameObject.SetActive(true);
            if (bowString != null) bowString.enabled = true;
            GameEvents.TriggerWeaponAction(WeaponAction.BowDraw, 0.7f);
            AudioManager.Instance?.PlaySFX2D("bow_draw", 0.55f);
        }

        public void ReleaseShot()
        {
            if (!isDrawing) return;

            isDrawing = false;
            float power = Mathf.Clamp01(draw);

            if (arrowVisual != null) arrowVisual.gameObject.SetActive(false);

            if (power < 0.14f) return;

            if (EconomyManager.Instance != null && !EconomyManager.Instance.ConsumeResource(ResourceType.Arrow, 1))
            {
                AudioManager.Instance?.PlaySFX2D("bow_empty", 0.5f);
                return;
            }

            lastShotTime = Time.time;
            SpawnArrow(power);
            GameEvents.TriggerWeaponAction(WeaponAction.BowRelease, 0.8f + power * 0.3f);

            AudioManager.Instance?.PlaySFX3D("bow_release", transform.position, 0.85f, 30.0f);
            GameEvents.TriggerNoiseEmitted(transform.position, noiseRadius);
            releasedDraw = VisualDraw(power);
            releaseTime = 0.16f;
            draw = 0f;
        }

        public void CancelDraw()
        {
            if (!isDrawing) return;
            isDrawing = false;
            if (arrowVisual != null) arrowVisual.gameObject.SetActive(false);
        }

        private void SpawnArrow(float power)
        {
            if (arrowPrefab == null || playerCamera == null) return;

            Vector3 origin = playerCamera.transform.position
                             + playerCamera.transform.forward * 0.65f
                             + playerCamera.transform.right * 0.07f
                             - playerCamera.transform.up * 0.05f;
            origin = StickProjectile.UnobstructedOrigin(playerCamera.transform.position, origin);

            Vector3 direction = playerCamera.transform.forward;
            float spread = Mathf.Lerp(0.030f, 0.002f, power);
            direction += playerCamera.transform.right * Random.Range(-spread, spread);
            direction += playerCamera.transform.up * Random.Range(-spread, spread);
            direction.Normalize();

            float speed = Mathf.Lerp(minSpeed, maxSpeed, power);
            GameObject go = Instantiate(arrowPrefab, origin, Quaternion.LookRotation(direction));
            StickProjectile projectile = go.GetComponent<StickProjectile>();
            if (projectile != null)
            {
                projectile.Launch(origin, direction, speed, damage, 0.60f, gameObject);
            }
        }

        private void ApplyPose(float drawAmount)
        {
            if (weaponModel == null) return;

            float visualDraw = VisualDraw(drawAmount);
            Vector3 pos = Vector3.Lerp(restLocalPosition, drawLocalPosition, visualDraw);
            Quaternion rot = Quaternion.Slerp(Quaternion.Euler(restLocalEuler), Quaternion.Euler(drawLocalEuler), visualDraw);

            // A tiny breathing sway keeps the idle bow from looking frozen.
            float breath = Mathf.Sin(Time.time * 1.7f) * 0.0025f * (1f - visualDraw * 0.7f);
            float drawTremor = isDrawing ? Mathf.Sin(Time.time * 23f) * 0.0012f * visualDraw : 0f;
            weaponModel.localPosition = pos + new Vector3(breath + drawTremor, breath * 0.5f, 0f);
            weaponModel.localRotation = rot;

            float elapsed = 0.16f - releaseTime;
            float bounce = releaseTime > 0f
                ? releasedDraw * Mathf.Exp(-elapsed * 33f) * Mathf.Cos(elapsed * 64f) : 0f;
            UpdateString(visualDraw + bounce);
        }

        private static float VisualDraw(float amount) => 1f - Mathf.Pow(1f - amount, 1.5f);

        private void UpdateString(float drawAmount)
        {
            float halfHeight = bowHalfHeight - limbHeightTravel * drawAmount;
            float tipZ = stringTipZ - limbTipTravel * drawAmount;
            var localNock = new Vector3(0f, 0f, stringTipZ - stringPull * drawAmount);
            if (limbs != null) limbs.SetBlendShapeWeight(0, drawAmount * 100f);

            if (bowString != null)
            {
                bowString.enabled = true;
                Matrix4x4 modelToLine = bowString.transform.worldToLocalMatrix * weaponModel.localToWorldMatrix;
                bowString.SetPosition(0, modelToLine.MultiplyPoint3x4(new Vector3(0f, halfHeight, tipZ)));
                bowString.SetPosition(1, modelToLine.MultiplyPoint3x4(localNock));
                bowString.SetPosition(2, modelToLine.MultiplyPoint3x4(new Vector3(0f, -halfHeight, tipZ)));
            }
            if (nockTransform != null) nockTransform.position = weaponModel.TransformPoint(localNock);
            if (arrowVisual == null) return;
            if (arrowVisual.gameObject.activeSelf != isDrawing) arrowVisual.gameObject.SetActive(isDrawing);
            if (!isDrawing) return;
            arrowVisual.position = nockTransform != null ? nockTransform.position : weaponModel.TransformPoint(localNock);
            arrowVisual.rotation = weaponModel.rotation * Quaternion.Euler(arrowAlignment);
        }
    }
}
