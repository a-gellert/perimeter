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

        private Camera playerCamera;
        private float draw;
        private bool isDrawing;
        private bool hasArrowCached = true;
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
                bowString.useWorldSpace = true;
                bowString.positionCount = 3;
                bowString.startWidth = 0.008f;
                bowString.endWidth = 0.008f;
            }

            if (arrowVisual != null) arrowVisual.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            draw = 0f;
            isDrawing = false;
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
            if (playerCamera == null) playerCamera = Camera.main;
            if (playerCamera != null) playerCamera.fieldOfView = defaultFov;
            if (arrowVisual != null) arrowVisual.gameObject.SetActive(false);
            if (bowString != null) bowString.enabled = false;
        }

        private void Update()
        {
            if (playerCamera == null) playerCamera = Camera.main;

            if (isDrawing)
            {
                draw = Mathf.Clamp01(draw + Time.deltaTime / Mathf.Max(0.05f, drawDuration));
                if (EconomyManager.Instance != null && EconomyManager.Instance.GetResourceCount(ResourceType.Arrow) <= 0)
                {
                    // No arrow nocked: still allow the visual draw, but release is a dry click.
                }
            }
            else if (draw > 0f)
            {
                draw = Mathf.MoveTowards(draw, 0f, Time.deltaTime * 5.0f);
            }

            ApplyPose(draw);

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
            hasArrowCached = true;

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

            if (power < 0.14f)
            {
                draw = 0f;
                return;
            }

            if (EconomyManager.Instance != null && !EconomyManager.Instance.ConsumeResource(ResourceType.Arrow, 1))
            {
                AudioManager.Instance?.PlaySFX2D("bow_empty", 0.5f);
                draw = 0f;
                return;
            }

            lastShotTime = Time.time;
            SpawnArrow(power);
            GameEvents.TriggerWeaponAction(WeaponAction.BowRelease, 0.8f + power * 0.3f);

            AudioManager.Instance?.PlaySFX3D("bow_release", transform.position, 0.85f, 30.0f);
            GameEvents.TriggerNoiseEmitted(transform.position, noiseRadius);
            draw = 0f;
        }

        public void CancelDraw()
        {
            if (!isDrawing) return;
            isDrawing = false;
            draw = 0f;
            if (arrowVisual != null) arrowVisual.gameObject.SetActive(false);
        }

        private void SpawnArrow(float power)
        {
            if (arrowPrefab == null || playerCamera == null) return;

            Vector3 origin = playerCamera.transform.position
                             + playerCamera.transform.forward * 0.65f
                             + playerCamera.transform.right * 0.07f
                             - playerCamera.transform.up * 0.05f;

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

            // The visual draw ramps in with a little resistance and settles
            // softly at full draw, while the gameplay power stays linear.
            float visualDraw = Mathf.SmoothStep(0f, 1f, drawAmount);
            Vector3 pos = Vector3.Lerp(restLocalPosition, drawLocalPosition, visualDraw);
            Quaternion rot = Quaternion.Slerp(Quaternion.Euler(restLocalEuler), Quaternion.Euler(drawLocalEuler), visualDraw);

            // A tiny breathing sway keeps the idle bow from looking frozen.
            float breath = Mathf.Sin(Time.time * 1.7f) * 0.0025f * (1f - visualDraw * 0.7f);
            float drawTremor = isDrawing ? Mathf.Sin(Time.time * 23f) * 0.0012f * visualDraw : 0f;
            weaponModel.localPosition = pos + new Vector3(breath + drawTremor, breath * 0.5f, 0f);
            weaponModel.localRotation = rot;

            UpdateString(drawAmount);
            UpdateNockedArrow(drawAmount);
        }

        private void UpdateString(float drawAmount)
        {
            if (bowString == null) return;

            // The string is real geometry (not baked into the bow mesh), so
            // keep it visible even in the idle pose.
            bowString.enabled = true;

            Vector3 top = transform.TransformPoint(new Vector3(0f, bowHalfHeight, stringTipZ));
            Vector3 bottom = transform.TransformPoint(new Vector3(0f, -bowHalfHeight, stringTipZ));
            Vector3 nock = transform.TransformPoint(new Vector3(0f, 0f, stringTipZ - stringPull * drawAmount));

            bowString.SetPosition(0, top);
            bowString.SetPosition(1, nock);
            bowString.SetPosition(2, bottom);
        }

        private void UpdateNockedArrow(float drawAmount)
        {
            if (arrowVisual == null) return;

            bool visible = isDrawing && hasArrowCached;
            if (arrowVisual.gameObject.activeSelf != visible) arrowVisual.gameObject.SetActive(visible);
            if (!visible) return;

            arrowVisual.localPosition = new Vector3(0f, 0f, stringTipZ + 0.02f - stringPull * drawAmount);
            arrowVisual.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
    }
}
