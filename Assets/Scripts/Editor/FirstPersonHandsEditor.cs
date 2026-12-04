using UnityEditor;
using UnityEngine;
using Perimeter.Player;

namespace Perimeter.Editor
{
    [CustomEditor(typeof(FirstPersonHands))]
    public class FirstPersonHandsEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox(
                "Позы рук, докрутка кистей и 3D-превью анимаций находятся в отдельном окне: " +
                "Perimeter → First Person Animation Studio (или Hand Pose Editor).",
                MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Открыть Animation Studio"))
                {
                    HandPoseEditorWindow.Open((FirstPersonHands)target);
                }

                if (GUILayout.Button("Сбросить позы"))
                {
                    FirstPersonHands hands = (FirstPersonHands)target;
                    Undo.RecordObject(hands, "Reset First Person Hand Poses");
                    hands.ResetPosesToDefaults();
                    EditorUtility.SetDirty(hands);
                }
            }

            DrawDefaultInspector();
        }
    }
}
