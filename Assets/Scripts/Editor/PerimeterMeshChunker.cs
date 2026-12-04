using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Perimeter.Editor
{
    /// <summary>
    /// Splits the single map-wide meadow meshes into spatial chunks so the
    /// camera can cull the parts that are out of view. The geometry, materials
    /// and colours are preserved exactly - only the renderer granularity changes.
    /// </summary>
    public static class PerimeterMeshChunker
    {
        private const string ChunkFolder = "Assets/Art/Models/Landscape/MeadowChunks";

        [MenuItem("Perimeter/World/Split Meadow Vegetation", false, 32)]
        public static void SplitMeadowVegetation()
        {
            int split = 0;
            split += SplitByName("MeadowFlowers", 200.0f, "meadow_flowers");
            split += SplitByName("MeadowBushes", 200.0f, "meadow_bushes");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            Debug.Log($"[PerimeterMeshChunker] Split {split} meadow mesh(es) into culling chunks.");
        }

        private static int SplitByName(string objectName, float cellSize, string assetPrefix)
        {
            GameObject source = GameObject.Find(objectName);
            if (source == null) return 0;

            SplitRenderer(source, cellSize, assetPrefix);
            return 1;
        }

        /// <summary>
        /// Replaces one large mesh renderer with spatial tile renderers. Used by
        /// the landscape builder and by the editor menu above.
        /// </summary>
        public static void SplitRenderer(GameObject source, float cellSize, string assetPrefix)
        {
            if (source == null || cellSize <= 0f) return;

            MeshFilter sourceFilter = source.GetComponent<MeshFilter>();
            MeshRenderer sourceRenderer = source.GetComponent<MeshRenderer>();
            if (sourceFilter == null || sourceFilter.sharedMesh == null || sourceRenderer == null) return;

            Mesh sourceMesh = sourceFilter.sharedMesh;
            Vector3[] vertices = sourceMesh.vertices;
            Vector3[] normals = sourceMesh.normals;
            Color[] colors = sourceMesh.colors;
            Vector2[] uvs = sourceMesh.uv;
            int[] triangles = sourceMesh.triangles;

            var groups = new Dictionary<long, List<int>>();

            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 center = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f;
                int cx = Mathf.FloorToInt((center.x + 600.0f) / cellSize);
                int cz = Mathf.FloorToInt((center.z + 600.0f) / cellSize);
                long key = ((long)cx << 32) ^ (uint)cz;

                if (!groups.TryGetValue(key, out List<int> list))
                {
                    list = new List<int>();
                    groups[key] = list;
                }

                list.Add(triangles[i]);
                list.Add(triangles[i + 1]);
                list.Add(triangles[i + 2]);
            }

            EnsureFolder(ChunkFolder);
            Transform parent = source.transform.parent;
            string sourceName = source.name;

            foreach (KeyValuePair<long, List<int>> group in groups)
            {
                List<int> data = group.Value;
                int cx = (int)(group.Key >> 32);
                int cz = (int)(group.Key & 0xFFFFFFFFL);

                var remap = new Dictionary<int, int>();
                var newVertices = new List<Vector3>();
                var newNormals = new List<Vector3>();
                var newColors = new List<Color>();
                var newUvs = new List<Vector2>();
                var newTriangles = new List<int>();

                for (int i = 0; i < data.Count; i++)
                {
                    int oldIndex = data[i];
                    if (!remap.TryGetValue(oldIndex, out int newIndex))
                    {
                        newIndex = newVertices.Count;
                        remap[oldIndex] = newIndex;
                        newVertices.Add(vertices[oldIndex]);
                        if (normals != null && normals.Length == vertices.Length) newNormals.Add(normals[oldIndex]);
                        if (colors != null && colors.Length == vertices.Length) newColors.Add(colors[oldIndex]);
                        if (uvs != null && uvs.Length == vertices.Length) newUvs.Add(uvs[oldIndex]);
                    }

                    newTriangles.Add(newIndex);
                }

                if (newTriangles.Count == 0) continue;

                Mesh tileMesh = new Mesh { name = $"{assetPrefix}_chunk_{cx}_{cz}" };
                tileMesh.SetVertices(newVertices);
                if (newNormals.Count == newVertices.Count) tileMesh.SetNormals(newNormals);
                if (newColors.Count == newVertices.Count) tileMesh.SetColors(newColors);
                if (newUvs.Count == newVertices.Count) tileMesh.SetUVs(0, newUvs);
                tileMesh.SetTriangles(newTriangles, 0);
                tileMesh.RecalculateBounds();

                string assetPath = $"{ChunkFolder}/{assetPrefix}_chunk_{cx}_{cz}.asset";
                Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                if (existing != null)
                {
                    existing.Clear();
                    EditorUtility.CopySerialized(tileMesh, existing);
                    tileMesh = existing;
                }
                else
                {
                    AssetDatabase.CreateAsset(tileMesh, assetPath);
                }

                string chunkName = $"{sourceName}_Chunk_{cx}_{cz}";
                var chunkObject = new GameObject(chunkName);
                chunkObject.transform.SetParent(parent, false);
                chunkObject.transform.localPosition = Vector3.zero;
                chunkObject.transform.localRotation = Quaternion.identity;
                chunkObject.transform.localScale = Vector3.one;

                chunkObject.AddComponent<MeshFilter>().sharedMesh = tileMesh;
                MeshRenderer chunkRenderer = chunkObject.AddComponent<MeshRenderer>();
                chunkRenderer.sharedMaterial = sourceRenderer.sharedMaterial;
                chunkRenderer.shadowCastingMode = sourceRenderer.shadowCastingMode;
                chunkRenderer.receiveShadows = sourceRenderer.receiveShadows;
            }

            Object.DestroyImmediate(source);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = System.IO.Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
