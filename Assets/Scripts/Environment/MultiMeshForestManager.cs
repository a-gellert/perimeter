using System.Collections.Generic;
using UnityEngine;

namespace Perimeter.Environment
{
    /// <summary>
    /// Generates and manages the 10x10 Chunk MultiMesh Forest (~5,000 taiga pine trees)
    /// across the 1000x1000m world map.
    /// Ported directly from Godot's TerrainGenerator._build_choppable_forest().
    /// </summary>
    public class MultiMeshForestManager : MonoBehaviour
    {
        public static MultiMeshForestManager Instance { get; private set; }

        [Header("Grid Configuration (1000x1000m)")]
        [SerializeField] private int gridChunksX = 10;
        [SerializeField] private int gridChunksZ = 10;
        [SerializeField] private float chunkSize = 100.0f;
        [SerializeField] private int targetTreesPerChunk = 115;
        [SerializeField] private int maxAttemptsPerChunk = 320;

        [Header("Terrain-Aware Placement")]
        [SerializeField] private float outpostClearingRadius = 32.0f;
        [SerializeField] private float minTreeAltitude = 3.0f;
        [SerializeField] private float maxTreeAltitude = 115.0f;
        [SerializeField] private float maxSlopeAngle = 28.0f;
        [SerializeField] private bool respectPaintedLayers = true;
        [SerializeField] private int dirtTrailLayerIndex = 1;
        [SerializeField] private int cliffRockLayerIndex = 3;

        [Header("Assets")]
        [SerializeField] private Mesh treeMesh;
        [SerializeField] private Mesh secondaryTreeMesh;
        [SerializeField] private Mesh farTreeMesh;
        [SerializeField] private Material treeMaterial;
        [SerializeField] private Material treeFoliageMaterial;
        [SerializeField] private GameObject fallingTreePrefab;
        [SerializeField] private Collider terrainCollider;

        [Header("Statistics")]
        [SerializeField] private int totalForestChunks = 0;
        [SerializeField] private int totalForestTrees = 0;

        public int TotalForestChunks => totalForestChunks;
        public int TotalForestTrees => totalForestTrees;

        private readonly Dictionary<Vector2Int, MultiMeshForestChunk> chunks = new Dictionary<Vector2Int, MultiMeshForestChunk>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            LoadDefaultAssetsIfNeeded();

            // Keep the inspector statistics truthful for hand-edited / baked scenes.
            if (transform.childCount > 0) CacheExistingChunks();
        }

        private void Start()
        {
            // If chunks have not been baked or generated in scene, generate them now
            if (transform.childCount == 0)
            {
                GenerateForest();
            }
            else
            {
                CacheExistingChunks();
            }
        }

        private void LateUpdate()
        {
            if (Application.isPlaying)
            {
                MultiMeshForestFarBatch.Flush();
            }
        }

        public void LoadDefaultAssetsIfNeeded()
        {
            if (terrainCollider == null)
            {
                var terrainObj = GameObject.Find("Terrain_Sculpt");
                if (terrainObj != null) terrainCollider = terrainObj.GetComponent<Collider>();
            }

#if UNITY_EDITOR
            if (treeMesh == null)
            {
                treeMesh = LoadFirstFbxMesh("Assets/Art/CedarValley/Models/TREE_Pine_01.fbx")
                           ?? UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Models/Landscape/pine_high_canopy.asset");
            }
            if (secondaryTreeMesh == null)
            {
                secondaryTreeMesh = LoadFirstFbxMesh("Assets/Art/CedarValley/Models/TREE_Pine_02.fbx");
            }
            if (farTreeMesh == null)
            {
                farTreeMesh = LoadFirstFbxMesh("Assets/Art/CedarValley/Models/TREE_Pine_Far.fbx");
            }
            if (treeMaterial == null)
            {
                treeMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/CedarValley/Materials/M_Cedar_WoodTrim.mat")
                               ?? UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_LowPolyPine.mat");
            }
            if (treeFoliageMaterial == null)
            {
                treeFoliageMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/CedarValley/Materials/M_Cedar_FoliageCutout.mat");
            }
            if (fallingTreePrefab == null)
            {
                fallingTreePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ChoppablePineTree.prefab");
            }
#endif
        }

#if UNITY_EDITOR
        private static Mesh LoadFirstFbxMesh(string fbxPath)
        {
            foreach (var obj in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (obj is Mesh m) return m;
            }
            return null;
        }
#endif

