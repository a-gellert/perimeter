using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Perimeter.Environment;

namespace Perimeter.Editor
{
    /// <summary>
    /// Custom Inspector and Menu buttons for regenerating the 10x10 forest chunks
    /// directly onto the user's sculpted and painted Unity Terrain.
    /// </summary>
    [CustomEditor(typeof(MultiMeshForestManager))]
    public class MultiMeshForestManagerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var manager = (MultiMeshForestManager)target;
            EditorGUILayout.Space(10);
            EditorGUILayout.HelpBox(
                $"Текущий лес: {manager.TotalForestChunks} чанков, {manager.TotalForestTrees} деревьев.\n" +
                "После ручной лепки и покраски террейна (дороги / скалы) нажмите кнопку ниже — деревья распределятся по текущему рельефу и не вырастут на тропах или отвесных скалах.",
                MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.45f, 0.85f, 0.45f);
            if (GUILayout.Button("Generate Forest Chunks (From Terrain)", GUILayout.Height(34)))
            {
                GenerateFromTerrain(manager);
            }

            GUI.backgroundColor = new Color(0.90f, 0.48f, 0.45f);
            if (GUILayout.Button("Clear Forest Chunks", GUILayout.Height(34), GUILayout.Width(150)))
            {
                ClearChunks(manager);
            }
            GUI.backgroundColor = Color.white;
            EditorGUILayout.EndHorizontal();
        }

        [MenuItem("Perimeter/Forest/Generate Forest Chunks (From Current Terrain)", false, 15)]
        public static void MenuGenerateForest()
        {
            var manager = FindAnyObjectByType<MultiMeshForestManager>();
            if (manager == null)
            {
                var forestObj = GameObject.Find("ChoppableForest") ?? new GameObject("ChoppableForest");
                manager = forestObj.AddComponent<MultiMeshForestManager>();
            }
            GenerateFromTerrain(manager);
        }

        [MenuItem("Perimeter/Forest/Clear Forest Chunks", false, 16)]
        public static void MenuClearForest()
        {
            var manager = FindAnyObjectByType<MultiMeshForestManager>();
            if (manager == null) return;
            ClearChunks(manager);
        }

        private static void GenerateFromTerrain(MultiMeshForestManager manager)
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Perimeter", "Выйдите из Play Mode перед перегенерацией леса.", "OK");
                return;
            }

            Undo.RecordObject(manager.gameObject, "Generate Forest Chunks");
            var terrain = Terrain.activeTerrain ?? FindAnyObjectByType<Terrain>();
            if (terrain != null)
            {
                var tc = terrain.GetComponent<Collider>();
                var fCol = typeof(MultiMeshForestManager).GetField("terrainCollider",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (fCol != null && tc != null) fCol.SetValue(manager, tc);
            }

            manager.GenerateForest();
            EditorUtility.SetDirty(manager);
            var scene = EditorSceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(scene.path)) EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void ClearChunks(MultiMeshForestManager manager)
        {
            if (EditorApplication.isPlaying) return;
            Undo.RecordObject(manager.gameObject, "Clear Forest Chunks");
            manager.ClearForest();
            EditorUtility.SetDirty(manager);
            var scene = EditorSceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(scene.path)) EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}
