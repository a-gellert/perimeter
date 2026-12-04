using UnityEngine;
using Perimeter.Building;
using Perimeter.Core;
using Perimeter.Interaction;
using Perimeter.Mobile;

namespace Perimeter.Player
{
    /// <summary>
    /// Handles forward raycast interaction for the player (trees, blueprints, logs, doors, beds, NPCs).
    /// Interaction is suspended while the Warden's tablet (Architect Mode) is open.
    /// </summary>
    public class PlayerInteraction : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private Transform rayOrigin;
        [SerializeField] private float rayDistance = 3.5f;
        [SerializeField] private LayerMask interactableLayers = ~0; // All layers or interactable
        [Tooltip("How many times per second the forward interaction probe runs.")]
        [SerializeField] private float scanInterval = 0.1f;

        [Header("Dropped Items")]
        [SerializeField] private GameObject logItemPrefab;
        [SerializeField] private float dropForwardOffset = 1.5f;
        [SerializeField] private float dropHeight = 0.5f;

        [Header("Survival — Quick Meal [H]")]
        [SerializeField] private float mealHungerRestore = 40f;
        [SerializeField] private float mealHealAmount = 8f;
        [SerializeField] private float mealCooldown = 1.0f;
        [Tooltip("Meals are eaten from the outpost supplies, so the player must be near the cordon.")]
        [SerializeField] private float mealOutpostRadius = 70f;

        private IInteractable currentInteractable;
        private GameObject currentTargetGO;
        private bool isArchitectMode = false;

        private PlayerController cachedController;
        private PlayerStats cachedStats;
        private float nextScanTime;
        private float nextMealTime;
        private string lastPromptText;
        private IInteractable lastPromptTarget;

        private void OnEnable()
        {
            GameEvents.OnCameraModeChanged += HandleCameraModeChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnCameraModeChanged -= HandleCameraModeChanged;
        }

        private void HandleCameraModeChanged(CameraMode mode)
        {
            isArchitectMode = (mode == CameraMode.ARCHITECT);
            if (isArchitectMode)
            {
                ClearInteraction();
            }
        }

        private void Update()
        {
            if (isArchitectMode) return;

            // The prompt only needs a few refreshes per second; raycasting and
            // querying the interactable every frame wasted CPU and rebuilt the
            // HUD text object constantly.
            if (Time.time >= nextScanTime)
            {
                nextScanTime = Time.time + Mathf.Max(0.02f, scanInterval);
                CheckInteraction();
            }

            if (PerimeterInput.ConsumeInteract())
            {
                PerformInteraction();
            }

            // Drop carried log with [G]
            if (PerimeterInput.ConsumeDropLog())
            {
                DropCarriedLog();
            }

            // Quick meal with [H] (consumes outpost provisions/fish/meat)
            if (PerimeterInput.ConsumeEat())
            {
                TryEatMeal();
            }
        }

        private void CheckInteraction()
        {
            Transform origin = rayOrigin;
            if (origin == null)
            {
                if (cachedController == null) cachedController = GetComponent<PlayerController>();
                origin = cachedController != null ? cachedController.HeadTransform : transform;
            }

            Ray ray = new Ray(origin.position, origin.forward);
            int mask = interactableLayers & ~(1 << gameObject.layer);

            if (Physics.Raycast(ray, out RaycastHit hit, rayDistance, mask, QueryTriggerInteraction.Collide))
            {
                IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
                if (interactable != null && interactable.CanInteract(gameObject))
                {
                    currentInteractable = interactable;
                    currentTargetGO = hit.collider.gameObject;
                    DispatchPrompt(interactable, interactable.GetInteractionPrompt(), currentTargetGO);
                    return;
                }
            }

            // The player often stands inside the ladder trigger volume, in
            // which case a ray from the head starts inside the collider and
            // does not report a hit. Fall back to the nearest ladder.
            ClimbableLadder nearbyLadder = ClimbableLadder.FindClosest(origin.position, 2.0f);
            if (nearbyLadder != null && nearbyLadder.CanInteract(gameObject))
            {
                currentInteractable = nearbyLadder;
                currentTargetGO = nearbyLadder.gameObject;
                DispatchPrompt(nearbyLadder, nearbyLadder.GetInteractionPrompt(), currentTargetGO);
                return;
            }

            ClearInteraction();
        }

