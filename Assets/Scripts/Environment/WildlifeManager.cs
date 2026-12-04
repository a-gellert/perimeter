using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Perimeter.Hunting;

namespace Perimeter.Environment
{
    /// <summary>
    /// Puts a modest population of ambient wildlife into the world at startup:
    /// rabbits, deer and boars on the ground, and a few squirrels on tree
    /// trunks. Everything is local-only: no networking, no save state.
    /// </summary>
    public class WildlifeManager : MonoBehaviour
    {
        [Header("Prefabs")]
        [SerializeField] private GameObject rabbitPrefab;
        [SerializeField] private GameObject squirrelPrefab;
        [SerializeField] private GameObject deerPrefab;
        [SerializeField] private GameObject boarPrefab;

        [Header("Craftpix Species (optional)")]
        [SerializeField] private GameObject wolfPrefab;
        [SerializeField] private GameObject foxPrefab;
        [SerializeField] private GameObject bearPrefab;
        [SerializeField] private GameObject owlPrefab;
        [SerializeField] private GameObject hedgehogPrefab;

        [Header("Population")]
        [SerializeField] private int rabbitCount = 12;
        [SerializeField] private int deerCount = 7;
        [SerializeField] private int boarCount = 6;
        [SerializeField] private int squirrelCount = 9;
        [SerializeField] private int wolfCount = 4;
        [SerializeField] private int foxCount = 3;
        [SerializeField] private int bearCount = 1;
        [SerializeField] private int owlCount = 3;
        [SerializeField] private int hedgehogCount = 4;

        [Header("Placement")]
        [SerializeField] private int randomSeed = 20261108;
        [SerializeField] private float mapHalf = 430.0f;
        [SerializeField] private float baseCampX = 380.0f;
        [SerializeField] private float baseCampZ = 204.0f;
        [SerializeField] private float minDistanceFromCamp = 28.0f;
        [SerializeField] private int maxTreeCandidates = 400;

        private System.Random rng;

        private void Start()
        {
            rng = new System.Random(randomSeed);

            // One hunting module owns the yield table and per-run statistics.
            HuntingManager.EnsureInstance(transform);

            SpawnGroundSpecies(rabbitPrefab, rabbitCount, "Rabbit");
            SpawnGroundSpecies(deerPrefab, deerCount, "Deer");
            SpawnGroundSpecies(boarPrefab, boarCount, "Boar");
            SpawnSquirrels(squirrelPrefab, squirrelCount);

            // Craftpix species are optional: they only spawn when a prefab has
            // been wired into the manager (see Perimeter/World/Add Craftpix
            // Wildlife to Manager).
            SpawnIfAssigned(wolfPrefab, wolfCount, "Wolf");
            SpawnIfAssigned(foxPrefab, foxCount, "Fox");
            SpawnIfAssigned(bearPrefab, bearCount, "Bear");
            SpawnIfAssigned(owlPrefab, owlCount, "Owl");
            SpawnIfAssigned(hedgehogPrefab, hedgehogCount, "Hedgehog");
        }

        private void SpawnIfAssigned(GameObject prefab, int count, string label)
        {
            if (prefab == null || count <= 0) return;
            SpawnGroundSpecies(prefab, count, label);
        }

