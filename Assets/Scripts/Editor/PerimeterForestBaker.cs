using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Perimeter.Environment;

namespace Perimeter.Editor
{
    public static class PerimeterForestBaker
    {
        [MenuItem("Perimeter/Bake MultiMesh Forest")]
        public static void BakeForestInScene()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");

            // 1. Find or create MultiMeshForestManager in scene
            var forestObj = GameObject.Find("ChoppableForest");
            if (forestObj == null)
            {
                forestObj = new GameObject("ChoppableForest");
                var env = GameObject.Find("Environment");
                if (env != null) forestObj.transform.SetParent(env.transform, false);
            }

            var manager = forestObj.GetComponent<MultiMeshForestManager>();
            if (manager == null) manager = forestObj.AddComponent<MultiMeshForestManager>();

            // 2. Load assets
            HighCanopyTreeGenerator.EnsureAssets();
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Art/Models/Landscape/pine_high_canopy.asset");
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_LowPolyPine.mat");
            var ftPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ChoppablePineTree.prefab");
            var terrain = GameObject.Find("Terrain_Sculpt");
            var terrainCol = terrain != null ? terrain.GetComponent<Collider>() : null;

            // Ensure instancing enabled
            if (mat != null && !mat.enableInstancing)
            {
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
            }

            // Set private fields via reflection
            var t = typeof(MultiMeshForestManager);
            var fMesh = t.GetField("treeMesh", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var fMat = t.GetField("treeMaterial", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var fPrefab = t.GetField("fallingTreePrefab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var fCol = t.GetField("terrainCollider", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            if (fMesh != null) fMesh.SetValue(manager, mesh);
            if (fMat != null) fMat.SetValue(manager, mat);
            if (fPrefab != null) fPrefab.SetValue(manager, ftPrefab);
            if (fCol != null) fCol.SetValue(manager, terrainCol);

            // 3. Generate 10x10 Chunk Forest
            manager.GenerateForest();

            Debug.Log($"[PerimeterForestBaker] Forest baked successfully! Chunks: {manager.TotalForestChunks}, Trees: {manager.TotalForestTrees}");

            // 4. Mark scene dirty and save
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        public static void BakeHeadless()
        {
            BakeForestInScene();
        }
    }
}
