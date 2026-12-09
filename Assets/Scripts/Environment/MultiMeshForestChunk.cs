using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Perimeter.Core;

namespace Perimeter.Environment
{
    /// <summary>
    /// Represents a 100x100m chunk of taiga forest with GPU-instanced near/far
    /// vegetation LODs. The near tier uses POLYGON/Synty-style LOD0 meshes, the
    /// far tier their LOD1 meshes. Interaction colliders are streamed in only for
    /// trees within a few dozen metres of the player.
    /// </summary>
    [ExecuteAlways]
    public class MultiMeshForestChunk : MonoBehaviour
    {
        [Header("Chunk Coordinates (100x100m)")]
        [SerializeField] private Vector2Int chunkCoord;
        [SerializeField] private Vector3 chunkCenter;
        [SerializeField] private Bounds chunkBounds;

        [Header("Rendering")]
        [SerializeField] private ForestChunkLodConfig lodConfig = new ForestChunkLodConfig();
        [SerializeField] private Matrix4x4[] treeMatrices;
        [Tooltip("True for spruce instances, false for pine.")]
        [SerializeField] private bool[] treeSpruce;
        [Tooltip("Detailed trees fade into haze at ~130m; draw chunks a little further for a safe margin.")]
        [SerializeField] private float visibilityDistance = 130.0f;
        [SerializeField] private ShadowCastingMode shadowCastingMode = ShadowCastingMode.On;
        [SerializeField] private bool receiveShadows = true;

        [Header("Interaction Streaming")]
        [Tooltip("Only trees within this horizontal radius get a choppable collider.")]
        [SerializeField] private float colliderBuildRadius = 45.0f;
        [Tooltip("Colliders are released beyond this radius to avoid churn.")]
        [SerializeField] private float colliderReleaseRadius = 70.0f;

        [Header("Prefabs")]
        [SerializeField] private GameObject fallingTreePrefab;

        [Header("Runtime State")]
        private bool[] treeFelled;
        private int totalTrees = 0;
        private Transform collidersRoot;
        private readonly Dictionary<int, GameObject> activeTargets = new Dictionary<int, GameObject>();
        private float updateTimer = 0f;

        private Matrix4x4[] nearPineMatrices;
        private Matrix4x4[] nearSpruceMatrices;
        private Matrix4x4[] farPineMatrices;
        private Matrix4x4[] farSpruceMatrices;
        private Matrix4x4[] nearExtraMatrices;
        private bool[] treeNearState;

        // The instance buckets only change when the camera moves/rotates enough
        // or a tree is felled. Reusing the previous arrays saves walking every
        // tree in the chunk on static frames.
        private bool hasRenderSnapshot;
        private Vector3 lastRenderCameraPosition;
        private Quaternion lastRenderCameraRotation;
        private int lastPineNearCount;
        private int lastSpruceNearCount;
        private int lastPineFarCount;
        private int lastSpruceFarCount;
        private int lastExtraNearCount;
        private const float RenderSnapshotMoveSqr = 0.36f; // 0.6 m
        private const float RenderSnapshotAngle = 2.0f;

        // Shared per-frame caches.
        private static readonly Plane[] CameraPlanes = new Plane[6];
        private static int planeFrame = -1;
        private static Camera planeCamera;
        private static Camera cachedMainCamera;
        private static int mainCameraCacheFrame = -1;
        private static Transform cachedPlayer;
        private static int playerCacheFrame = -1;

        public Vector2Int ChunkCoord => chunkCoord;
        public int TotalTrees => totalTrees;
        public Vector3 ChunkCenter => chunkCenter;
        public Bounds ChunkBounds => chunkBounds;
        public bool CollidersBuilt => activeTargets.Count > 0;

        /// <summary>New builder path with near/far POLY LODs and per-tree species.</summary>
        public void Initialize(
            Vector2Int coord,
            List<Matrix4x4> matrices,
            bool[] spruceFlags,
            ForestChunkLodConfig config,
            GameObject ftPrefab)
        {
            chunkCoord = coord;
            lodConfig = config ?? new ForestChunkLodConfig();
            fallingTreePrefab = ftPrefab;

            totalTrees = matrices.Count;
            treeMatrices = matrices.ToArray();
            treeFelled = new bool[totalTrees];

            treeSpruce = new bool[totalTrees];
            if (spruceFlags != null)
            {
                int count = Mathf.Min(totalTrees, spruceFlags.Length);
                for (int i = 0; i < count; i++) treeSpruce[i] = spruceFlags[i];
            }

            SetupBounds(coord);
        }

