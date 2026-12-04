using System;
using UnityEngine;
using Perimeter.Core;
using Perimeter.Interaction;

namespace Perimeter.Combat
{
    /// <summary>
    /// Steel bear trap for base perimeter defense.
    /// Deals 65 damage, roots mutant for 3.5s, snaps with metallic sound.
    /// Ported directly from Godot's BearTrap.
    /// </summary>
    public class BearTrap : MonoBehaviour, IInteractable
    {
        [Header("Trap Settings")]
        [SerializeField] private float damage = 65.0f;
        [SerializeField] private float rootDuration = 3.5f;
        [SerializeField] private bool isArmed = true;

        [Header("Visuals")]
        [SerializeField] private GameObject openTrapMesh;
        [SerializeField] private GameObject closedTrapMesh;

        public bool IsArmed => isArmed;
        public event Action<GameObject> OnTrapTriggered;

        private void Start()
        {
            UpdateVisuals();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!isArmed) return;

            AI.MutantBase mutant = other.GetComponentInParent<AI.MutantBase>();
            if (mutant != null && mutant.IsAlive)
            {
                SnapTrap(mutant);
            }
        }

        public void SnapTrap(AI.MutantBase target)
        {
            isArmed = false;
            UpdateVisuals();

            // Play snap SFX
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX3D("trap_snap", transform.position, 1.2f);
            }

            // Deal damage and root
            target.TakeDamage(damage, transform.position);
            target.ApplyRoot(rootDuration);

            OnTrapTriggered?.Invoke(target.gameObject);
            Debug.Log($"[BearTrap] Trapped mutant {target.name} for {rootDuration}s!");
        }

        public string GetInteractionPrompt()
        {
            return isArmed ? "Капкан взведен" : "[E] Взвести капкан";
        }

        public bool CanInteract(GameObject player) => !isArmed;

        public void Interact(GameObject player)
        {
            isArmed = true;
            UpdateVisuals();
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX3D("trap_snap", transform.position, 0.5f);
            }
        }

        /// <summary>
        /// Restores the armed/disarmed state after a save load.
        /// </summary>
        public void RestoreState(bool savedArmed)
        {
            isArmed = savedArmed;
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            if (openTrapMesh != null) openTrapMesh.SetActive(isArmed);
            if (closedTrapMesh != null) closedTrapMesh.SetActive(!isArmed);
        }
    }
}
