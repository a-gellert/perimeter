using UnityEngine;
using Perimeter.Core;

namespace Perimeter.Interaction
{
    /// <summary>
    /// Physical log lying on the ground.
    /// Can be picked up on the shoulder by the player (up to 3 logs).
    /// Ported directly from Godot's LogItem.
    /// </summary>
    public class LogItem : MonoBehaviour, IInteractable
    {
        public string GetInteractionPrompt()
        {
            if (EconomyManager.Instance != null && EconomyManager.Instance.CanPickupLog())
            {
                return $"[E] Взять бревно на плечо ({EconomyManager.Instance.PlayerLogs}/{EconomyManager.Instance.MaxShoulderLogs})";
            }
            return "Плечо занято (максимум 3 бревна)";
        }

        public bool CanInteract(GameObject player)
        {
            return EconomyManager.Instance != null && EconomyManager.Instance.CanPickupLog();
        }

        public void Interact(GameObject player)
        {
            if (EconomyManager.Instance != null && EconomyManager.Instance.PickupLog())
            {
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlaySFX3D("chop", transform.position, 0.6f);
                }
                Destroy(gameObject);
            }
        }
    }
}