        /// <summary>Legacy/baker path: one far mesh, no near LOD.</summary>
        public void Initialize(
            Vector2Int coord,
            List<Matrix4x4> matrices,
            Mesh mesh,
            Material material,
            GameObject ftPrefab)
        {
            var config = new ForestChunkLodConfig
            {
                nearDistance = 0.0f,
                farPineMesh = mesh,
                farPineMaterial = material,
                farPineScale = 1.0f
            };
            Initialize(coord, matrices, null, config, ftPrefab);
        }

        private const float MapHalf = 500.0f;
        private const float ChunkWorldSize = 100.0f;

        private void SetupBounds(Vector2Int coord)
        {
            // The old formula used -450 + coord * 100 + 50, which shifted the
            // whole chunk (and its culling bounds) 50 m east/north of the trees.
            // Near the west/south edge that made the current chunk get frustum
            // culled while its trees were still on screen. Always derive the
            // centre from the same grid origin as the generator.
            float xCenter = -MapHalf + coord.x * ChunkWorldSize + ChunkWorldSize * 0.5f;
            float zCenter = -MapHalf + coord.y * ChunkWorldSize + ChunkWorldSize * 0.5f;
            chunkCenter = new Vector3(xCenter, 40.0f, zCenter);
            chunkBounds = new Bounds(chunkCenter, new Vector3(ChunkWorldSize, 130.0f, ChunkWorldSize));
            updateTimer = ((coord.x * 7 + coord.y * 13) % 10) * 0.05f;
            buffersValid = false;
            hasRenderSnapshot = false;
        }

        /// <summary>
        /// Rebuilds the serialized world-space bounds from ChunkCoord. Also
        /// called at runtime so scenes baked with the old offset self-correct.
        /// </summary>
        public void RefreshBounds()
        {
            SetupBounds(chunkCoord);
        }

        private bool buffersValid;

        private void Awake() { InitializeRuntimeState(); }
        private void OnEnable() { InitializeRuntimeState(); }

        private void InitializeRuntimeState()
        {
            SetupBounds(chunkCoord);

            // Scenes baked with the old 35/80 m switch would still pop. Keep
            // the detailed mesh out to a distance where the switch is tucked
            // into the haze, and never let the hysteresis shrink to zero.
            if (lodConfig != null)
            {
                lodConfig.nearDistance = Mathf.Clamp(lodConfig.nearDistance, 45.0f, 65.0f);
                lodConfig.nearHysteresis = Mathf.Max(lodConfig.nearHysteresis, 8.0f);
            }

            if (treeMatrices != null)
            {
                totalTrees = treeMatrices.Length;
                if (treeFelled == null || treeFelled.Length != totalTrees) treeFelled = new bool[totalTrees];
                if (treeSpruce == null || treeSpruce.Length != totalTrees) treeSpruce = new bool[totalTrees];
            }
            buffersValid = false;
        }

        private void Update()
        {
            // Edit-mode rendering is handled by OnRenderObject for the actual
            // Scene View / capture camera. Play mode is handled here.
            if (!Application.isPlaying) return;
            if (totalTrees == 0) return;

            updateTimer += Time.deltaTime;
            if (updateTimer >= 0.5f)
            {
                updateTimer = 0f;
                UpdateColliderStreaming();
            }

            RenderInstancedTrees(GetMainCamera());
        }

        private static Camera GetMainCamera()
        {
            if (cachedMainCamera == null || mainCameraCacheFrame + 60 < Time.frameCount)
            {
                cachedMainCamera = Camera.main;
                mainCameraCacheFrame = Time.frameCount;
            }
            return cachedMainCamera;
        }

        private static Transform GetPlayerTransform()
        {
            if (cachedPlayer == null || playerCacheFrame + 60 < Time.frameCount)
            {
                var player = GameObject.FindWithTag("Player");
                cachedPlayer = player != null ? player.transform : null;
                playerCacheFrame = Time.frameCount;
            }
            return cachedPlayer;
        }

