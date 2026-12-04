using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Perimeter.Environment;

namespace Perimeter.Editor
{
    /// <summary>
    /// Maintenance and measurement helpers for the chunked MultiMesh forest.
    /// The bounds fix is important for scenes baked before the chunk-centre
    /// formula was corrected.
    /// </summary>
    public static class PerimeterForestDiagnostics
    {
        private const float MapHalf = 500.0f;
        private const float ChunkSize = 100.0f;

        [MenuItem("Perimeter/Forest/Fix Chunk Bounds", false, 40)]
        public static void FixChunkBounds()
        {
            MultiMeshForestChunk[] chunks = Object.FindObjectsByType<MultiMeshForestChunk>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            int fixedCount = 0;
            foreach (MultiMeshForestChunk chunk in chunks)
            {
                if (chunk == null) continue;
                chunk.RefreshBounds();
                EditorUtility.SetDirty(chunk);
                fixedCount++;
            }

            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[PerimeterForestDiagnostics] Recalculated bounds for {fixedCount} forest chunks.");
        }

        [MenuItem("Perimeter/Forest/Apply LOD Tuning", false, 41)]
        public static void ApplyLodTuning()
        {
            MultiMeshForestChunk[] chunks = Object.FindObjectsByType<MultiMeshForestChunk>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            int green = 0;
            int spore = 0;
            foreach (MultiMeshForestChunk chunk in chunks)
            {
                if (chunk == null) continue;

                SerializedObject so = new SerializedObject(chunk);
                SerializedProperty nearMesh = so.FindProperty("lodConfig.nearPineMesh");
                bool isSpore = chunk.name.IndexOf("spore", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                               (nearMesh != null && nearMesh.objectReferenceValue != null &&
                                nearMesh.objectReferenceValue.name.IndexOf("DeadTree", System.StringComparison.OrdinalIgnoreCase) >= 0);

                so.FindProperty("lodConfig.nearDistance").floatValue = isSpore ? 130.0f : 120.0f;
                so.FindProperty("lodConfig.nearHysteresis").floatValue = 10.0f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(chunk);

                if (isSpore) spore++; else green++;
            }

            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[PerimeterForestDiagnostics] LOD tuned: {green} green chunks at 120 m, {spore} spore chunks at 130 m, hysteresis 10 m.");
        }

        [MenuItem("Perimeter/Forest/Log LOD Stats", false, 42)]
        public static void LogLodStats()
        {
            MultiMeshForestChunk[] chunks = Object.FindObjectsByType<MultiMeshForestChunk>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            Vector3 samplePosition = new Vector3(395f, 8f, 100f);
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) samplePosition = player.transform.position;

            FieldInfo matricesField = typeof(MultiMeshForestChunk).GetField(
                "treeMatrices", BindingFlags.NonPublic | BindingFlags.Instance);
            FieldInfo lodField = typeof(MultiMeshForestChunk).GetField(
                "lodConfig", BindingFlags.NonPublic | BindingFlags.Instance);

            int chunksInRange = 0;
            int totalTrees = 0;
            int nearTrees = 0;
            int farTrees = 0;
            int drawCalls = 0;

            long currentVerts = 0;
            long currentTris = 0;
            long allNearVerts = 0;
            long allNearTris = 0;
            long allFarVerts = 0;
            long allFarTris = 0;
            Mesh sampleNearMesh = null;
            Mesh sampleFarMesh = null;

            foreach (MultiMeshForestChunk chunk in chunks)
            {
                if (chunk == null) continue;
                if (Vector3.Distance(chunk.ChunkCenter, samplePosition) > 240f) continue;

                chunksInRange++;

                Matrix4x4[] matrices = matricesField?.GetValue(chunk) as Matrix4x4[];
                ForestChunkLodConfig lod = lodField?.GetValue(chunk) as ForestChunkLodConfig;
                if (matrices == null || lod == null) continue;

                bool chunkHasNear = lod.nearPineMesh != null && lod.nearDistance > 0.0f;
                bool chunkHasFar = lod.farPineMesh != null;
                if (sampleNearMesh == null && lod.nearPineMesh != null) sampleNearMesh = lod.nearPineMesh;
                if (sampleFarMesh == null && lod.farPineMesh != null) sampleFarMesh = lod.farPineMesh;
                int nearCount = 0;
                int farCount = 0;

                foreach (Matrix4x4 matrix in matrices)
                {
                    Vector3 position = matrix.GetColumn(3);
                    bool near = chunkHasNear &&
                                Vector3.Distance(position, samplePosition) <= lod.nearDistance;

                    if (near)
                    {
                        nearCount++;
                    }
                    else
                    {
                        farCount++;
                    }

                    Mesh nearMesh = lod.nearPineMesh;
                    Mesh farMesh = lod.farPineMesh;
                    if (near && nearMesh != null)
                    {
                        currentVerts += nearMesh.vertexCount;
                        currentTris += nearMesh.triangles.Length / 3;
                    }
                    else if (!near && farMesh != null)
                    {
                        currentVerts += farMesh.vertexCount;
                        currentTris += farMesh.triangles.Length / 3;
                    }

                    if (nearMesh != null)
                    {
                        allNearVerts += nearMesh.vertexCount;
                        allNearTris += nearMesh.triangles.Length / 3;
                    }
                    if (farMesh != null)
                    {
                        allFarVerts += farMesh.vertexCount;
                        allFarTris += farMesh.triangles.Length / 3;
                    }
                }

                nearTrees += nearCount;
                farTrees += farCount;
                totalTrees += matrices.Length;

                if (nearCount > 0) drawCalls += 2; // pine + spruce near batches
                if (farCount > 0) drawCalls += 2;  // pine + spruce far batches
                if (nearCount > 0 && lod.nearExtraMesh != null) drawCalls++;
            }

            float savedVerts = allNearVerts > 0
                ? 100f * (1f - (float)currentVerts / allNearVerts)
                : 0f;
            float savedTris = allNearTris > 0
                ? 100f * (1f - (float)currentTris / allNearTris)
                : 0f;

            Debug.Log(
                "[PerimeterForestDiagnostics] LOD STATS\n" +
                $"  sample={samplePosition:F0}, chunks within 240 m={chunksInRange}, trees={totalTrees}\n" +
                $"  current split: near={nearTrees}, far={farTrees}, draw batches≈{drawCalls}\n" +
                $"  current geometry: {currentVerts:N0} verts / {currentTris:N0} tris\n" +
                $"  if every tree used near mesh: {allNearVerts:N0} verts / {allNearTris:N0} tris\n" +
                $"  if every tree used far mesh:  {allFarVerts:N0} verts / {allFarTris:N0} tris\n" +
                $"  LOD savings vs all-near: {savedVerts:F1}% verts / {savedTris:F1}% tris\n" +
                $"  per-tree near: {(sampleNearMesh != null ? sampleNearMesh.vertexCount + " verts / " + (sampleNearMesh.triangles.Length / 3) + " tris" : "-")}, " +
                $"far: {(sampleFarMesh != null ? sampleFarMesh.vertexCount + " verts / " + (sampleFarMesh.triangles.Length / 3) + " tris" : "-")}");
        }
    }
}
