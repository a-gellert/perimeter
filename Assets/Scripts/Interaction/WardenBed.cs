using UnityEngine;
using Perimeter.Core;

namespace Perimeter.Interaction
{
    /// <summary>
    /// Bed in the Warden's Cabin.
    /// Interacting opens the sleep dialog with a 1-12 hour slider.
    /// Ported directly from Godot's BedInteraction.
    /// </summary>
    public class WardenBed : MonoBehaviour, IInteractable
    {
        public string GetInteractionPrompt()
        {
            return "[E] Лечь спать (Выбрать часы сна)";
        }

        public bool CanInteract(GameObject player) => true;

        public void Interact(GameObject player)
        {
            GameEvents.TriggerRequestSleepDialog(gameObject);
        }
    }
}
