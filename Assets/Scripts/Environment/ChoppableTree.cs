using System.Collections;
using UnityEngine;
using Perimeter.Core;
using Perimeter.Interaction;

namespace Perimeter.Environment
{
    /// <summary>
    /// Choppable taiga pine/birch. Hits shake the trunk and throw wood chips.
    /// When the health runs out the tree topples away from the player, leaves a
    /// stump and drops several physical logs that can be carried on the shoulder.
    /// </summary>
    public class ChoppableTree : MonoBehaviour, IInteractable
    {
        [Header("Tree Stats")]
        [SerializeField] private float maxHealth = 100.0f;
        [SerializeField] private float currentHealth = 100.0f;
        [SerializeField] private int logYield = 3;
        [SerializeField] private float fallDuration = 2.2f;
        [SerializeField] private float treeHeight = 13.5f;

        [Header("Prefabs to Spawn")]
        [SerializeField] private GameObject logPrefab;
        [SerializeField] private GameObject stumpPrefab;
        [SerializeField] private ParticleSystem woodChipsParticle;

        private bool isFelled = false;
        private bool isFalling = false;
        private Coroutine shakeRoutine;

        public bool IsFelled => isFelled;
        public bool IsFalling => isFalling;

        private void Start()
        {
            currentHealth = maxHealth;
            gameObject.tag = "Choppable";
        }

        public string GetInteractionPrompt()
        {
            return $"[ЛКМ Топором] Рубить дерево ({Mathf.CeilToInt(currentHealth)}/{Mathf.CeilToInt(maxHealth)} HP)";
        }

        public bool CanInteract(GameObject player) => !isFelled;

        public void Interact(GameObject player)
        {
            // Prompt info only; actual chopping occurs via PlayerAxe.
        }

        public void HitByAxe(float damage, Vector3 hitPoint)
        {
            if (isFelled) return;

            currentHealth -= damage;
            SpawnHitFeedback(hitPoint);

            if (currentHealth <= 0f)
            {
                Vector3 fallDirection = transform.position - GetPlayerPosition(hitPoint);
                fallDirection.y = 0f;
                if (fallDirection.sqrMagnitude < 0.01f) fallDirection = transform.forward;
                BeginFall(fallDirection.normalized);
            }
            else if (shakeRoutine == null && isActiveAndEnabled)
            {
                shakeRoutine = StartCoroutine(ShakeTrunk());
            }
        }

        /// <summary>Starts the toppling animation immediately (used by instanced forest chunks).</summary>
        public void BeginFall(Vector3 fallDirection)
        {
            if (isFelled) return;

            isFelled = true;
            fallDirection.y = 0f;
            if (fallDirection.sqrMagnitude < 0.01f) fallDirection = transform.forward;
            fallDirection.Normalize();

            if (isActiveAndEnabled) StartCoroutine(FallRoutine(fallDirection));
        }

        private IEnumerator ShakeTrunk()
        {
            Quaternion baseRot = transform.localRotation;
            float elapsed = 0f;
            const float duration = 0.38f;
            while (elapsed < duration && !isFelled)
            {
                elapsed += Time.deltaTime;
                float damp = 1f - Mathf.Clamp01(elapsed / duration);
                float angle = Mathf.Sin(elapsed * 58f) * 1.9f * damp;
                transform.localRotation = baseRot * Quaternion.Euler(angle, 0f, angle * 0.55f);
                yield return null;
            }
            if (!isFelled) transform.localRotation = baseRot;
            shakeRoutine = null;
        }

