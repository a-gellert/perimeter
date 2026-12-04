using UnityEngine;
using Perimeter.Core;

namespace Perimeter.Interaction
{
    /// <summary>
    /// Collectible resource pickup in the world (Scrap, Fuel, Tectonic Amber, Spore Glands, Ammo).
    /// Ported directly from Godot's ResourcePickup.
    /// </summary>
    public class ResourcePickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private ResourceType resourceType = ResourceType.Scrap;
        [SerializeField] private int amount = 5;

        public ResourceType ResourceType => resourceType;
        public int Amount => amount;

        public string GetInteractionPrompt()
        {
            string name = GetResourceDisplayName();
            return $"[E] Подобрать: {name} x{amount}";
        }

        public bool CanInteract(GameObject player) => true;

        public void Interact(GameObject player)
        {
            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.AddResource(resourceType, amount);

                if (AudioManager.Instance != null)
                {
                    string sfx = resourceType == ResourceType.Log ? "chop" : "trap_snap";
                    AudioManager.Instance.PlaySFX3D(sfx, transform.position, 0.7f);
                }

                Destroy(gameObject);
            }
        }

        private string GetResourceDisplayName()
        {
            switch (resourceType)
            {
                case ResourceType.Log: return "Бревно";
                case ResourceType.Scrap: return "Металлолом";
                case ResourceType.Fuel: return "Канистра бензина";
                case ResourceType.TectonicAmber: return "Тектонический янтарь";
                case ResourceType.SporeGland: return "Споровая железа";
                case ResourceType.SporeJar: return "Банка со спорами";
                case ResourceType.RifleAmmo: return "Патроны ТОЗ-16";
                case ResourceType.Arrow: return "Стрелы";
                case ResourceType.Bolt: return "Арбалетные болты";
                case ResourceType.Fish: return "Рыба";
                case ResourceType.Meat: return "Мясо";
                case ResourceType.Hide: return "Шкура";
                case ResourceType.Provisions: return "Сухпаек";
                default: return "Ресурс";
            }
        }
    }
}
