using UnityEngine;
using Perimeter.Core;
using Perimeter.Interaction;

namespace Perimeter.Building
{
    /// <summary>
    /// Ghost Blueprint and Completed Palisade Wall.
    /// Handles staged log/scrap deposits, physical completion, health, breach alarm, and repairs.
    /// Ported directly from Godot's GhostWall.
    /// </summary>
    public class GhostWall : MonoBehaviour, IInteractable
    {
        [Header("Build Requirements")]
        [SerializeField] private int requiredLogs = 4;
        [SerializeField] private int requiredScrap = 2;

        [Header("Current Progress")]
        [SerializeField] private int currentLogs = 0;
        [SerializeField] private int currentScrap = 0;
        [SerializeField] private bool isCompleted = false;

        [Header("Durability & Defense")]
        [SerializeField] private float maxHp = 250.0f;
        [SerializeField] private float currentHp = 250.0f;

        [Header("Visuals & Collision")]
        [SerializeField] private GameObject ghostVisual;
        [SerializeField] private GameObject completedVisual;
        [SerializeField] private Collider solidCollider;

        public bool IsCompleted => isCompleted;
        public float CurrentHp => currentHp;
        public float MaxHp => maxHp;
        public int CurrentLogs => currentLogs;
        public int RequiredLogs => requiredLogs;
        public int CurrentScrap => currentScrap;
        public int RequiredScrap => requiredScrap;

        private void Start()
        {
            UpdateVisualState();
        }

        public string GetInteractionPrompt()
        {
            if (!isCompleted)
            {
                int carriedLogs = EconomyManager.Instance != null ? EconomyManager.Instance.PlayerLogs : 0;
                if (currentLogs < requiredLogs && carriedLogs > 0)
                {
                    return $"[E] Вложить бревно ({currentLogs}/{requiredLogs})";
                }
                else if (currentScrap < requiredScrap && EconomyManager.Instance != null && EconomyManager.Instance.BaseScrap > 0)
                {
                    return $"[E] Вложить металл ({currentScrap}/{requiredScrap})";
                }
                return $"Нужно: {requiredLogs - currentLogs} брёвен, {requiredScrap - currentScrap} металла";
            }
            else if (currentHp < maxHp)
            {
                return $"[E] Чинить стену ({Mathf.RoundToInt(currentHp)}/{Mathf.RoundToInt(maxHp)} HP)";
            }
            return $"Частокол укреплен ({Mathf.RoundToInt(currentHp)} HP)";
        }

        public bool CanInteract(GameObject player)
        {
            if (!isCompleted)
            {
                int carriedLogs = EconomyManager.Instance != null ? EconomyManager.Instance.PlayerLogs : 0;
                bool hasLogs = currentLogs < requiredLogs && carriedLogs > 0;
                bool hasScrap = currentScrap < requiredScrap && EconomyManager.Instance != null && EconomyManager.Instance.BaseScrap > 0;
                return hasLogs || hasScrap;
            }
            return currentHp < maxHp;
        }

        public void Interact(GameObject player)
        {
            if (!isCompleted)
            {
                // Try deposit carried log
                if (currentLogs < requiredLogs && EconomyManager.Instance != null && EconomyManager.Instance.DropLog())
                {
                    currentLogs++;
                    if (AudioManager.Instance != null)
                    {
                        AudioManager.Instance.PlaySFX3D("chop", transform.position, 0.8f);
                    }
                    CheckCompletion();
                    return;
                }

                // Try deposit scrap
                if (currentScrap < requiredScrap && EconomyManager.Instance != null && EconomyManager.Instance.ConsumeResource(ResourceType.Scrap, 1))
                {
                    currentScrap++;
                    if (AudioManager.Instance != null)
                    {
                        AudioManager.Instance.PlaySFX3D("trap_snap", transform.position, 0.5f);
                    }
                    CheckCompletion();
                    return;
                }
            }
            else if (currentHp < maxHp)
            {
                // Repair
                if (EconomyManager.Instance != null && EconomyManager.Instance.ConsumeResource(ResourceType.Scrap, 1))
                {
                    currentHp = Mathf.Min(maxHp, currentHp + 50.0f);
                    if (AudioManager.Instance != null)
                    {
                        AudioManager.Instance.PlaySFX3D("trap_snap", transform.position, 0.6f);
                    }
                }
            }
        }

        /// <summary>
        /// Restores a saved wall without replaying construction signals.
        /// </summary>
        public void RestoreState(int savedLogs, int savedScrap, bool savedCompleted, float savedHp)
        {
            currentLogs = Mathf.Clamp(savedLogs, 0, requiredLogs);
            currentScrap = Mathf.Clamp(savedScrap, 0, requiredScrap);
            isCompleted = savedCompleted;
            currentHp = isCompleted
                ? Mathf.Clamp(savedHp <= 0f ? maxHp : savedHp, 0f, maxHp)
                : maxHp;
            UpdateVisualState();
        }

        public void CheckCompletion()
        {
            if (currentLogs >= requiredLogs && currentScrap >= requiredScrap)
            {
                isCompleted = true;
                currentHp = maxHp;
                UpdateVisualState();
                GameEvents.TriggerStructureCompleted(gameObject);

                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlaySFX3D("chop", transform.position, 1.2f);
                }
                Debug.Log("[GhostWall] Wall construction finished!");
            }
        }

        public void TakeDamage(float amount)
        {
            if (!isCompleted) return;

            currentHp -= amount;
            if (currentHp <= 0f)
            {
                currentHp = 0f;
                // Breach alarm!
                GameEvents.TriggerBreachAlarm(transform.position);
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlaySFX3D("alarm_bell", transform.position, 1.5f, 80.0f);
                }
                Debug.LogWarning("[GhostWall] Perimeter breached! Wall destroyed!");
                Destroy(gameObject);
            }
        }

        private void UpdateVisualState()
        {
            if (ghostVisual != null) ghostVisual.SetActive(!isCompleted);
            if (completedVisual != null) completedVisual.SetActive(isCompleted);
            if (solidCollider != null) solidCollider.enabled = isCompleted;
        }
    }
}
