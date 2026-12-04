using UnityEngine;
using Perimeter.Core;
using Perimeter.Interaction;

namespace Perimeter.Building
{
    /// <summary>
    /// Fortified wooden gate with heavy bar lock.
    /// Supports opening/closing and defensive durability.
    /// Ported directly from Godot's FortifiedGate.
    /// </summary>
    public class FortifiedGate : MonoBehaviour, IInteractable
    {
        [Header("Requirements")]
        [SerializeField] private int requiredLogs = 6;
        [SerializeField] private int requiredScrap = 4;
        [SerializeField] private int currentLogs = 0;
        [SerializeField] private int currentScrap = 0;
        [SerializeField] private bool isCompleted = false;

        [Header("Gate State")]
        [SerializeField] private bool isOpen = false;
        [SerializeField] private Transform doorTransform;
        [SerializeField] private float openAngle = 90.0f;
        [SerializeField] private float maxHp = 400.0f;
        [SerializeField] private float currentHp = 400.0f;

        [Header("Visuals")]
        [SerializeField] private GameObject ghostVisual;
        [SerializeField] private GameObject completedVisual;
        [SerializeField] private Collider solidCollider;

        public bool IsCompleted => isCompleted;
        public bool IsOpen => isOpen;
        public float CurrentHp => currentHp;
        public float MaxHp => maxHp;
        public int CurrentLogs => currentLogs;
        public int CurrentScrap => currentScrap;

        private void Start()
        {
            UpdateVisuals();
        }

        public string GetInteractionPrompt()
        {
            if (!isCompleted)
            {
                int carriedLogs = EconomyManager.Instance != null ? EconomyManager.Instance.PlayerLogs : 0;
                if (currentLogs < requiredLogs && carriedLogs > 0)
                    return $"[E] Вложить бревно в ворота ({currentLogs}/{requiredLogs})";
                else if (currentScrap < requiredScrap)
                    return $"[E] Вложить металл в ворота ({currentScrap}/{requiredScrap})";
                return $"Ворота требуют: {requiredLogs - currentLogs} брёвен, {requiredScrap - currentScrap} металла";
            }
            return isOpen ? "[E] Закрыть ворота" : "[E] Открыть ворота";
        }

        public bool CanInteract(GameObject player) => true;

        public void Interact(GameObject player)
        {
            if (!isCompleted)
            {
                if (currentLogs < requiredLogs && EconomyManager.Instance != null && EconomyManager.Instance.DropLog())
                {
                    currentLogs++;
                    if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3D("chop", transform.position, 0.8f);
                    CheckCompletion();
                    return;
                }
                if (currentScrap < requiredScrap && EconomyManager.Instance != null && EconomyManager.Instance.ConsumeResource(ResourceType.Scrap, 1))
                {
                    currentScrap++;
                    if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3D("trap_snap", transform.position, 0.5f);
                    CheckCompletion();
                    return;
                }
            }
            else
            {
                ToggleGate();
            }
        }

        public void ToggleGate()
        {
            isOpen = !isOpen;
            ApplyDoorState();
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX3D("chop", transform.position, 0.9f);
            }
        }

        /// <summary>
        /// Restores a saved gate without replaying construction signals.
        /// </summary>
        public void RestoreState(int savedLogs, int savedScrap, bool savedCompleted, bool savedOpen, float savedHp)
        {
            currentLogs = Mathf.Clamp(savedLogs, 0, requiredLogs);
            currentScrap = Mathf.Clamp(savedScrap, 0, requiredScrap);
            isCompleted = savedCompleted;
            isOpen = savedOpen;
            currentHp = isCompleted
                ? Mathf.Clamp(savedHp <= 0f ? maxHp : savedHp, 0f, maxHp)
                : maxHp;
            UpdateVisuals();
            ApplyDoorState();
        }

        private void ApplyDoorState()
        {
            if (doorTransform != null)
            {
                doorTransform.localRotation = Quaternion.Euler(0f, isOpen ? openAngle : 0f, 0f);
            }
        }

        public void CheckCompletion()
        {
            if (currentLogs >= requiredLogs && currentScrap >= requiredScrap)
            {
                isCompleted = true;
                currentHp = maxHp;
                UpdateVisuals();
                GameEvents.TriggerStructureCompleted(gameObject);
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3D("chop", transform.position, 1.2f);
            }
        }

        public void TakeDamage(float amount)
        {
            if (!isCompleted) return;
            currentHp -= amount;
            if (currentHp <= 0f)
            {
                currentHp = 0f;
                GameEvents.TriggerBreachAlarm(transform.position);
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3D("alarm_bell", transform.position, 1.5f);
                Destroy(gameObject);
            }
        }

        private void UpdateVisuals()
        {
            if (ghostVisual != null) ghostVisual.SetActive(!isCompleted);
            if (completedVisual != null) completedVisual.SetActive(isCompleted);
            if (solidCollider != null) solidCollider.enabled = isCompleted;
        }
    }
}
