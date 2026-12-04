using UnityEngine;
using Perimeter.Core;
using Perimeter.Interaction;

namespace Perimeter.Interaction
{
    /// <summary>
    /// Spore canning station on the outpost.
    /// Preserves raw dangerous mutant glands into sealed trade jars with salt.
    /// Ported directly from Godot's SporeCanningStation.
    /// </summary>
    public class SporeCanningStation : MonoBehaviour, IInteractable
    {
        public string GetInteractionPrompt()
        {
            if (EconomyManager.Instance != null && EconomyManager.Instance.BaseRawSpores > 0)
            {
                return $"[E] Законсервировать споровую железу в банку ({EconomyManager.Instance.BaseRawSpores} доступно)";
            }
            return "Станция консервации спор (требуются сырые железы)";
        }

        public bool CanInteract(GameObject player)
        {
            return EconomyManager.Instance != null && EconomyManager.Instance.BaseRawSpores > 0;
        }

        public void Interact(GameObject player)
        {
            if (EconomyManager.Instance != null && EconomyManager.Instance.ConsumeResource(ResourceType.SporeGland, 1))
            {
                EconomyManager.Instance.AddResource(ResourceType.SporeJar, 1);
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlaySFX3D("trap_snap", transform.position, 0.7f);
                }
                Debug.Log("[SporeCanningStation] Gland canned into sealed spore jar!");
            }
        }
    }
}
