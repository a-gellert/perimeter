using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Perimeter.Building;
using Perimeter.UI;

namespace Perimeter.Editor
{
    /// <summary>Adds the floating rotate buttons to the currently open Main scene.</summary>
    public static class PerimeterArchitectControlsSetup
    {
        [MenuItem("Perimeter/Setup Architect Rotation Buttons", false, 21)]
        public static void Setup()
        {
            ArchitectUI ui = Object.FindFirstObjectByType<ArchitectUI>();
            if (ui == null)
            {
                Debug.LogError("[PerimeterArchitectControlsSetup] ArchitectUI not found in the open scene.");
                return;
            }

            ArchitectBuilder builder = Object.FindFirstObjectByType<ArchitectBuilder>();
            if (builder == null)
            {
                Debug.LogError("[PerimeterArchitectControlsSetup] ArchitectBuilder not found in the open scene.");
                return;
            }

            Transform tablet = ui.transform.Find("TabletPanel");
            if (tablet == null)
            {
                Debug.LogError("[PerimeterArchitectControlsSetup] TabletPanel not found.");
                return;
            }

            Transform existing = ui.transform.Find("RotationControls");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            Transform existingOnTablet = tablet.Find("RotationControls");
            if (existingOnTablet != null) Object.DestroyImmediate(existingOnTablet.gameObject);

            // Make room for the two compact buttons in the tablet header.
            foreach (string labelName in new[] { "Title", "Subtitle" })
            {
                Transform label = tablet.Find(labelName);
                if (label == null) continue;
                RectTransform rect = (RectTransform)label;
                rect.offsetMax = new Vector2(-180f, rect.offsetMax.y);
            }

            GameObject root = ArchitectUI.CreateRotationControls(tablet, builder,
                out ArchitectRotateButton left, out ArchitectRotateButton right);
            root.SetActive(false);

            SerializedObject serialized = new SerializedObject(ui);
            SerializedProperty rootProperty = serialized.FindProperty("rotateControlsRoot");
            SerializedProperty leftProperty = serialized.FindProperty("rotateLeftButton");
            SerializedProperty rightProperty = serialized.FindProperty("rotateRightButton");
            SerializedProperty textProperty = serialized.FindProperty("controlsText");

            if (rootProperty != null) rootProperty.objectReferenceValue = root;
            if (leftProperty != null) leftProperty.objectReferenceValue = left;
            if (rightProperty != null) rightProperty.objectReferenceValue = right;
            if (textProperty != null && textProperty.objectReferenceValue is UnityEngine.UI.Text text)
            {
                text.text = "ЛКМ — поставить · Q/E или кнопки — поворот · WASD — камера · 1–6 — выбор · ПКМ — выйти";
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ui);
            EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[PerimeterArchitectControlsSetup] Rotation buttons added to the tablet UI.");
        }
    }
}
