using System;
using UnityEngine;

namespace Perimeter.Core
{
    /// <summary>
    /// Monetization Manager for Perimeter.
    /// Supports Rewarded Ads (Parachute drops, emergency amber flare) and IAP.
    /// Includes mock simulation for Editor/Desktop/WebGL and ready hooks for Mobile.
    /// </summary>
    public class MonetizationManager : MonoBehaviour
    {
        public static MonetizationManager Instance { get; private set; }

        public event Action<string> OnRewardGranted;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        public void ShowRewardedVideo(string placementId, Action onComplete, Action onFailed = null)
        {
            Debug.Log($"[MonetizationManager] Showing Rewarded Video for placement: {placementId}");
            // In Desktop / WebGL / Editor, grant reward immediately after simulation
            onComplete?.Invoke();
            OnRewardGranted?.Invoke(placementId);

            // Trigger specific game rewards
            if (placementId == "humanitarian_airdrop")
            {
                if (EconomyManager.Instance != null)
                {
                    EconomyManager.Instance.AddResource(ResourceType.Fuel, 2);
                    EconomyManager.Instance.AddResource(ResourceType.Provisions, 3);
                    Debug.Log("[Monetization] Granted Humanitarian Airdrop (+2 Fuel, +3 Provisions)");
                }
            }
            else if (placementId == "emergency_amber_flare")
            {
                Debug.Log("[Monetization] Triggered Emergency Amber Flare (Mutants scorched for 20s)");
            }
        }

        public void PurchaseProduct(string productId, Action onSuccess, Action onFailure = null)
        {
            Debug.Log($"[MonetizationManager] Purchasing Product: {productId}");
            onSuccess?.Invoke();
        }
    }
}