        private void UpdateColliderStreaming()
        {
            Transform player = GetPlayerTransform();
            if (player == null || treeMatrices == null) return;

            Vector3 playerPos = player.position;
            float chunkDistSq = (playerPos - chunkCenter).sqrMagnitude;
            float maxChunkDist = colliderReleaseRadius + 80.0f;
            if (chunkDistSq > maxChunkDist * maxChunkDist)
            {
                ReleaseAllColliders();
                return;
            }

            if (collidersRoot == null)
            {
                var rootGo = new GameObject("TreeColliders");
                rootGo.transform.SetParent(transform, false);
                collidersRoot = rootGo.transform;
            }

            float buildSq = colliderBuildRadius * colliderBuildRadius;
            float releaseSq = colliderReleaseRadius * colliderReleaseRadius;

            for (int i = 0; i < totalTrees; i++)
            {
                activeTargets.TryGetValue(i, out var existing);
                if (existing == null) activeTargets.Remove(i);

                if (treeFelled != null && treeFelled[i])
                {
                    if (existing != null) RemoveTreeCollider(i);
                    continue;
                }

                Vector3 pos = treeMatrices[i].GetColumn(3);
                float dx = pos.x - playerPos.x;
                float dz = pos.z - playerPos.z;
                float distSq = dx * dx + dz * dz;

                bool hasCollider = existing != null;
                if (!hasCollider && distSq <= buildSq) AddTreeCollider(i);
                else if (hasCollider && distSq > releaseSq) RemoveTreeCollider(i);
            }
        }

        private void AddTreeCollider(int index)
        {
            if (collidersRoot == null || activeTargets.ContainsKey(index)) return;

            Matrix4x4 m = treeMatrices[index];
            Vector3 pos = m.GetColumn(3);
            Quaternion rot = m.rotation;
            Vector3 scale = m.lossyScale;

            var targetObj = new GameObject($"TreeTarget_{index}");
            targetObj.transform.SetParent(collidersRoot, false);
            targetObj.transform.position = pos;
            targetObj.transform.rotation = rot;
            targetObj.tag = "Choppable";

            var col = targetObj.AddComponent<CapsuleCollider>();
            col.radius = 0.42f * scale.x;
            col.height = 13.0f * scale.y;
            col.center = new Vector3(0f, col.height * 0.5f, 0f);

            var target = targetObj.AddComponent<MultiMeshTreeTarget>();
            target.Initialize(this, index);

            activeTargets[index] = targetObj;
        }

        private void RemoveTreeCollider(int index)
        {
            if (activeTargets.TryGetValue(index, out var go))
            {
                activeTargets.Remove(index);
                if (go != null)
                {
                    if (Application.isPlaying) Destroy(go);
                    else DestroyImmediate(go);
                }
            }
        }

        private void ReleaseAllColliders()
        {
            if (activeTargets.Count == 0 && collidersRoot == null) return;

            foreach (var kvp in activeTargets)
            {
                if (kvp.Value != null)
                {
                    if (Application.isPlaying) Destroy(kvp.Value);
                    else DestroyImmediate(kvp.Value);
                }
            }
            activeTargets.Clear();

            if (collidersRoot != null)
            {
                if (Application.isPlaying) Destroy(collidersRoot.gameObject);
                else DestroyImmediate(collidersRoot.gameObject);
                collidersRoot = null;
            }
        }

        private void EnsureBuffers()
        {
            int count = treeMatrices != null ? treeMatrices.Length : 0;
            if (count == 0) return;

            if (buffersValid && nearPineMatrices != null && nearPineMatrices.Length == count &&
                treeNearState != null && treeNearState.Length == count) return;

            nearPineMatrices = new Matrix4x4[count];
            nearSpruceMatrices = new Matrix4x4[count];
            farPineMatrices = new Matrix4x4[count];
            farSpruceMatrices = new Matrix4x4[count];
            nearExtraMatrices = new Matrix4x4[count];
            treeNearState = new bool[count];
            totalTrees = count;
            buffersValid = true;
        }

