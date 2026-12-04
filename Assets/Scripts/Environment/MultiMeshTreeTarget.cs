using UnityEngine;
using Perimeter.Core;
using Perimeter.Interaction;

namespace Perimeter.Environment
{
    /// <summary>
    /// Lightweight interaction & physics target for an individual tree inside a MultiMesh chunk.
    /// Ported directly from Godot's MultiMeshTreeTarget.
    /// </summary>
    public class MultiMeshTreeTarget : MonoBehaviour, IInteractable
    {
        [Header("Tree Info")]
        [SerializeField] private string treeName = "Таёжная Сосна";
        [SerializeField] private float maxHealth = 100.0f;
        [SerializeField] private float currentHealth = 100.0f;

        private MultiMeshForestChunk chunk;
        private int instanceIndex = -1;
        private bool isChopped = false;

        public MultiMeshForestChunk Chunk => chunk;
        public int InstanceIndex => instanceIndex;
        public bool IsChopped => isChopped;

        public void Initialize(MultiMeshForestChunk forestChunk, int index)
        {
            chunk = forestChunk;
            instanceIndex = index;
            currentHealth = maxHealth;
            isChopped = false;
        }

        public string GetInteractionPrompt()
        {
            return $"[ЛКМ Топором] Рубить {treeName} ({Mathf.CeilToInt(currentHealth)}/{Mathf.CeilToInt(maxHealth)} HP)";
        }

        public bool CanInteract(GameObject player) => !isChopped;

        public void Interact(GameObject player)
        {
            // Prompt display only; interaction triggered via PlayerAxe
        }

        public void HitByAxe(float damage, Vector3 hitPoint)
        {
            if (isChopped) return;

            currentHealth -= damage;

            if (currentHealth <= 0f)
            {
                Chop();
            }
        }

        public void Chop()
        {
            if (isChopped) return;
            isChopped = true;

            // Disable collider immediately to prevent double hits
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;

            Vector3 playerPos = transform.position - transform.forward;
            var playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null)
            {
                playerPos = playerObj.transform.position;
            }

            if (chunk != null)
            {
                chunk.ChopTree(instanceIndex, transform.localToWorldMatrix, playerPos);
            }

            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }
    }
}
