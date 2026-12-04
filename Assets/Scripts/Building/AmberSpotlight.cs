using System.Collections.Generic;
using UnityEngine;
using Perimeter.Core;
using Perimeter.Interaction;

namespace Perimeter.Building
{
    /// <summary>
    /// Tectonic Amber UV Spotlight.
    /// Emits a high-intensity UV beam that burns and slows photophobic nocturnal mutants.
    /// Ported directly from Godot's AmberSpotlight.
    /// </summary>
    public class AmberSpotlight : MonoBehaviour, IInteractable
    {
        [Header("Requirements")]
        [SerializeField] private int requiredScrap = 3;
        [SerializeField] private int requiredAmber = 1;
        [SerializeField] private int currentScrap = 0;
        [SerializeField] private int currentAmber = 0;
        [SerializeField] private bool isCompleted = false;

        [Header("UV Light Beam")]
        [SerializeField] private Light spotlight;
        [SerializeField] private float beamRange = 25.0f;
        [SerializeField] private float beamAngle = 45.0f;
        [SerializeField] private float scorchDps = 35.0f;

        [Header("Visuals")]
        [SerializeField] private GameObject ghostVisual;
        [SerializeField] private GameObject completedVisual;

        [Tooltip("Thermal damage is applied in batches; this is the scan period.")]
        [SerializeField] private float scanInterval = 0.15f;

        public bool IsCompleted => isCompleted;
        public int CurrentScrap => currentScrap;
        public int CurrentAmber => currentAmber;

        // Non-allocating overlap query + de-duplication so child colliders on a
        // mutant cannot apply the same burn several times per scan.
        private readonly Collider[] overlapBuffer = new Collider[64];
        private readonly HashSet<AI.MutantBase> burnTargets = new HashSet<AI.MutantBase>();
        private float scanTimer;
        private float elapsedSinceScan;

        private void Start()
        {
            UpdateVisuals();
        }

        private void Update()
        {
            if (!isCompleted || spotlight == null || !spotlight.enabled) return;

            float dt = Time.deltaTime;
            scanTimer += dt;
            elapsedSinceScan += dt;
            if (scanTimer < Mathf.Max(0.05f, scanInterval)) return;

            float scannedTime = elapsedSinceScan;
            scanTimer = 0f;
            elapsedSinceScan = 0f;

            Vector3 origin = transform.position;
            int count = Physics.OverlapSphereNonAlloc(
                origin, beamRange, overlapBuffer, ~0, QueryTriggerInteraction.Ignore);

            if (count <= 0) return;

            burnTargets.Clear();
            Vector3 beamForward = spotlight.transform.forward;
            float halfAngle = beamAngle * 0.5f;

            for (int i = 0; i < count; i++)
            {
                Collider col = overlapBuffer[i];
                if (col == null) continue;

                AI.MutantBase mutant = col.GetComponentInParent<AI.MutantBase>();
                if (mutant == null || !mutant.IsAlive || !burnTargets.Add(mutant)) continue;

                Vector3 toMutant = mutant.transform.position - origin;
                if (toMutant.sqrMagnitude < 0.01f) continue;

                if (Vector3.Angle(beamForward, toMutant) <= halfAngle)
                {
                    // Apply the accumulated time so DPS stays correct at the
                    // throttled scan rate.
                    mutant.TakeThermalDamage(scorchDps * scannedTime);
                }
            }
        }

        public string GetInteractionPrompt()
        {
            if (!isCompleted)
                return $"Янтарный прожектор: {currentScrap}/{requiredScrap} металла, {currentAmber}/{requiredAmber} янтаря";
            return "Янтарный УФ-прожектор (Активен)";
        }

        public bool CanInteract(GameObject player) => !isCompleted;

        public void Interact(GameObject player)
        {
            if (currentScrap < requiredScrap && EconomyManager.Instance != null && EconomyManager.Instance.ConsumeResource(ResourceType.Scrap, 1))
            {
                currentScrap++;
                CheckCompletion();
                return;
            }
            if (currentAmber < requiredAmber && EconomyManager.Instance != null && EconomyManager.Instance.ConsumeResource(ResourceType.TectonicAmber, 1))
            {
                currentAmber++;
                CheckCompletion();
                return;
            }
        }

        public void CheckCompletion()
        {
            if (currentScrap >= requiredScrap && currentAmber >= requiredAmber)
            {
                isCompleted = true;
                UpdateVisuals();
                GameEvents.TriggerStructureCompleted(gameObject);
            }
        }

        /// <summary>
        /// Restores a saved spotlight without replaying construction signals.
        /// </summary>
        public void RestoreState(int savedScrap, int savedAmber, bool savedCompleted)
        {
            currentScrap = Mathf.Clamp(savedScrap, 0, requiredScrap);
            currentAmber = Mathf.Clamp(savedAmber, 0, requiredAmber);
            isCompleted = savedCompleted;
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            if (ghostVisual != null) ghostVisual.SetActive(!isCompleted);
            if (completedVisual != null) completedVisual.SetActive(isCompleted);
            if (spotlight != null) spotlight.enabled = isCompleted;
        }
    }
}