        public void ClearForest()
        {
            chunks.Clear();
            totalForestChunks = 0;
            totalForestTrees = 0;

            var toDestroy = new List<GameObject>();
            for (int i = 0; i < transform.childCount; i++)
            {
                toDestroy.Add(transform.GetChild(i).gameObject);
            }

            foreach (var go in toDestroy)
            {
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
        }

        [ContextMenu("Refresh Forest Statistics")]
        public void CacheExistingChunks()
        {
            chunks.Clear();
            totalForestChunks = 0;
            totalForestTrees = 0;

            var existing = GetComponentsInChildren<MultiMeshForestChunk>(true);
            foreach (var c in existing)
            {
                chunks[c.ChunkCoord] = c;
                totalForestChunks++;
                totalForestTrees += c.TotalTrees;
            }
        }

        [ContextMenu("Generate Forest Chunks")]
        public void GenerateForest()
        {
            LoadDefaultAssetsIfNeeded();
            ClearForest();

            if (treeMesh == null || treeMaterial == null)
            {
                Debug.LogError("[MultiMeshForestManager] Cannot generate forest: treeMesh or treeMaterial is null!");
                return;
            }

            TerrainCollider tc = terrainCollider as TerrainCollider;
            TerrainData tData = tc != null ? tc.terrainData : null;
            Vector3 tPos = tc != null ? tc.transform.position : Vector3.zero;
            Vector3 tSize = tData != null ? tData.size : new Vector3(1000f, 180f, 1000f);
            float[,,] alphamap = null;
            int alphaW = 0, alphaH = 0, alphaLayers = 0;
            if (respectPaintedLayers && tData != null && tData.alphamapLayers > 0)
            {
                alphaW = tData.alphamapWidth;
                alphaH = tData.alphamapHeight;
                alphaLayers = tData.alphamapLayers;
                alphamap = tData.GetAlphamaps(0, 0, alphaW, alphaH);
            }

            int chunkCount = 0;
            int treeCount = 0;
            int maxAttempts = Mathf.Max(targetTreesPerChunk, maxAttemptsPerChunk);

            for (int cx = 0; cx < gridChunksX; cx++)
            {
                for (int cz = 0; cz < gridChunksZ; cz++)
                {
                    float xStart = -500.0f + cx * chunkSize;
                    float xEnd = xStart + chunkSize;
                    float zStart = -500.0f + cz * chunkSize;
                    float zEnd = zStart + chunkSize;

                    var rng = new System.Random(42 + cx * 73 + cz * 179);
                    var matrices = new List<Matrix4x4>();
                    var spruceFlags = new List<bool>();
                    int attempts = 0;

                    while (matrices.Count < targetTreesPerChunk && attempts < maxAttempts)
                    {
                        attempts++;

                        float tx = xStart + 2.0f + (float)rng.NextDouble() * (xEnd - xStart - 4.0f);
                        float tz = zStart + 2.0f + (float)rng.NextDouble() * (zEnd - zStart - 4.0f);

                        // 1. Exclude Warden Cabin / Outpost inner courtyard
                        float dxBase = tx - 380.0f;
                        float dzBase = tz - 204.0f;
                        if (dxBase * dxBase + dzBase * dzBase < outpostClearingRadius * outpostClearingRadius)
                            continue;

                        // 2. Exclude the abandoned western gas station / town clearing
                        if (tx < -220.0f && tx > -410.0f && tz > -120.0f && tz < 25.0f)
                        {
                            if (rng.NextDouble() > 0.12)
                                continue;
                        }

                        // 3. Sample exact ground height & slope from TerrainData
                        float ty = GetTerrainHeight(tx, tz);
                        if (ty < -1000f || ty > maxTreeAltitude || ty < minTreeAltitude)
                            continue;

                        if (tData != null)
                        {
                            float u = Mathf.Clamp01((tx - tPos.x) / Mathf.Max(0.01f, tSize.x));
                            float v = Mathf.Clamp01((tz - tPos.z) / Mathf.Max(0.01f, tSize.z));

                            if (tData.GetSteepness(u, v) > maxSlopeAngle)
                                continue;

                            // Skip trees on user-painted dirt roads/trails or cliff rock faces
                            if (alphamap != null)
                            {
                                int ax = Mathf.Clamp(Mathf.RoundToInt(u * (alphaW - 1)), 0, alphaW - 1);
                                int az = Mathf.Clamp(Mathf.RoundToInt(v * (alphaH - 1)), 0, alphaH - 1);
                                if (dirtTrailLayerIndex >= 0 && dirtTrailLayerIndex < alphaLayers &&
                                    alphamap[az, ax, dirtTrailLayerIndex] > 0.36f)
                                    continue;
                                if (cliffRockLayerIndex >= 0 && cliffRockLayerIndex < alphaLayers &&
                                    alphamap[az, ax, cliffRockLayerIndex] > 0.45f)
                                    continue;
                            }
                        }

                        float scaleRnd = 0.85f + (float)rng.NextDouble() * 0.42f;
                        float rotY = (float)rng.NextDouble() * 360.0f;

                        Matrix4x4 m = Matrix4x4.TRS(
                            new Vector3(tx, ty - 0.38f, tz),
                            Quaternion.Euler(0f, rotY, 0f),
                            Vector3.one * scaleRnd
                        );

                        matrices.Add(m);
                        spruceFlags.Add(secondaryTreeMesh != null && rng.NextDouble() < 0.40);
                    }

                    // Create chunk GameObject
                    var chunkObj = new GameObject($"Chunk_{cx}_{cz}");
                    chunkObj.transform.SetParent(transform, false);

                    var chunk = chunkObj.AddComponent<MultiMeshForestChunk>();
                    if (treeFoliageMaterial != null)
                    {
                        Mesh farMesh = farTreeMesh != null ? farTreeMesh : (secondaryTreeMesh != null ? secondaryTreeMesh : treeMesh);
                        var cfg = new ForestChunkLodConfig
                        {
                            nearDistance = 52f,
                            nearHysteresis = 8f,
                            nearPineMesh = treeMesh,
                            nearPineMaterial = treeMaterial,
                            nearSpruceMesh = secondaryTreeMesh != null ? secondaryTreeMesh : treeMesh,
                            nearSpruceMaterial = treeMaterial,
                            nearFoliageMaterial = treeFoliageMaterial,
                            farPineMesh = farMesh,
                            farPineMaterial = treeMaterial,
                            farSpruceMesh = farMesh,
                            farSpruceMaterial = treeMaterial,
                            farFoliageMaterial = treeFoliageMaterial
                        };
                        chunk.Initialize(new Vector2Int(cx, cz), matrices, spruceFlags.ToArray(), cfg, fallingTreePrefab);
                    }
                    else
                    {
                        chunk.Initialize(new Vector2Int(cx, cz), matrices, treeMesh, treeMaterial, fallingTreePrefab);
                    }

                    chunks[new Vector2Int(cx, cz)] = chunk;
                    chunkCount++;
                    treeCount += matrices.Count;
                }
            }

            totalForestChunks = chunkCount;
            totalForestTrees = treeCount;

            Debug.Log($"[MultiMeshForestManager] Generated 10x10 Chunk Forest: {chunkCount} chunks, {treeCount} total trees.");
        }

        private float GetTerrainHeight(float x, float z)
        {
            if (terrainCollider is TerrainCollider tc && tc.terrainData != null)
            {
                Vector3 tPos = tc.transform.position;
                Vector3 tSize = tc.terrainData.size;
                float u = Mathf.Clamp01((x - tPos.x) / Mathf.Max(0.01f, tSize.x));
                float v = Mathf.Clamp01((z - tPos.z) / Mathf.Max(0.01f, tSize.z));
                return tc.terrainData.GetInterpolatedHeight(u, v) + tPos.y;
            }
            if (terrainCollider != null)
            {
                var ray = new Ray(new Vector3(x, 400.0f, z), Vector3.down);
                if (terrainCollider.Raycast(ray, out RaycastHit hit, 800.0f))
                {
                    return hit.point.y;
                }
            }
            return -2000.0f;
        }

        public MultiMeshForestChunk GetChunk(int cx, int cz)
        {
            var key = new Vector2Int(cx, cz);
            if (chunks.TryGetValue(key, out var chunk)) return chunk;
            return null;
        }
    }
}
