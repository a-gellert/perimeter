using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Perimeter.AI;
using Perimeter.Player;

namespace Perimeter.Editor
{
    /// <summary>
    /// One-shot content pipeline for the lightweight animated cast:
    ///  - builds AnimatorControllers from the downloaded CC0 clips
    ///  - swaps the static creature meshes for the rigged versions
    ///  - keeps the spore look with small procedural fungus clusters
    ///  - adds the procedural first-person arms to the player prefab
    /// </summary>
    public static class PerimeterAnimationSetup
    {
        private const string ModelRoot = "Assets/Art/AnimatedModels";
        private const string ControllerRoot = "Assets/Art/Animations/Controllers";
        private const string MaterialRoot = "Assets/Art/Materials/Animated";
        private const string SporeClusterPath = "Assets/Art/Models/Props/proc_spore_cluster.asset";
        private const string CharacterMaterialPath = "Assets/Art/Materials/M_ProceduralWeapon.mat";

        private sealed class CharacterConfig
        {
            public string PrefabPath;
            public string ModelPath;
            public string ControllerPath;
            public string CharacterName;
            public float VisualScale;
            public float WalkThreshold;
            public bool HasSitting;
            public bool HasWork;
            public bool HasWave;
            public System.Type DriverType;
            public bool IsZombie;
            public bool IsBeast;
            public float HeadSporeScale;
            public float TorsoSporeScale;
        }

        [MenuItem("Perimeter/Setup Animated Characters", false, 20)]
        public static void Setup()
        {
            EnsureFolders();
            Material sporeMaterial = AssetDatabase.LoadAssetAtPath<Material>(CharacterMaterialPath);
            Mesh sporeMesh = EnsureSporeClusterMesh();
            if (sporeMaterial == null)
            {
                Debug.LogWarning("[PerimeterAnimationSetup] M_ProceduralWeapon.mat not found; spore clusters use a fallback material.");
            }

            var configs = new List<CharacterConfig>
            {
                new CharacterConfig
                {
                    PrefabPath = "Assets/Prefabs/SurvivorNPC.prefab",
                    ModelPath = ModelRoot + "/Survivor_Animated.fbx",
                    ControllerPath = ControllerRoot + "/Survivor.controller",
                    CharacterName = "Survivor",
                    VisualScale = 0.95f,
                    WalkThreshold = 0.98f,
                    HasSitting = true,
                    HasWork = true,
                    HasWave = true,
                    DriverType = typeof(SurvivorAnimationDriver),
                    HeadSporeScale = 0f,
                    TorsoSporeScale = 0f
                },
                new CharacterConfig
                {
                    PrefabPath = "Assets/Prefabs/SleeperMutant.prefab",
                    ModelPath = ModelRoot + "/Sleeper_Animated.fbx",
                    ControllerPath = ControllerRoot + "/Sleeper.controller",
                    CharacterName = "Sleeper",
                    VisualScale = 1.05f,
                    WalkThreshold = 0.42f,
                    DriverType = typeof(MutantAnimationDriver),
                    IsZombie = true,
                    HeadSporeScale = 0.20f,
                    TorsoSporeScale = 0.26f
                },
                new CharacterConfig
                {
                    PrefabPath = "Assets/Prefabs/SkinnerMutant.prefab",
                    ModelPath = ModelRoot + "/Skinner_Animated.fbx",
                    ControllerPath = ControllerRoot + "/Skinner.controller",
                    CharacterName = "Skinner",
                    VisualScale = 1.45f,
                    WalkThreshold = 0.45f,
                    DriverType = typeof(MutantAnimationDriver),
                    IsBeast = true,
                    HeadSporeScale = 0.24f,
                    TorsoSporeScale = 0.34f
                },
                new CharacterConfig
                {
                    PrefabPath = "Assets/Prefabs/GeoTitanBoss.prefab",
                    ModelPath = ModelRoot + "/GeoTitan_Animated.fbx",
                    ControllerPath = ControllerRoot + "/GeoTitan.controller",
                    CharacterName = "GeoTitan",
                    VisualScale = 1.8f,
                    WalkThreshold = 0.45f,
                    DriverType = typeof(MutantAnimationDriver),
                    IsBeast = true,
                    HeadSporeScale = 0.38f,
                    TorsoSporeScale = 0.50f
                }
            };

            foreach (CharacterConfig config in configs)
            {
                Dictionary<string, Material> materials = BuildMaterials(config);
                AnimatorController controller = BuildController(config);
                ModifyCharacterPrefab(config, controller, materials, sporeMesh, sporeMaterial);
            }

            AddFirstPersonHands();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PerimeterAnimationSetup] Animated survivors, mutants, boss and first-person hands are ready.");
        }

