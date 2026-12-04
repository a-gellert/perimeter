using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Perimeter.Environment;

namespace Perimeter.Editor
{
    /// <summary>
    /// Turns the processed Craftpix animal FBX files into WildlifeAnimal
    /// prefabs. The pack has no animation clips, so the meshes are static and
    /// reuse the existing wander/flee/charge behaviour and procedural bob.
    ///
    /// Menu: Perimeter/World/Build Craftpix Wildlife Prefabs
    /// </summary>
    public static class CraftpixWildlifeSetup
    {
        private const string ModelDir = "Assets/Art/Models/AnimalsCraftpix";
        private const string PrefabDir = "Assets/Prefabs/Wildlife/Craftpix";
        private const string MaterialPath = "Assets/Art/Materials/M_Wildlife_Apocalypse.mat";

        private struct Species
        {
            public string Name;
            public string Model;
            public WildlifeKind Kind;
            public float ColliderRadius;
            public float ColliderHeight;
            public float AgentRadius;
            public float AgentHeight;
            public float WanderSpeed;
            public float FleeSpeed;
            public float DetectionRadius;
            public float BobAmplitude;
            public float AttackChance;
            public float AttackSpeed;
            public float AttackDamage;
        }

        [MenuItem("Perimeter/World/Build Craftpix Wildlife Prefabs", false, 32)]
        public static void Build()
        {
            EnsureFolder("Assets/Prefabs/Wildlife");
            EnsureFolder(PrefabDir);
            Material material = EnsureMaterial();

            var species = new[]
            {
                new Species
                {
                    Name = "Wolf", Model = "wild_wolf", Kind = WildlifeKind.Wolf,
                    ColliderRadius = 0.34f, ColliderHeight = 0.92f,
                    AgentRadius = 0.35f, AgentHeight = 0.88f,
                    WanderSpeed = 1.7f, FleeSpeed = 6.6f, DetectionRadius = 20f,
                    BobAmplitude = 0.035f, AttackChance = 0.65f,
                    AttackSpeed = 7.0f, AttackDamage = 18f
                },
                new Species
                {
                    Name = "Fox", Model = "wild_fox", Kind = WildlifeKind.Fox,
                    ColliderRadius = 0.22f, ColliderHeight = 0.52f,
                    AgentRadius = 0.22f, AgentHeight = 0.48f,
                    WanderSpeed = 1.5f, FleeSpeed = 6.2f, DetectionRadius = 16f,
                    BobAmplitude = 0.025f, AttackChance = 0f,
                    AttackSpeed = 5f, AttackDamage = 0f
                },
                new Species
                {
                    Name = "Bear", Model = "wild_bear", Kind = WildlifeKind.Bear,
                    ColliderRadius = 0.62f, ColliderHeight = 1.24f,
                    AgentRadius = 0.62f, AgentHeight = 1.15f,
                    WanderSpeed = 1.3f, FleeSpeed = 3.2f, DetectionRadius = 18f,
                    BobAmplitude = 0.045f, AttackChance = 0.80f,
                    AttackSpeed = 5.6f, AttackDamage = 38f
                },
                new Species
                {
                    Name = "Owl", Model = "wild_owl", Kind = WildlifeKind.Owl,
                    ColliderRadius = 0.38f, ColliderHeight = 0.70f,
                    AgentRadius = 0.30f, AgentHeight = 0.60f,
                    WanderSpeed = 0.9f, FleeSpeed = 3.8f, DetectionRadius = 12f,
                    BobAmplitude = 0.02f, AttackChance = 0f,
                    AttackSpeed = 4f, AttackDamage = 0f
                },
                new Species
                {
                    Name = "Hedgehog", Model = "wild_hedgehog", Kind = WildlifeKind.Hedgehog,
                    ColliderRadius = 0.16f, ColliderHeight = 0.26f,
                    AgentRadius = 0.13f, AgentHeight = 0.22f,
                    WanderSpeed = 0.7f, FleeSpeed = 2.6f, DetectionRadius = 6f,
                    BobAmplitude = 0.012f, AttackChance = 0f,
                    AttackSpeed = 2f, AttackDamage = 0f
                },
            };

            foreach (Species s in species)
            {
                BuildPrefab(s, material);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CraftpixWildlifeSetup] Wildlife prefabs rebuilt.");
        }