        private void DispatchPrompt(IInteractable target, string prompt, GameObject targetObject)
        {
            if (target == lastPromptTarget && string.Equals(prompt, lastPromptText)) return;

            lastPromptTarget = target;
            lastPromptText = prompt;
            GameEvents.TriggerContextActionUpdated(prompt, targetObject);
        }

        private void ClearInteraction()
        {
            if (currentInteractable == null && currentTargetGO == null) return;

            currentInteractable = null;
            currentTargetGO = null;
            lastPromptTarget = null;
            lastPromptText = null;
            GameEvents.TriggerContextActionUpdated(string.Empty, null);
        }

        public void PerformInteraction()
        {
            if (currentInteractable != null && currentInteractable.CanInteract(gameObject))
            {
                currentInteractable.Interact(gameObject);
                nextScanTime = 0f;
                CheckInteraction();
            }
        }

        private void TryEatMeal()
        {
            if (Time.time < nextMealTime) return;
            nextMealTime = Time.time + Mathf.Max(0.2f, mealCooldown);

            if (cachedStats == null) cachedStats = PlayerStats.Instance != null
                ? PlayerStats.Instance
                : GetComponent<PlayerStats>();
            if (cachedStats == null || cachedStats.IsDead) return;

            if (!IsNearOutpost())
            {
                GameEvents.TriggerNotification("Есть можно только на кордоне — вернитесь на базу.");
                AudioManager.Instance?.PlaySFX2D("bow_empty", 0.35f);
                return;
            }

            if (cachedStats.Hunger >= 99.5f && cachedStats.CurrentHp >= cachedStats.MaxHp - 0.5f)
            {
                GameEvents.TriggerNotification("Вы сыты и здоровы.");
                return;
            }

            EconomyManager economy = EconomyManager.Instance;
            if (economy == null) return;

            string mealName;
            if (economy.ConsumeResource(ResourceType.Provisions, 1))
            {
                mealName = "сухпаёк";
            }
            else if (economy.ConsumeResource(ResourceType.Fish, 1))
            {
                mealName = "рыба";
            }
            else if (economy.ConsumeResource(ResourceType.Meat, 1))
            {
                mealName = "мясо";
            }
            else
            {
                GameEvents.TriggerNotification("На кордоне закончилась еда.");
                AudioManager.Instance?.PlaySFX2D("bow_empty", 0.4f);
                return;
            }

            cachedStats.EatFood(mealHungerRestore, mealHealAmount);
            GameSignals.Emit("survival.meal", 1f);
            AudioManager.Instance?.PlaySFX2D("fish_catch", 0.35f);
            GameEvents.TriggerNotification(
                $"Перекус: {mealName} · +{Mathf.RoundToInt(mealHungerRestore)} сытости, +{Mathf.RoundToInt(mealHealAmount)} HP");
        }

        private bool IsNearOutpost()
        {
            WorldZoneManager zones = WorldZoneManager.Instance;
            if (zones != null)
            {
                return zones.IsNearOutpost(transform.position, mealOutpostRadius);
            }

            Vector3 offset = transform.position - new Vector3(380f, 16f, 204f);
            offset.y = 0f;
            return offset.sqrMagnitude <= mealOutpostRadius * mealOutpostRadius;
        }

        private void DropCarriedLog()
        {
            if (EconomyManager.Instance == null || !EconomyManager.Instance.DropLog()) return;

            if (logItemPrefab == null)
            {
                Debug.LogWarning("[PlayerInteraction] Dropped a log, but logItemPrefab is not assigned.");
                return;
            }

            Vector3 spawnPos = transform.position + transform.forward * dropForwardOffset + Vector3.up * dropHeight;
            Quaternion spawnRot = Quaternion.Euler(0f, transform.eulerAngles.y + Random.Range(-25f, 25f), 0f);
            Instantiate(logItemPrefab, spawnPos, spawnRot);

            Debug.Log("[PlayerInteraction] Dropped carried log.");
        }
    }
}