        private void RenderInstancedTrees(Camera cam)
        {
            if (lodConfig == null || cam == null) return;
            if (treeMatrices == null || treeMatrices.Length == 0) return;

            float distToCam = Vector3.Distance(cam.transform.position, chunkCenter);
            // Chunk centres sit ~70m from the farthest tree in the chunk. Culling at
            // visibility + a small margin removed chunks whose near trees were still
            // on screen (the "chunks pop in front of me" bug). Use the full chunk radius.
            if (distToCam > visibilityDistance + 80.0f) return;

            if (planeFrame != Time.frameCount || planeCamera != cam)
            {
                GeometryUtility.CalculateFrustumPlanes(cam, CameraPlanes);
                planeFrame = Time.frameCount;
                planeCamera = cam;
            }

            // Near chunks are always submitted: rotating in place must not make
            // the surrounding 100x100m chunk vanish at the screen edge.
            if (distToCam > 70.0f)
            {
                Bounds cullBounds = chunkBounds;
                cullBounds.Expand(new Vector3(40.0f, 20.0f, 40.0f));
                if (!GeometryUtility.TestPlanesAABB(CameraPlanes, cullBounds)) return;
            }

            EnsureBuffers();
            int count = treeMatrices.Length;

            float nearDistance = lodConfig.nearDistance;
            float hysteresis = Mathf.Max(0.0f, lodConfig.nearHysteresis);

            Vector3 camPos = cam.transform.position;
            Quaternion camRot = cam.transform.rotation;

            bool needsRebuild = !hasRenderSnapshot ||
                                (camPos - lastRenderCameraPosition).sqrMagnitude > RenderSnapshotMoveSqr ||
                                Quaternion.Angle(camRot, lastRenderCameraRotation) > RenderSnapshotAngle;

            if (needsRebuild)
            {
                hasRenderSnapshot = true;
                lastRenderCameraPosition = camPos;
                lastRenderCameraRotation = camRot;

                int pineNear = 0, spruceNear = 0, pineFar = 0, spruceFar = 0, extraNear = 0;
                float nearEnterSq = nearDistance > 0.0f
                    ? (nearDistance + hysteresis) * (nearDistance + hysteresis)
                    : -1.0f;
                float nearExitSq = nearDistance > 0.0f
                    ? Mathf.Max(0.0f, nearDistance - hysteresis) * Mathf.Max(0.0f, nearDistance - hysteresis)
                    : -1.0f;

                bool hasNear = lodConfig.nearPineMesh != null;
                bool hasFar = lodConfig.farPineMesh != null;

                for (int i = 0; i < count; i++)
                {
                    if (treeFelled != null && i < treeFelled.Length && treeFelled[i]) continue;

                    Matrix4x4 m = treeMatrices[i];
                    Vector3 pos = m.GetColumn(3);

                    // The chunk-level frustum test is coarse: a visible 100x100m
                    // chunk also submits every tree behind the camera and beyond
                    // the side planes. A conservative per-tree sphere test removes
                    // that invisible geometry without changing what is on screen.
                    if (!IsTreeInFrustum(pos)) continue;

                    float distSq = (pos - camPos).sqrMagnitude;

                    bool wasNear = treeNearState != null && i < treeNearState.Length && treeNearState[i];
                    bool near = false;
                    if (hasNear && nearDistance > 0.0f)
                    {
                        near = wasNear ? distSq <= nearExitSq : distSq <= nearEnterSq;
                    }
                    if (treeNearState != null && i < treeNearState.Length) treeNearState[i] = near;

                    bool spruce = treeSpruce != null && i < treeSpruce.Length && treeSpruce[i];

                    if (near)
                    {
                        if (spruce && lodConfig.nearSpruceMesh != null)
                            nearSpruceMatrices[spruceNear++] = ScaleMatrix(m, lodConfig.nearSpruceScale);
                        else
                            nearPineMatrices[pineNear++] = ScaleMatrix(m, lodConfig.nearPineScale);

                        if (lodConfig.nearExtraMesh != null)
                            nearExtraMatrices[extraNear++] = ScaleMatrix(m, lodConfig.nearExtraScale);
                    }
                    else
                    {
                        if (spruce && lodConfig.farSpruceMesh != null)
                            farSpruceMatrices[spruceFar++] = ScaleMatrix(m, lodConfig.farSpruceScale);
                        else if (hasFar)
                            farPineMatrices[pineFar++] = ScaleMatrix(m, lodConfig.farPineScale);
                    }
                }

                lastPineNearCount = pineNear;
                lastSpruceNearCount = spruceNear;
                lastPineFarCount = pineFar;
                lastSpruceFarCount = spruceFar;
                lastExtraNearCount = extraNear;
            }

            bool castShadows = distToCam < 44.0f;
            ShadowCastingMode castMode = castShadows ? shadowCastingMode : ShadowCastingMode.Off;

            DrawInstanced(lodConfig.nearPineMesh, lodConfig.nearPineMaterial, lodConfig.nearFoliageMaterial, nearPineMatrices, lastPineNearCount, castMode);
            DrawInstanced(lodConfig.nearSpruceMesh, lodConfig.nearSpruceMaterial, lodConfig.nearFoliageMaterial, nearSpruceMatrices, lastSpruceNearCount, castMode);
            DrawInstanced(lodConfig.nearExtraMesh, lodConfig.nearExtraMaterial, null, nearExtraMatrices, lastExtraNearCount, ShadowCastingMode.Off);

            if (Application.isPlaying)
            {
                // Batch far LODs globally in MultiMeshForestManager.LateUpdate.
                MultiMeshForestFarBatch.Submit(lodConfig.farPineMesh, lodConfig.farPineMaterial, lodConfig.farFoliageMaterial, farPineMatrices, lastPineFarCount);
                MultiMeshForestFarBatch.Submit(lodConfig.farSpruceMesh, lodConfig.farSpruceMaterial, lodConfig.farFoliageMaterial, farSpruceMatrices, lastSpruceFarCount);
            }
            else
            {
                DrawInstanced(lodConfig.farPineMesh, lodConfig.farPineMaterial, lodConfig.farFoliageMaterial, farPineMatrices, lastPineFarCount, ShadowCastingMode.Off);
                DrawInstanced(lodConfig.farSpruceMesh, lodConfig.farSpruceMaterial, lodConfig.farFoliageMaterial, farSpruceMatrices, lastSpruceFarCount, ShadowCastingMode.Off);
            }
        }