        private static void EnsureFolders()
        {
            EnsureFolder("Assets/Art/Animations");
            EnsureFolder("Assets/Art/Animations/Controllers");
            EnsureFolder(MaterialRoot);
            EnsureFolder("Assets/Art/Models/Props");
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static Dictionary<string, Material> BuildMaterials(CharacterConfig config)
        {
            var map = new Dictionary<string, Material>();
            switch (config.CharacterName)
            {
                case "Survivor":
                    AddMaterial(map, "Skin", "M_Anim_Survivor_Skin", new Color(0.60f, 0.44f, 0.31f), 0.18f);
                    AddMaterial(map, "Shirt", "M_Anim_Survivor_Shirt", new Color(0.21f, 0.27f, 0.17f), 0.12f);
                    AddMaterial(map, "Pants", "M_Anim_Survivor_Pants", new Color(0.16f, 0.19f, 0.25f), 0.08f);
                    AddMaterial(map, "Hair", "M_Anim_Survivor_Hair", new Color(0.10f, 0.08f, 0.06f), 0.10f);
                    AddMaterial(map, "Eyes", "M_Anim_Survivor_Eyes", new Color(0.78f, 0.76f, 0.68f), 0.55f);
                    break;

                case "Sleeper":
                    AddMaterial(map, "Skin", "M_Anim_Sleeper_Skin", new Color(0.38f, 0.48f, 0.29f), 0.10f);
                    AddMaterial(map, "Shirt", "M_Anim_Sleeper_Shirt", new Color(0.19f, 0.22f, 0.21f), 0.06f);
                    AddMaterial(map, "Pants", "M_Anim_Sleeper_Pants", new Color(0.14f, 0.13f, 0.12f), 0.04f);
                    AddMaterial(map, "Hair", "M_Anim_Sleeper_Hair", new Color(0.07f, 0.06f, 0.05f), 0.02f);
                    AddMaterial(map, "Socks", "M_Anim_Sleeper_Socks", new Color(0.25f, 0.24f, 0.21f), 0.04f);
                    AddMaterial(map, "Eyes", "M_Anim_Sleeper_Eyes", new Color(0.95f, 0.52f, 0.10f), 0.7f, new Color(0.9f, 0.32f, 0.04f), 2.2f);
                    break;

                case "Skinner":
                    AddMaterial(map, "Main", "M_Anim_Skinner_Main", new Color(0.20f, 0.23f, 0.18f), 0.04f);
                    AddMaterial(map, "Main_Light", "M_Anim_Skinner_Light", new Color(0.34f, 0.37f, 0.30f), 0.04f);
                    AddMaterial(map, "Nose", "M_Anim_Skinner_Nose", new Color(0.05f, 0.05f, 0.04f), 0.02f);
                    AddMaterial(map, "Eyes_Black", "M_Anim_Skinner_Eyes", new Color(0.95f, 0.45f, 0.08f), 0.6f, new Color(0.95f, 0.28f, 0.03f), 2.8f);
                    break;

                case "GeoTitan":
                    AddMaterial(map, "Main", "M_Anim_Titan_Main", new Color(0.17f, 0.20f, 0.16f), 0.04f);
                    AddMaterial(map, "Main_Light", "M_Anim_Titan_Light", new Color(0.29f, 0.32f, 0.26f), 0.04f);
                    AddMaterial(map, "Muzzle", "M_Anim_Titan_Muzzle", new Color(0.10f, 0.08f, 0.06f), 0.03f);
                    AddMaterial(map, "Hooves", "M_Anim_Titan_Hooves", new Color(0.08f, 0.06f, 0.04f), 0.02f);
                    AddMaterial(map, "Horns", "M_Anim_Titan_Horns", new Color(0.60f, 0.51f, 0.31f), 0.18f);
                    AddMaterial(map, "Eye_White", "M_Anim_Titan_EyeWhite", new Color(0.92f, 0.86f, 0.66f), 0.5f);
                    AddMaterial(map, "Eye_Black", "M_Anim_Titan_EyeBlack", new Color(0.95f, 0.38f, 0.05f), 0.7f, new Color(1f, 0.25f, 0.02f), 3.2f);
                    break;
            }

            return map;
        }

        private static void AddMaterial(Dictionary<string, Material> map, string sourceName, string assetName,
            Color baseColor, float smoothness, Color? emission = null, float emissionIntensity = 0f)
        {
            string path = MaterialRoot + "/" + assetName + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                material = new Material(shader) { name = assetName };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", baseColor);
            material.SetColor("_Color", baseColor);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);

            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                material.SetColor("_EmissionColor", emission.Value * emissionIntensity);
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(material);
            map[sourceName] = material;
        }