        [MenuItem("Perimeter/World/Add Craftpix Wildlife to Manager", false, 33)]
        public static void WireIntoManager()
        {
            WildlifeManager manager = Object.FindFirstObjectByType<WildlifeManager>(FindObjectsInactive.Include);
            if (manager == null)
            {
                Debug.LogWarning("[CraftpixWildlifeSetup] No WildlifeManager in the open scene.");
                return;
            }
            var so = new SerializedObject(manager);
            Assign(so, "wolfPrefab", "Wolf");
            Assign(so, "foxPrefab", "Fox");
            Assign(so, "bearPrefab", "Bear");
            Assign(so, "owlPrefab", "Owl");
            Assign(so, "hedgehogPrefab", "Hedgehog");
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(manager);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            Debug.Log("[CraftpixWildlifeSetup] Craftpix species wired into the scene WildlifeManager.");
        }

        private static void Assign(SerializedObject so, string property, string prefabName)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                PrefabDir + "/" + prefabName + ".prefab");
            if (prefab == null) return;
            so.FindProperty(property).objectReferenceValue = prefab;
        }

        private static void BuildPrefab(Species species, Material material)
        {
            string modelPath = ModelDir + "/" + species.Model + ".fbx";
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (source == null)
            {
                Debug.LogError("[CraftpixWildlifeSetup] Missing model: " + modelPath);
                return;
            }
            MeshFilter sourceFilter = source.GetComponentInChildren<MeshFilter>(true);
            if (sourceFilter == null)
            {
                Debug.LogError("[CraftpixWildlifeSetup] No mesh in " + modelPath);
                return;
            }

            var root = new GameObject(species.Name);
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            visual.transform.localRotation = source.transform.localRotation;
            visual.transform.localScale = source.transform.localScale;

            var filter = visual.AddComponent<MeshFilter>();
            filter.sharedMesh = sourceFilter.sharedMesh;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;

            var collider = root.AddComponent<CapsuleCollider>();
            collider.radius = species.ColliderRadius;
            collider.height = Mathf.Max(species.ColliderHeight, species.ColliderRadius * 2f);
            collider.center = Vector3.up * (collider.height * 0.5f);
            collider.isTrigger = true;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = species.AgentRadius;
            agent.height = species.AgentHeight;
            agent.baseOffset = 0f;
            agent.speed = species.WanderSpeed;
            agent.angularSpeed = 300f;
            agent.acceleration = 12f;
            agent.stoppingDistance = 0.15f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;

            var animal = root.AddComponent<WildlifeAnimal>();
            var so = new SerializedObject(animal);
            so.FindProperty("kind").enumValueIndex = (int)species.Kind;
            so.FindProperty("arboreal").boolValue = false;
            so.FindProperty("visual").objectReferenceValue = visual.transform;
            so.FindProperty("wanderSpeed").floatValue = species.WanderSpeed;
            so.FindProperty("fleeSpeed").floatValue = species.FleeSpeed;
            so.FindProperty("detectionRadius").floatValue = species.DetectionRadius;
            so.FindProperty("bobAmplitude").floatValue = species.BobAmplitude;
            so.FindProperty("attackChance").floatValue = species.AttackChance;
            so.FindProperty("attackSpeed").floatValue = species.AttackSpeed;
            so.FindProperty("attackDamage").floatValue = species.AttackDamage;
            so.ApplyModifiedPropertiesWithoutUndo();

            string prefabPath = PrefabDir + "/" + species.Name + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            Debug.Log("[CraftpixWildlifeSetup] Built " + prefabPath);
        }

        private static Material EnsureMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null) return material;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            material = new Material(shader) { name = "M_Wildlife_Apocalypse" };
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/Art/Textures/T_Wildlife_Apocalypse.png");
            material.SetTexture("_BaseMap", tex);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.08f);
            material.enableInstancing = true;
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder)?.Replace('\\', '/');
            string name = System.IO.Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
