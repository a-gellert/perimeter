using UnityEngine;
using Perimeter.Core;
using Perimeter.Interaction;

namespace Perimeter.Environment
{
    /// <summary>
    /// Storyline Rescue Radio Beacon situated on the Northern Ridge.
    /// Requires repair with Fuel, Scrap, and Tectonic Amber to broadcast SOS and trigger the final rescue defense.
    /// Ported directly from Godot's RescueRadioBeacon.
    /// </summary>
    public class RescueRadioBeacon : MonoBehaviour, IInteractable
    {
        [Header("Repair Requirements")]
        [SerializeField] private int requiredFuel = 4;
        [SerializeField] private int requiredScrap = 15;
        [SerializeField] private int requiredAmber = 2;

        [Header("Current Progress")]
        [SerializeField] private int currentFuel = 0;
        [SerializeField] private int currentScrap = 0;
        [SerializeField] private int currentAmber = 0;
        [SerializeField] private bool isRepaired = false;
        [SerializeField] private bool isBroadcasting = false;

        [Header("Visuals")]
        [SerializeField] private Light beaconLight;
        [SerializeField] private ParticleSystem transmissionVfx;

        public bool IsRepaired => isRepaired;
        public bool IsBroadcasting => isBroadcasting;

        public string GetInteractionPrompt()
        {
            if (!isRepaired)
            {
                return $"[E] Ремонт радиомаяка (Топливо: {currentFuel}/{requiredFuel}, Металл: {currentScrap}/{requiredScrap}, Янтарь: {currentAmber}/{requiredAmber})";
            }
            else if (!isBroadcasting)
            {
                return CanBroadcast(out _)
                    ? "[E] Передать сигнал SOS (Вызвать спасательный вертолет)"
                    : "Маяк готов. Сначала завершите разведку штолен.";
            }
            return "Радиомаяк: Передача сигнала SOS активна!";
        }

        public bool CanInteract(GameObject player)
        {
            if (isBroadcasting) return false;
            if (!isRepaired) return true;
            return CanBroadcast(out _);
        }

        public void Interact(GameObject player)
        {
            if (!isRepaired)
            {
                bool depositedAny = false;

                if (currentFuel < requiredFuel && EconomyManager.Instance != null && EconomyManager.Instance.ConsumeResource(ResourceType.Fuel, 1))
                {
                    currentFuel++;
                    depositedAny = true;
                }
                if (currentScrap < requiredScrap && EconomyManager.Instance != null && EconomyManager.Instance.ConsumeResource(ResourceType.Scrap, 1))
                {
                    currentScrap++;
                    depositedAny = true;
                }
                if (currentAmber < requiredAmber && EconomyManager.Instance != null && EconomyManager.Instance.ConsumeResource(ResourceType.TectonicAmber, 1))
                {
                    currentAmber++;
                    depositedAny = true;
                }

                if (depositedAny)
                {
                    if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3D("trap_snap", transform.position, 0.7f);
                    CheckCompletion();
                }
            }
            else if (!isBroadcasting)
            {
                if (!CanBroadcast(out string reason))
                {
                    GameEvents.TriggerNotification(reason);
                    return;
                }

                StartBroadcast();
            }
        }

        /// <summary>
        /// The SOS is a story milestone: broadcasting before the "sos_beacon"
        /// quest becomes active would be lost forever, because the beacon can
        /// only transmit once.
        /// </summary>
        private bool CanBroadcast(out string reason)
        {
            reason = null;
            if (Quests.QuestManager.Instance == null) return true;

            if (Quests.QuestManager.Instance.IsQuestActive("sos_beacon") ||
                Quests.QuestManager.Instance.IsQuestCompleted("sos_beacon"))
            {
                return true;
            }

            reason = "Маяк готов, но сигнал передавать рано: сначала завершите разведку Серных Штолен.";
            return false;
        }

        public void CheckCompletion()
        {
            if (currentFuel >= requiredFuel && currentScrap >= requiredScrap && currentAmber >= requiredAmber)
            {
                isRepaired = true;
                if (beaconLight != null) beaconLight.enabled = true;
                Debug.Log("[RescueRadioBeacon] Radio beacon fully repaired!");
            }
        }

        public void StartBroadcast()
        {
            if (isBroadcasting) return;

            isBroadcasting = true;
            if (transmissionVfx != null) transmissionVfx.Play();
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3D("alarm_bell", transform.position, 1.5f);

            // Trigger final night defense raid
            GameEvents.TriggerNightRaidStarted(5); // Peak wave
            GameSignals.Emit("beacon.sos");
            Debug.Log("[RescueRadioBeacon] SOS signal broadcasting! Defend the beacon until dawn!");
        }
    }
}