        private static AnimatorController BuildController(CharacterConfig config)
        {
            Dictionary<string, AnimationClip> clips = LoadClips(config.ModelPath);
            if (!clips.ContainsKey("Idle") || !clips.ContainsKey("Walk"))
            {
                Debug.LogError("[PerimeterAnimationSetup] Missing Idle/Walk clips on " + config.ModelPath);
                return null;
            }

            AnimationClip runClip = config.IsBeast ? FindClip(clips, "Gallop") : FindClip(clips, "Run");
            if (runClip == null) runClip = clips["Walk"];
            AnimationClip attackClip = clashOrNull(clips, "Attack");
            if (attackClip == null) attackClip = clashOrNull(clips, "Punch");
            AnimationClip deathClip = clashOrNull(clips, "Death");
            AnimationClip sittingClip = clashOrNull(clips, "Sitting");
            AnimationClip workClip = clashOrNull(clips, "Punch");
            AnimationClip waveClip = clashOrNull(clips, "Wave");

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(config.ControllerPath) != null)
            {
                AssetDatabase.DeleteAsset(config.ControllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(config.ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            if (config.HasSitting) controller.AddParameter("Sitting", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);
            if (config.HasWork) controller.AddParameter("Work", AnimatorControllerParameterType.Trigger);
            if (config.HasWave) controller.AddParameter("Wave", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            stateMachine.name = "Base";

            BlendTree locomotion = new BlendTree
            {
                name = "Locomotion",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(locomotion, controller);
            locomotion.AddChild(clips["Idle"], 0f);
            locomotion.AddChild(clips["Walk"], config.WalkThreshold);
            locomotion.AddChild(runClip, 1f);

            AnimatorState locomotionState = stateMachine.AddState("Locomotion", new Vector3(320f, 40f));
            locomotionState.motion = locomotion;
            stateMachine.defaultState = locomotionState;

            AnimatorState attackState = stateMachine.AddState("Attack", new Vector3(620f, -40f));
            attackState.motion = attackClip;
            AnimatorState deathState = stateMachine.AddState("Death", new Vector3(620f, 160f));
            deathState.motion = deathClip;

            AddAnyStateTransition(stateMachine, attackState, "Attack", 0.08f);
            AddAnyStateTransition(stateMachine, deathState, "Death", 0.05f);

            if (attackClip != null)
            {
                AnimatorStateTransition back = attackState.AddTransition(locomotionState);
                back.hasExitTime = true;
                back.exitTime = 0.9f;
                back.duration = 0.12f;
            }

            if (config.HasSitting && sittingClip != null)
            {
                AnimatorState sittingState = stateMachine.AddState("Sitting", new Vector3(620f, 320f));
                sittingState.motion = sittingClip;

                AnimatorStateTransition toSitting = locomotionState.AddTransition(sittingState);
                toSitting.hasExitTime = false;
                toSitting.duration = 0.2f;
                toSitting.AddCondition(AnimatorConditionMode.If, 0f, "Sitting");

                AnimatorStateTransition fromSitting = sittingState.AddTransition(locomotionState);
                fromSitting.hasExitTime = false;
                fromSitting.duration = 0.2f;
                fromSitting.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sitting");
            }

            if (config.HasWork && workClip != null)
            {
                AnimatorState workState = stateMachine.AddState("Work", new Vector3(620f, 480f));
                workState.motion = workClip;
                AddAnyStateTransition(stateMachine, workState, "Work", 0.08f);
                AnimatorStateTransition back = workState.AddTransition(locomotionState);
                back.hasExitTime = true;
                back.exitTime = 0.9f;
                back.duration = 0.12f;
            }

            if (config.HasWave && waveClip != null)
            {
                AnimatorState waveState = stateMachine.AddState("Wave", new Vector3(620f, 640f));
                waveState.motion = waveClip;
                AddAnyStateTransition(stateMachine, waveState, "Wave", 0.08f);
                AnimatorStateTransition back = waveState.AddTransition(locomotionState);
                back.hasExitTime = true;
                back.exitTime = 0.95f;
                back.duration = 0.12f;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimationClip clashOrNull(Dictionary<string, AnimationClip> clips, string name)
        {
            return clips.TryGetValue(name, out AnimationClip clip) ? clip : null;
        }

        private static AnimationClip FindClip(Dictionary<string, AnimationClip> clips, string name)
        {
            return clips.TryGetValue(name, out AnimationClip clip) ? clip : null;
        }

        private static Dictionary<string, AnimationClip> LoadClips(string modelPath)
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (AnimationClip clip in AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>())
            {
                if (clip.name.StartsWith("__preview__")) continue;
                string name = clip.name;
                int bar = name.LastIndexOf('|');
                if (bar >= 0) name = name.Substring(bar + 1);
                clips[name] = clip;
            }

            return clips;
        }

        private static void AddAnyStateTransition(AnimatorStateMachine stateMachine, AnimatorState target,
            string parameter, float duration)
        {
            if (target == null || target.motion == null) return;

            AnimatorStateTransition transition = stateMachine.AddAnyStateTransition(target);
            transition.hasExitTime = false;
            transition.exitTime = 0f;
            transition.duration = duration;
            transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.If, 0f, parameter);
        }

        private static void ModifyCharacterPrefab(CharacterConfig config, AnimatorController controller,
            Dictionary<string, Material> materials, Mesh sporeMesh, Material sporeMaterial)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(config.PrefabPath);
            try
            {
                Transform oldVisual = root.transform.Find("Visual");
                if (oldVisual != null) Object.DestroyImmediate(oldVisual.gameObject);

                GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(config.ModelPath);
                if (modelAsset == null)
                {
                    Debug.LogError("[PerimeterAnimationSetup] Missing model " + config.ModelPath);
                    return;
                }

                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
                PrefabUtility.UnpackPrefabInstance(visual, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                visual.name = "Visual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * config.VisualScale;

                SkinnedMeshRenderer renderer = visual.GetComponentInChildren<SkinnedMeshRenderer>();
                if (renderer != null && materials.Count > 0)
                {
                    Material[] slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        if (slots[i] == null) continue;
                        string sourceName = slots[i].name.Replace(" (Instance)", string.Empty);
                        if (materials.TryGetValue(sourceName, out Material replacement))
                        {
                            slots[i] = replacement;
                        }
                    }
                    renderer.sharedMaterials = slots;
                }

                Animator animator = visual.GetComponent<Animator>();
                if (animator == null) animator = visual.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.avatar = null;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                animator.updateMode = AnimatorUpdateMode.Normal;

                MonoBehaviour driver = root.GetComponent(config.DriverType) as MonoBehaviour;
                if (driver == null) driver = root.AddComponent(config.DriverType) as MonoBehaviour;
                SerializedObject driverObject = new SerializedObject(driver);
                SerializedProperty animatorProperty = driverObject.FindProperty("animator");
                SerializedProperty agentProperty = driverObject.FindProperty("agent");
                if (animatorProperty != null) animatorProperty.objectReferenceValue = animator;
                if (agentProperty != null) agentProperty.objectReferenceValue = root.GetComponent<UnityEngine.AI.NavMeshAgent>();
                driverObject.ApplyModifiedPropertiesWithoutUndo();

                if (sporeMesh != null && sporeMaterial != null)
                {
                    AddSporeCluster(visual.transform, "Head", config.HeadSporeScale, sporeMesh, sporeMaterial, new Vector3(0f, 0.10f, 0f));
                    AddSporeCluster(visual.transform, "Torso", config.TorsoSporeScale, sporeMesh, sporeMaterial, new Vector3(0f, 0.12f, -0.08f));
                }

                PrefabUtility.SaveAsPrefabAsset(root, config.PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void AddSporeCluster(Transform visual, string boneName, float scale,
            Mesh sporeMesh, Material sporeMaterial, Vector3 localOffset)
        {
            if (scale <= 0.001f) return;

            Transform bone = visual.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == boneName);
            if (bone == null) return;

            GameObject cluster = new GameObject("SporeCluster_" + boneName, typeof(MeshFilter), typeof(MeshRenderer));
            cluster.transform.SetParent(bone, false);
            cluster.transform.localPosition = localOffset;
            cluster.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            cluster.transform.localScale = Vector3.one * scale;

            cluster.GetComponent<MeshFilter>().sharedMesh = sporeMesh;
            MeshRenderer renderer = cluster.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = sporeMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }

        private static void AddFirstPersonHands()
        {
            const string playerPath = "Assets/Prefabs/Player.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(playerPath);
            try
            {
                Transform head = root.transform.Find("Head");
                if (head == null)
                {
                    Debug.LogError("[PerimeterAnimationSetup] Player prefab has no Head transform.");
                    return;
                }

                Transform handsRig = head.Find("HandsRig");
                if (handsRig == null)
                {
                    GameObject rig = new GameObject("HandsRig");
                    rig.transform.SetParent(head, false);
                    handsRig = rig.transform;
                }

                FirstPersonHands hands = handsRig.GetComponent<FirstPersonHands>();
                if (hands == null)
                {
                    hands = handsRig.gameObject.AddComponent<FirstPersonHands>();
                }

                // Bring the viewmodel a little closer to the screen centre so
                // the hands are not hidden under the quest tracker panel.
                Transform handSlot = root.transform.Find("Head/HandSlot");
                if (handSlot != null)
                {
                    handSlot.localPosition = new Vector3(0.12f, -0.18f, 0.4f);
                }

                // Seed the serialized pose array only if it has never been
                // authored. Custom poses saved by the Hand Pose Editor survive
                // a repeat run of this setup.
                hands.EnsureDefaultPoses();

                SerializedObject handsObject = new SerializedObject(hands);
                handsObject.FindProperty("rightHandModel").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/AnimatedModels/Hands/Hand_R.fbx");
                handsObject.FindProperty("leftHandModel").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/AnimatedModels/Hands/Hand_L.fbx");
                handsObject.FindProperty("handModelMaterial").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot + "/M_Anim_Survivor_Skin.mat");
                handsObject.FindProperty("handMeshEuler").vector3Value = new Vector3(0f, -90f, 0f);
                handsObject.FindProperty("handGripLocal").vector3Value = new Vector3(0f, 0.084f, 0f);
                handsObject.FindProperty("handVisualScale").floatValue = 0.7f;

                SerializedProperty rightRoll = handsObject.FindProperty("rightHandRoll");
                SerializedProperty leftRoll = handsObject.FindProperty("leftHandRoll");
                if (rightRoll != null && Mathf.Approximately(rightRoll.floatValue, 0f)) rightRoll.floatValue = -90f;
                if (leftRoll != null && Mathf.Approximately(leftRoll.floatValue, 0f)) leftRoll.floatValue = 90f;

                handsObject.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, playerPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        #region Spore cluster mesh

        private sealed class MeshData
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<int> Triangles = new List<int>();

            public int Add(Vector3 vertex, Color color)
            {
                Vertices.Add(vertex);
                Colors.Add(color);
                return Vertices.Count - 1;
            }

            public void Tri(int a, int b, int c)
            {
                Triangles.Add(a);
                Triangles.Add(b);
                Triangles.Add(c);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
            {
                int i0 = Add(a, color);
                int i1 = Add(b, color);
                int i2 = Add(c, color);
                int i3 = Add(d, color);
                Tri(i0, i1, i2);
                Tri(i0, i2, i3);
            }
        }

        private static Mesh EnsureSporeClusterMesh()
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(SporeClusterPath);
            if (existing != null) return existing;

            var data = new MeshData();
            Color stemColor = new Color(0.62f, 0.58f, 0.34f);
            Color capOrange = new Color(0.92f, 0.46f, 0.10f);
            Color capYellow = new Color(0.95f, 0.72f, 0.18f);
            Color capSpore = new Color(0.58f, 0.75f, 0.42f);

            AddMushroom(data, new Vector3(0.03f, 0f, 0.01f), 0.13f, 0.12f, stemColor, capOrange);
            AddMushroom(data, new Vector3(-0.08f, 0f, 0.04f), 0.09f, 0.08f, stemColor, capYellow);
            AddMushroom(data, new Vector3(0.06f, 0f, -0.07f), 0.075f, 0.065f, stemColor, capSpore);
            AddMushroom(data, new Vector3(-0.04f, 0f, -0.05f), 0.055f, 0.05f, stemColor, capOrange);

            Mesh mesh = new Mesh { name = "proc_spore_cluster" };
            mesh.SetVertices(data.Vertices);
            mesh.SetColors(data.Colors);
            mesh.SetTriangles(data.Triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, SporeClusterPath);
            return mesh;
        }

        private static void AddMushroom(MeshData data, Vector3 origin, float height, float capRadius,
            Color stemColor, Color capColor)
        {
            AddStem(data, origin, height, capRadius * 0.28f, stemColor);
            AddCone(data, origin + Vector3.up * height, capRadius, capRadius * 0.55f, 8, capColor);
        }

        private static void AddStem(MeshData data, Vector3 origin, float height, float radius, Color color)
        {
            const int sides = 6;
            int start = data.Vertices.Count;

            for (int r = 0; r < 2; r++)
            {
                float y = r == 0 ? 0f : height;
                float rRadius = r == 0 ? radius : radius * 0.75f;
                for (int s = 0; s < sides; s++)
                {
                    float angle = s / (float)sides * Mathf.PI * 2f;
                    data.Add(origin + new Vector3(Mathf.Cos(angle) * rRadius, y, Mathf.Sin(angle) * rRadius), color);
                }
            }

            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                int a = start + s;
                int b = start + next;
                int c = start + sides + next;
                int d = start + sides + s;
                data.Tri(a, c, b);
                data.Tri(a, d, c);
            }
        }

        private static void AddCone(MeshData data, Vector3 baseCenter, float radius, float height,
            int sides, Color color)
        {
            int center = data.Add(baseCenter, color);
            for (int s = 0; s < sides; s++)
            {
                float angle = s / (float)sides * Mathf.PI * 2f;
                data.Add(baseCenter + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius), color);
            }

            int tip = data.Add(baseCenter + Vector3.up * height, color);
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                data.Tri(center + 1 + s, center + 1 + next, tip);
            }
        }

        #endregion
    }
}
