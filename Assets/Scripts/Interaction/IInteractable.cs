using UnityEngine;

namespace Perimeter.Interaction
{
    public interface IInteractable
    {
        string GetInteractionPrompt();
        void Interact(GameObject player);
        bool CanInteract(GameObject player);
    }
}