        private IEnumerator FallRoutine(Vector3 fallDirection)
        {
            isFalling = true;

            Collider[] colliders = GetComponentsInChildren<Collider>();
            foreach (var col in colliders) col.enabled = false;

            Quaternion startRot = transform.rotation;
            Vector3 axis = Vector3.Cross(Vector3.up, fallDirection);
            if (axis.sqrMagnitude < 0.001f) axis = Vector3.right;
            axis.Normalize();

            AudioManager.Instance?.PlaySFX3D("tree_fall", transform.position + Vector3.up * 3f, 1.0f, 70f);

            float elapsed = 0f;
            float nextLeafTime = 0.25f;
            while (elapsed < fallDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / fallDuration);
                float eased = t * t; // accelerate like a real topple
                float angle = Mathf.Lerp(0f, 88f, eased);
                transform.rotation = Quaternion.AngleAxis(angle, axis) * startRot;

                if (elapsed >= nextLeafTime)
                {
                    nextLeafTime += 0.32f;
                    Vector3 crown = transform.position + transform.up * (treeHeight * transform.lossyScale.y * 0.62f);
                    RuntimeFX.SpawnLeafBurst(crown, new Color(0.22f, 0.38f, 0.16f), 7);
                }
                yield return null;
            }

            transform.rotation = Quaternion.AngleAxis(88f, axis) * startRot;

            Vector3 basePosition = transform.position;
            SpawnStump(basePosition, startRot);
            SpawnLogs(basePosition, fallDirection);
            RuntimeFX.SpawnWoodChips(basePosition + Vector3.up * 0.65f, fallDirection, 16, 1.25f);

            AudioManager.Instance?.PlaySFX3D("tree_crash", basePosition + fallDirection * 4f, 1.0f, 60f);
            GameSignals.Emit("tree.felled");
            Debug.Log($"[ChoppableTree] Tree felled! Produced {logYield} logs.");

            yield return new WaitForSeconds(0.5f);
            Destroy(gameObject);
        }

        private void SpawnStump(Vector3 basePosition, Quaternion baseRotation)
        {
            if (stumpPrefab != null)
            {
                Instantiate(stumpPrefab, basePosition, baseRotation);
                return;
            }

            float radius = 0.36f;
            CapsuleCollider capsule = GetComponent<CapsuleCollider>();
            if (capsule != null) radius = Mathf.Max(0.2f, capsule.radius * 0.85f);
            RuntimeFX.CreateStump(basePosition, baseRotation, radius, 0.42f);
        }

        private void SpawnLogs(Vector3 basePosition, Vector3 fallDirection)
        {
            if (logPrefab == null) return;

            Vector3 side = Vector3.Cross(Vector3.up, fallDirection).normalized;
            float usableHeight = treeHeight * Mathf.Max(0.2f, transform.lossyScale.y) * 0.72f;
            int count = Mathf.Max(1, logYield);

            for (int i = 0; i < count; i++)
            {
                float along = Mathf.Lerp(usableHeight * 0.22f, usableHeight, (i + 0.5f) / count);
                Vector3 spawnPos = basePosition
                                   + fallDirection * along
                                   + side * Random.Range(-0.6f, 0.6f)
                                   + Vector3.up * 0.45f;

                Quaternion rotation = Quaternion.Euler(
                    Random.Range(-6f, 6f),
                    Mathf.Atan2(fallDirection.x, fallDirection.z) * Mathf.Rad2Deg + Random.Range(-16f, 16f),
                    Random.Range(-5f, 5f));

                GameObject log = Instantiate(logPrefab, spawnPos, rotation);
                Rigidbody body = log.GetComponent<Rigidbody>();
                if (body != null)
                {
                    body.isKinematic = false;
                    body.linearVelocity = fallDirection * Random.Range(0.4f, 1.4f) + Vector3.up * 0.3f;
                }
            }
        }

        private void SpawnHitFeedback(Vector3 hitPoint)
        {
            RuntimeFX.SpawnWoodChips(hitPoint, -transform.forward + Vector3.up * 0.3f, 5, 1.0f);
            RuntimeFX.SpawnLeafBurst(hitPoint + Vector3.up * 1.1f, new Color(0.22f, 0.38f, 0.16f), 4);

            if (woodChipsParticle != null)
            {
                woodChipsParticle.transform.position = hitPoint;
                woodChipsParticle.Play();
            }
        }

        private Vector3 GetPlayerPosition(Vector3 fallback)
        {
            GameObject player = GameObject.FindWithTag("Player");
            return player != null ? player.transform.position : fallback - transform.forward * 2f;
        }
    }
}
