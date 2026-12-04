using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Perimeter.Environment;

namespace Perimeter.Editor
{
    /// <summary>
    /// Imports the Blender wildlife FBX files and turns them into ready-to-use
    /// prefabs with a flat vertex-colour material, a trigger collider, a
    /// NavMeshAgent and the WildlifeAnimal behaviour.
    /// </summary>
    public static class WildlifeSetup
    {
        private const string ModelFolder = "Assets/Art/Models/Animals";
        private const string PrefabFolder = "Assets/Prefabs/Wildlife";
        private const string MaterialPath = "Assets/Art/Materials/M_Wildlife.mat";

        private struct Species
        {
            public string Name;
            public string Model;
            public WildlifeKind Kind;
            public bool Arboreal;
            public float ColliderRadius;
            public float ColliderHeight;
            public float AgentRadius;
            public float AgentHeight;
            public float WanderSpeed;
            public float FleeSpeed;
            public float DetectionRadius;
            public float BobAmplitude;
        }

        [MenuItem("Perimeter/World/Build Wildlife Prefabs", false, 31)]
        public static void Build()
        {
            EnsureFolder("Assets/Art");
            EnsureFolder("Assets/Art/Models");
            EnsureFolder(ModelFolder);
            EnsureFolder("Assets/Prefabs");
            EnsureFolder(PrefabFolder);

            Material material = EnsureMaterial();

            var species = new[]
            {
                new Species
                {
                    Name = "Rabbit", Model = "rabbit", Kind = WildlifeKind.Rabbit, Arboreal = false,
                    ColliderRadius = 0.19f, ColliderHeight = 0.44f,
                    AgentRadius = 0.20f, AgentHeight = 0.42f,
                    WanderSpeed = 1.0f, FleeSpeed = 4.8f, DetectionRadius = 10f, BobAmplitude = 0.035f
                },
                new Species
                {
                    Name = "Squirrel", Model = "squirrel", Kind = WildlifeKind.Squirrel, Arboreal = true,
                    ColliderRadius = 0.12f, ColliderHeight = 0.32f,
                    AgentRadius = 0.12f, AgentHeight = 0.30f,
                    WanderSpeed = 0.8f, FleeSpeed = 3.5f, DetectionRadius = 8f, BobAmplitude = 0.02f
                },
                new Species
                {
                    Name = "Deer", Model = "deer", Kind = WildlifeKind.Deer, Arboreal = false,
                    ColliderRadius = 0.34f, ColliderHeight = 1.45f,
                    AgentRadius = 0.35f, AgentHeight = 1.40f,
                    WanderSpeed = 1.3f, FleeSpeed = 6.2f, DetectionRadius = 17f, BobAmplitude = 0.07f
                },
                new Species
                {
                    Name = "Boar", Model = "boar", Kind = WildlifeKind.Boar, Arboreal = false,
                    ColliderRadius = 0.32f, ColliderHeight = 0.78f,
                    AgentRadius = 0.34f, AgentHeight = 0.75f,
                    WanderSpeed = 1.1f, FleeSpeed = 4.4f, DetectionRadius = 11f, BobAmplitude = 0.045f
                }
            };

            foreach (Species s in species)
            {
                BuildPrefab(s, material);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WildlifeSetup] Wildlife prefabs rebuilt.");
        }

        private static Material EnsureMaterial()
        {
            Shader shader = Shader.Find("Custom/VertexColorLit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");

            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "M_Wildlife" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.shader = shader;
            material.SetColor("_Color", Color.white);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.08f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void BuildPrefab(Species species, Material material)
        {
            string modelPath = ModelFolder + "/" + species.Model + ".fbx";
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (source == null)
            {
                Debug.LogError("[WildlifeSetup] Missing animal model: " + modelPath);
                return;
            }

            MeshFilter sourceFilter = source.GetComponentInChildren<MeshFilter>(true);
            if (sourceFilter == null)
            {
                Debug.LogError("[WildlifeSetup] No mesh in " + modelPath);
                return;
            }

            var root = new GameObject(species.Name);
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            // The FBX root carries the Blender Z-up -> Unity Y-up correction.
            visual.transform.localRotation = source.transform.localRotation;
            visual.transform.localScale = source.transform.localScale;

            var filter = visual.AddComponent<MeshFilter>();
            filter.sharedMesh = BuildLinearColorMesh(species, sourceFilter.sharedMesh);

            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;

            var animal = root.AddComponent<WildlifeAnimal>();
            var collider = root.AddComponent<CapsuleCollider>();
            collider.radius = species.ColliderRadius;
            collider.height = Mathf.Max(species.ColliderHeight, species.ColliderRadius * 2f);
            collider.center = Vector3.up * (collider.height * 0.5f);
            collider.isTrigger = true;

            var agent = root.GetComponent<NavMeshAgent>();
            if (agent == null) agent = root.AddComponent<NavMeshAgent>();
            agent.radius = species.AgentRadius;
            agent.height = species.AgentHeight;
            agent.baseOffset = 0f;
            agent.speed = species.WanderSpeed;
            agent.angularSpeed = 300f;
            agent.acceleration = 12f;
            agent.stoppingDistance = 0.15f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.enabled = !species.Arboreal;

            var so = new SerializedObject(animal);
            so.FindProperty("kind").enumValueIndex = (int)species.Kind;
            so.FindProperty("arboreal").boolValue = species.Arboreal;
            so.FindProperty("visual").objectReferenceValue = visual.transform;
            so.FindProperty("wanderSpeed").floatValue = species.WanderSpeed;
            so.FindProperty("fleeSpeed").floatValue = species.FleeSpeed;
            so.FindProperty("detectionRadius").floatValue = species.DetectionRadius;
            so.FindProperty("bobAmplitude").floatValue = species.BobAmplitude;
            so.FindProperty("attackChance").floatValue = 0.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            string prefabPath = PrefabFolder + "/" + species.Name + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
        }

        private static Mesh BuildLinearColorMesh(Species species, Mesh sourceMesh)
        {
            if (sourceMesh == null) return null;

            // Blender exports vertex colours through FBX as sRGB, but the
            // project's VertexColorLit shader expects linear vertex colours
            // (the same convention the procedural trees/rocks use). Convert
            // once and cache the result as a mesh asset.
            string meshPath = ModelFolder + "/" + species.Model + "_colored.asset";
            Mesh mesh = Object.Instantiate(sourceMesh);
            mesh.name = sourceMesh.name + "_Colored";

            Color[] colors = mesh.colors;
            if (colors != null && colors.Length > 0)
            {
                for (int i = 0; i < colors.Length; i++)
                {
                    Color c = colors[i];
                    colors[i] = new Color(
                        Mathf.GammaToLinearSpace(Mathf.Clamp01(c.r)),
                        Mathf.GammaToLinearSpace(Mathf.Clamp01(c.g)),
                        Mathf.GammaToLinearSpace(Mathf.Clamp01(c.b)),
                        c.a);
                }
                mesh.colors = colors;
            }

            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null)
            {
                existing.Clear();
                AssetDatabase.DeleteAsset(meshPath);
            }
            AssetDatabase.CreateAsset(mesh, meshPath);
            EditorUtility.SetDirty(mesh);
            return mesh;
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