        private void SpawnGroundSpecies(GameObject prefab, int count, string label)
        {
            if (prefab == null)
            {
                Debug.LogWarning($"[WildlifeManager] {label} prefab is not assigned.", this);
                return;
            }

            int spawned = 0;
            int attempts = 0;
            int maxAttempts = Mathf.Max(40, count * 30);
            int groundMask = LayerMask.GetMask("Ground");

            while (spawned < count && attempts < maxAttempts)
            {
                attempts++;

                Vector2 point;
                if (rng.NextDouble() < 0.6)
                {
                    // Bias spawns toward the starting camp so the player meets
                    // animals early, but keep them outside the palisade.
                    float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float radius = 34f + (float)rng.NextDouble() * 180f;
                    point = new Vector2(baseCampX + Mathf.Cos(angle) * radius,
                        baseCampZ + Mathf.Sin(angle) * radius);
                }
                else
                {
                    point = new Vector2(
                        -mapHalf + (float)rng.NextDouble() * mapHalf * 2f,
                        -mapHalf + (float)rng.NextDouble() * mapHalf * 2f);
                }

                if (point.magnitude < 0.01f) continue;
                float dx = point.x - baseCampX;
                float dz = point.y - baseCampZ;
                if (dx * dx + dz * dz < minDistanceFromCamp * minDistanceFromCamp) continue;

                int mask = groundMask != 0 ? groundMask : ~0;
                if (!Physics.Raycast(new Vector3(point.x, 250f, point.y), Vector3.down,
                        out RaycastHit hit, 600f, mask, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                // Water and sheer mountain faces are not animal habitat.
                if (hit.point.y < 2.2f) continue;
                if (Vector3.Angle(hit.normal, Vector3.up) > 38f) continue;

                Vector3 candidate = hit.point + Vector3.up * 0.15f;
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit navHit, 7f, NavMesh.AllAreas))
                {
                    continue;
                }

                float yaw = (float)rng.NextDouble() * 360f;
                GameObject animal = Instantiate(prefab, navHit.position, Quaternion.Euler(0f, yaw, 0f), transform);
                animal.name = label + "_" + spawned;

                var wildlife = animal.GetComponent<WildlifeAnimal>();
                if (wildlife != null)
                {
                    wildlife.ApplySizeVariation(0.82f + (float)rng.NextDouble() * 0.42f);
                }

                spawned++;
            }

            if (spawned < count)
            {
                Debug.Log($"[WildlifeManager] Spawned {spawned}/{count} {label} (valid ground positions were scarce).", this);
            }
        }

        private void SpawnSquirrels(GameObject prefab, int count)
        {
            if (prefab == null)
            {
                Debug.LogWarning("[WildlifeManager] Squirrel prefab is not assigned.", this);
                return;
            }

            var candidates = new List<Vector3>();
            var chunks = Object.FindObjectsByType<MultiMeshForestChunk>(FindObjectsSortMode.None);
            for (int c = 0; c < chunks.Length; c++)
            {
                var chunk = chunks[c];
                if (chunk == null) continue;
                if (chunk.name.IndexOf("Spore", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                int total = chunk.TotalTrees;
                if (total <= 0) continue;

                int stride = Mathf.Max(1, total / 12);
                for (int i = 0; i < total; i += stride)
                {
                    Matrix4x4 m = chunk.GetTreeTransform(i);
                    if (m.lossyScale.sqrMagnitude < 0.01f) continue;

                    Vector3 pos = m.GetColumn(3);
                    float dx = pos.x - baseCampX;
                    float dz = pos.z - baseCampZ;
                    if (dx * dx + dz * dz < 18f * 18f) continue;

                    candidates.Add(pos);
                    if (candidates.Count >= maxTreeCandidates * 2) break;
                }
                if (candidates.Count >= maxTreeCandidates * 2) break;
            }

            if (candidates.Count == 0)
            {
                Debug.LogWarning("[WildlifeManager] No forest trees found for squirrel placement.", this);
                return;
            }

            for (int i = 0; i < count && candidates.Count > 0; i++)
            {
                int index = rng.Next(candidates.Count);
                Vector3 tree = candidates[index];
                candidates.RemoveAt(index);

                Vector3 offset = new Vector3(
                    (float)rng.NextDouble() * 0.5f - 0.25f,
                    2.0f + (float)rng.NextDouble() * 0.7f,
                    (float)rng.NextDouble() * 0.5f - 0.25f);
                float yaw = (float)rng.NextDouble() * 360f;
                GameObject squirrel = Instantiate(prefab, tree + offset,
                    Quaternion.Euler(0f, yaw, 0f), transform);
                squirrel.name = "Squirrel_" + i;

                var wildlife = squirrel.GetComponent<WildlifeAnimal>();
                if (wildlife != null)
                {
                    wildlife.ApplySizeVariation(0.82f + (float)rng.NextDouble() * 0.42f);
                }
            }
        }
    }
}
