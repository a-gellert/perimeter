using System;
using System.Collections.Generic;
using System.Linq;
using Perimeter.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perimeter.Editor
{
    public static partial class TaigaGameplayKit
    {
        private const string Art = "Assets/Art/Gothic3/";
        private const string Prefabs = "Assets/Prefabs/";
        private const string PlayerPath = Prefabs + "Player.prefab";

        [MenuItem("Perimeter/Setup/Apply Taiga Gameplay Kit")]
        public static void Apply()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Main.unity" || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved Main scene in Edit Mode before applying the gameplay kit.");

            var materials = GameplayMaterials();
            var meshNames = new[] { "FieldAxe", "HuntingBow", "StockCrossbow", "HuntingRifle", "ReelRod", "Arrow",
                "Bolt", "Lodge", "Hut", "Workshop", "DoorLeaf", "Bed", "Cave", "Mine" };
            var models = meshNames.ToDictionary(name => name, name => Import(name, materials));
            InstallEquipment(models);
            InstallBuildings(scene, models, materials["G3_Stone"], materials["G3_Wood_Planks"]);
            InstallCaves(scene, models);
            ApplyGateCanopy();

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unity could not save the gameplay kit to Main.");
            Debug.Log("[Taiga gameplay kit] Saved player equipment, three house types, Warden bed, cave and mine in Main.");
        }

        private static Dictionary<string, Material> GameplayMaterials()
        {
            string[] existing = { "G3_Wood_Dark", "G3_Wood_Planks", "G3_Iron_Rusty", "G3_Leather_Rope",
                "G3_Thatch", "G3_Stone", "G3_Stone_Mossy" };
            var map = existing.ToDictionary(k => k, k => Load<Material>(Art + "Materials/M_" + k + ".mat"));
            map["G3_ENV_RoofShingles"] = Load<Material>(Art + "Materials/M_G3_Roof_Shingles.mat");
            var stone = Load<Texture2D>(Art + "Textures/G3_Rock_Diff.jpg");
            var cloth = Load<Texture2D>(Art + "Textures/fabric_leather_02_diff.jpg");
            map["G3_ENV_IronDark"] = Lit("IronDark", new Color(0.17f, 0.18f, 0.20f), 0.32f);
            map["G3_ENV_FeatherLight"] = Lit("Feather", new Color(0.58f, 0.49f, 0.36f), 0.1f);
            map["G3_ENV_Canvas"] = Lit("Canvas", new Color(0.78f, 0.70f, 0.55f), 0.13f, cloth);
            map["G3_ENV_Plaster"] = Lit("Plaster", new Color(0.67f, 0.59f, 0.46f), 0.08f, stone);
            map["G3_ENV_Moss"] = Lit("Moss", new Color(0.32f, 0.38f, 0.20f), 0.08f, stone);
            map["G3_ENV_CaveRock"] = Lit("CaveRock", new Color(0.73f, 0.69f, 0.63f), 0.16f, stone);
            map["G3_ENV_CaveRockDark"] = Lit("CaveInterior", new Color(0.59f, 0.56f, 0.52f), 0.16f, stone);
            const string normalPath = Art + "Textures/G3_Rock_Nor.jpg";
            var normalImporter = (TextureImporter)AssetImporter.GetAtPath(normalPath);
            if (normalImporter.textureType != TextureImporterType.NormalMap)
            {
                normalImporter.textureType = TextureImporterType.NormalMap;
                normalImporter.maxTextureSize = 512;
                normalImporter.SaveAndReimport();
            }
            var normal = Load<Texture2D>(normalPath);
            foreach (string key in new[] { "G3_ENV_CaveRock", "G3_ENV_CaveRockDark" })
            {
                map[key].SetTexture("_BumpMap", normal);
                map[key].SetFloat("_BumpScale", 0.74f);
                map[key].EnableKeyword("_NORMALMAP");
            }

            Material glass = Lit("WindowGlass", new Color(0.55f, 0.72f, 0.73f, 0.27f), 0.84f);
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.SetFloat("_Surface", 1f);
            glass.SetFloat("_ZWrite", 0f);
            glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.SetShaderPassEnabled("ShadowCaster", false);
            glass.renderQueue = (int)RenderQueue.Transparent;
            map["G3_ENV_WindowDark"] = glass;
            return map;
        }

        private static Material Lit(string name, Color color, float smoothness, Texture2D texture = null)
        {
            string path = Art + "Materials/M_Taiga_" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static MeshRenderer Import(string name, Dictionary<string, Material> materials)
        {
            string path = Art + "Models/Gameplay/Taiga_" + name + ".fbx";
            MeshRenderer source = Load<GameObject>(path).GetComponentInChildren<MeshRenderer>();
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            bool changed = importer.importCameras || importer.importLights;
            importer.importCameras = false;
            importer.importLights = false;
            var remaps = importer.GetExternalObjectMap();
            foreach (Material original in source.sharedMaterials)
            {
                if (materials.ContainsValue(original)) continue;
                if (!materials.TryGetValue(original.name, out Material mapped))
                    throw new InvalidOperationException($"Missing material mapping for {original.name} in {name}.");
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), original.name);
                if (remaps.TryGetValue(id, out Object previous) && previous == mapped) continue;
                importer.AddRemap(id, mapped);
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
            return Load<GameObject>(path).GetComponentInChildren<MeshRenderer>();
        }

        private static void InstallEquipment(Dictionary<string, MeshRenderer> models)
        {
            foreach (string shot in new[] { "Arrow", "Bolt" })
            {
                MeshRenderer model = models[shot];
                UpdatePrefab(Prefabs + "Projectiles/" + shot + "Projectile.prefab", go =>
                {
                    SetVisual(go.transform.Find(shot), model, false, Vector3.back * (model.bounds.max.z - 0.045f));
                });
            }

            Mesh bowMesh = BuildBowBlendShape(models["HuntingBow"]);
            UpdatePrefab(PlayerPath, player =>
            {
                Transform axe = Find(player, "AxeWeapon");
                Transform rifle = Find(player, "RifleWeapon");
                Transform bow = Find(player, "BowWeapon");
                Transform crossbow = Find(player, "CrossbowWeapon");
                Transform rod = Find(player, "FishingRodWeapon");
                SetVisual(axe.Find("Visual"), models["FieldAxe"], false);
                SetVisual(rifle.Find("Visual"), models["HuntingRifle"], false);
                SetVisual(crossbow.Find("Visual"), models["StockCrossbow"], false);
                SetVisual(rod.Find("Visual"), models["ReelRod"], false);
                rod.Find("RodTip").localPosition = new Vector3(0.012f, 0.423f, 1.891f);
                SetVisual(bow.Find("NockedArrow"), models["Arrow"], false);
                SetVisual(crossbow.Find("NockedBolt"), models["Bolt"], false);

                Transform visual = bow.Find("Visual");
                if (visual.TryGetComponent(out MeshRenderer oldRenderer)) Object.DestroyImmediate(oldRenderer);
                if (visual.TryGetComponent(out MeshFilter oldFilter)) Object.DestroyImmediate(oldFilter);
                visual.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                visual.localScale = Vector3.one;
                var limbs = GetOrAdd<SkinnedMeshRenderer>(visual.gameObject);
                limbs.sharedMesh = bowMesh;
                limbs.sharedMaterials = models["HuntingBow"].sharedMaterials;
                limbs.localBounds = new Bounds(bowMesh.bounds.center, bowMesh.bounds.size + Vector3.one * 0.15f);
                limbs.shadowCastingMode = ShadowCastingMode.Off;
                limbs.receiveShadows = false;

                var b = new SerializedObject(bow.GetComponent<PlayerBow>());
                b.FindProperty("limbs").objectReferenceValue = limbs;
                b.FindProperty("nockTransform").objectReferenceValue = Child(bow, "Nock");
                b.FindProperty("arrowAlignment").vector3Value = models["Arrow"].transform.eulerAngles;
                b.FindProperty("bowHalfHeight").floatValue = 0.453f;
                b.FindProperty("stringTipZ").floatValue = -0.110f;
                b.FindProperty("stringPull").floatValue = 0.235f;
                b.FindProperty("limbTipTravel").floatValue = 0.075f;
                b.FindProperty("limbHeightTravel").floatValue = 0.032f;
                b.ApplyModifiedPropertiesWithoutUndo();

                var c = new SerializedObject(crossbow.GetComponent<PlayerCrossbow>());
                c.FindProperty("limbHalfSpan").floatValue = 0.5002f;
                c.FindProperty("stringHeight").floatValue = 0.0484f;
                c.FindProperty("stringFrontZ").floatValue = 0.3538f;
                c.FindProperty("stringLoadedZ").floatValue = 0.037f;
                c.FindProperty("boltLocalPosition").vector3Value = new Vector3(0f, 0.067f, 0.037f);
                c.FindProperty("boltLocalEuler").vector3Value = models["Bolt"].transform.eulerAngles;
                c.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static Mesh BuildBowBlendShape(MeshRenderer source)
        {
            string path = Art + "Models/Gameplay/Taiga_BowDraw.asset";
            Mesh baked = Object.Instantiate(source.GetComponent<MeshFilter>().sharedMesh);
            baked.name = "Taiga_BowDraw";
            Matrix4x4 transform = source.transform.localToWorldMatrix;
            Vector3[] positions = baked.vertices;
            Vector3[] normals = baked.normals;
            Vector4[] tangents = baked.tangents;
            var offsets = new Vector3[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                positions[i] = transform.MultiplyPoint3x4(positions[i]) + Vector3.up * 0.0025f;
                normals[i] = transform.MultiplyVector(normals[i]).normalized;
                if (tangents.Length != 0)
                {
                    Vector3 tangent = transform.MultiplyVector(tangents[i]).normalized;
                    tangents[i] = new Vector4(tangent.x, tangent.y, tangent.z, tangents[i].w);
                }
                float end = Mathf.InverseLerp(0.10f, 0.453f, Mathf.Abs(positions[i].y));
                float weight = end * end;
                offsets[i] = new Vector3(0f, -Mathf.Sign(positions[i].y) * 0.032f, -0.075f) * weight;
            }
            baked.vertices = positions;
            baked.normals = normals;
            if (tangents.Length != 0) baked.tangents = tangents;
            baked.RecalculateBounds();
            baked.AddBlendShapeFrame("Draw", 100f, offsets, null, null);
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(baked, path);
                return baked;
            }
            EditorUtility.CopySerialized(baked, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(baked);
            return existing;
        }

        private static void SetVisual(Transform target, MeshRenderer source, bool shadows, Vector3 offset = default)
        {
            target.SetLocalPositionAndRotation(source.transform.position + offset, source.transform.rotation);
            target.localScale = source.transform.lossyScale;
            GetOrAdd<MeshFilter>(target.gameObject).sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = GetOrAdd<MeshRenderer>(target.gameObject);
            renderer.sharedMaterials = source.sharedMaterials;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = shadows;
        }

        private static void UpdatePrefab(string path, Action<GameObject> edit)
        {
            GameObject go = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(go);
                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(go); }
        }

        private static Transform Find(GameObject root, string name) =>
            root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing gameplay asset " + path);

        private static T GetOrAdd<T>(GameObject go) where T : Component =>
            go.TryGetComponent(out T component) ? component : go.AddComponent<T>();

        private static Transform Child(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return existing;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            return go.transform;
        }
    }
}