        private static Matrix4x4 ScaleMatrix(Matrix4x4 matrix, float scale)
        {
            if (Mathf.Approximately(scale, 1.0f)) return matrix;
            return matrix * Matrix4x4.Scale(Vector3.one * scale);
        }

        /// <summary>
        /// Conservative sphere test for one tree against the current camera
        /// planes. A 10 m sphere around the crown covers the tallest scaled
        /// tree without popping any visible canopy.
        /// </summary>
        private static bool IsTreeInFrustum(Vector3 basePosition)
        {
            Vector3 center = basePosition + Vector3.up * 9.0f;
            const float radius = 10.0f;

            for (int p = 0; p < CameraPlanes.Length; p++)
            {
                if (CameraPlanes[p].GetDistanceToPoint(center) < -radius) return false;
            }

            return true;
        }

        private void DrawInstanced(Mesh mesh, Material material, Material foliageMaterial, Matrix4x4[] matrices, int count, ShadowCastingMode castMode)
        {
            if (mesh == null || material == null || matrices == null || count <= 0) return;

            Graphics.DrawMeshInstanced(
                mesh,
                0,
                material,
                matrices,
                count,
                null,
                castMode,
                receiveShadows
            );

            if (mesh.subMeshCount > 1 && foliageMaterial != null)
            {
                // Foliage cutout submesh skips shadow casting for massive mobile/GPU FPS savings
                Graphics.DrawMeshInstanced(
                    mesh,
                    1,
                    foliageMaterial,
                    matrices,
                    count,
                    null,
                    ShadowCastingMode.Off,
                    receiveShadows
                );
            }
        }

        private void OnRenderObject()
        {
            if (Application.isPlaying) return;
            Camera cam = Camera.current;
            if (cam == null) return;
            if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;
            RenderInstancedTrees(cam);
        }

        public void ChopTree(int instanceIndex, Matrix4x4 treeWorldMatrix, Vector3 playerPos)
        {
            if (instanceIndex < 0 || instanceIndex >= totalTrees) return;
            if (treeFelled == null || treeFelled[instanceIndex]) return;

            treeFelled[instanceIndex] = true;
            activeTargets.Remove(instanceIndex);
            hasRenderSnapshot = false;

            Vector3 origin = treeWorldMatrix.GetColumn(3);
            Vector3 treeScale = treeMatrices[instanceIndex].lossyScale;
            treeMatrices[instanceIndex] = Matrix4x4.TRS(origin, Quaternion.identity, Vector3.zero);

            if (fallingTreePrefab != null && Application.isPlaying)
            {
                Quaternion rot = treeWorldMatrix.rotation;
                GameObject ft = Instantiate(fallingTreePrefab, origin, rot);
                ft.transform.localScale = treeScale;

                Vector3 fallDirection = origin - playerPos;
                fallDirection.y = 0f;
                if (fallDirection.sqrMagnitude < 0.01f) fallDirection = rot * Vector3.forward;

                var choppable = ft.GetComponent<ChoppableTree>();
                if (choppable != null)
                {
                    choppable.BeginFall(fallDirection.normalized);
                }
            }

            Debug.Log($"[MultiMeshForestChunk] Tree #{instanceIndex} in {name} chopped down.");
        }

        public Matrix4x4 GetTreeTransform(int index)
        {
            if (index >= 0 && index < totalTrees) return treeMatrices[index];
            return Matrix4x4.identity;
        }

        public bool IsTreeFelled(int index)
        {
            if (index >= 0 && index < totalTrees && treeFelled != null) return treeFelled[index];
            return false;
        }
    }
}
