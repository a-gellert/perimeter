using System;
using System.Linq;
using Perimeter.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perimeter.Editor
{
    public static partial class TaigaGameplayKit
    {
        [MenuItem("Perimeter/Landscape/Apply Door and Gate Fit")]
        public static void ApplyOutpostFit()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Main.unity" || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved Main scene in Edit Mode before fitting the doors and gate.");

            foreach (string path in new[] { CabinPrefab, HutPrefab, WorkshopPrefab })
            {
                UpdatePrefab(path, house =>
                {
                    Transform door = house.transform.Find("Hinged Door");
                    var box = door.GetComponent<BoxCollider>();
                    float front = house.transform.Find("House Collision/Front 1").GetComponent<BoxCollider>().center.z;
                    Vector3 position = door.localPosition;
                    position.z = front + 0.13f;
                    door.localPosition = position;
                    FitDoorSwing(door, box.size.x, box.size.y);
                });
            }

            ApplyGateCanopy();
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unity could not save the door and gate fit.");
            Debug.Log("[Taiga outpost] Saved the adjusted doors and gabled gate in Main.");
        }

        private static void FitDoorSwing(Transform door, float width, float height)
        {
            var box = GetOrAdd<BoxCollider>(door.gameObject);
            box.center = new Vector3(-width / 2f, height / 2f, 0.033f);
            box.size = new Vector3(width, height, 0.144f);
            var interaction = new SerializedObject(GetOrAdd<HingedDoor>(door.gameObject));
            interaction.FindProperty("openAngle").floatValue = 95f;
            interaction.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ApplyGateCanopy()
        {
            const string models = Art + "Models/";
            const string meshPath = models + "G3_Gate_Gabled.asset";
            GameObject gate = GameObject.Find("Gothic3_Outpost/Gate_Gothic");
            if (gate == null) throw new InvalidOperationException("Cannot find Gate_Gothic in the outpost.");

            var original = Load<GameObject>(models + "G3_Gate.fbx").GetComponentInChildren<MeshFilter>();
            var source = Load<GameObject>(models + "G3_Gate_Gabled.fbx").GetComponentInChildren<MeshFilter>();
            Mesh corrected = UnityEngine.Object.Instantiate(source.sharedMesh);
            corrected.name = "G3_Gate_Gabled";

            // Normalize the FBX unit scale to the original gate's local coordinates
            // so the gable, banner, and existing gate collision keep their placement.
            Matrix4x4 conversion = original.transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
            Vector3[] vertices = corrected.vertices;
            Vector3[] normals = corrected.normals;
            Vector4[] tangents = corrected.tangents;
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = conversion.MultiplyPoint3x4(vertices[i]);
                normals[i] = conversion.MultiplyVector(normals[i]).normalized;
                if (tangents.Length == 0) continue;
                Vector3 tangent = conversion.MultiplyVector(tangents[i]).normalized;
                tangents[i] = new Vector4(tangent.x, tangent.y, tangent.z, tangents[i].w);
            }
            corrected.vertices = vertices;
            corrected.normals = normals;
            if (tangents.Length != 0) corrected.tangents = tangents;
            corrected.RecalculateBounds();

            var materialSlots = source.GetComponent<MeshRenderer>().sharedMaterials
                .Select(mat => Load<Material>(Art + "Materials/M_" + mat.name + ".mat")).ToArray();
            Mesh stored = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (stored == null)
            {
                AssetDatabase.CreateAsset(corrected, meshPath);
                stored = corrected;
            }
            else
            {
                EditorUtility.CopySerialized(corrected, stored);
                UnityEngine.Object.DestroyImmediate(corrected);
                EditorUtility.SetDirty(stored);
            }

            var filter = gate.GetComponent<MeshFilter>();
            var renderer = gate.GetComponent<MeshRenderer>();
            filter.sharedMesh = stored;
            renderer.sharedMaterials = materialSlots;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
    }
}
