using UnityEngine;
using Perimeter.Core;
using Perimeter.Interaction;

namespace Perimeter.Building
{
    /// <summary>
    /// Survivor Barracks providing shelter and accelerated rest for colonists.
    /// Ported directly from Godot's SettlerBarracks.
    /// </summary>
    public class Barracks : MonoBehaviour, IInteractable
    {
        [Header("Requirements")]
        [SerializeField] private int requiredLogs = 10;
        [SerializeField] private int requiredScrap = 5;
        [SerializeField] private int currentLogs = 0;
        [SerializeField] private int currentScrap = 0;
        [SerializeField] private bool isCompleted = false;

        [Header("Visuals")]
        [SerializeField] private GameObject ghostVisual;
        [SerializeField] private GameObject completedVisual;

        public bool IsCompleted => isCompleted;
        public int CurrentLogs => currentLogs;
        public int CurrentScrap => currentScrap;

        private void Start()
        {
            UpdateVisuals();
            gameObject.tag = "Shelter";
        }

        public string GetInteractionPrompt()
        {
            if (!isCompleted)
                return $"Барак выживших: {currentLogs}/{requiredLogs} брёвен, {currentScrap}/{requiredScrap} металла";
            return "Барак выживших (Укрытие активно)";
        }

        public bool CanInteract(GameObject player) => !isCompleted;

        public void Interact(GameObject player)
        {
            if (currentLogs < requiredLogs && EconomyManager.Instance != null && EconomyManager.Instance.DropLog())
            {
                currentLogs++;
                CheckCompletion();
                return;
            }
            if (currentScrap < requiredScrap && EconomyManager.Instance != null && EconomyManager.Instance.ConsumeResource(ResourceType.Scrap, 1))
            {
                currentScrap++;
                CheckCompletion();
                return;
            }
        }

        public void CheckCompletion()
        {
            if (currentLogs >= requiredLogs && currentScrap >= requiredScrap)
            {
                isCompleted = true;
                UpdateVisuals();
                GameEvents.TriggerStructureCompleted(gameObject);
            }
        }

        /// <summary>
        /// Restores saved construction progress without replaying signals.
        /// </summary>
        public void RestoreState(int savedLogs, int savedScrap, bool savedCompleted)
        {
            currentLogs = Mathf.Clamp(savedLogs, 0, requiredLogs);
            currentScrap = Mathf.Clamp(savedScrap, 0, requiredScrap);
            isCompleted = savedCompleted;
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            if (ghostVisual != null) ghostVisual.SetActive(!isCompleted);
            if (completedVisual != null) completedVisual.SetActive(isCompleted);
        }
    }
}
