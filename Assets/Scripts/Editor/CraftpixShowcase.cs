using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Perimeter.Environment;

namespace Perimeter.Editor
{
    /// <summary>
    /// Builds a self-contained showcase scene for the restyled Craftpix packs:
    /// the settler cast, a feral garden and the taiga wildlife on one diorama.
    /// Main.unity is left untouched.
    ///
    /// Menu: Perimeter/Art/Build Craftpix Showcase
    /// </summary>
    public static class CraftpixShowcase
    {
        private const string ScenePath = "Assets/Scenes/CraftpixShowcase.unity";
        private const string MaterialDir = "Assets/Art/Materials";
        private const string PreviewDir = "ArtSource/Craftpix/previews";
        private const int ShowcaseLayer = 30;

        private static readonly string[] Settlers =
        {
            "Settler_Warden", "Settler_Matriarch", "Settler_Guard", "Settler_Scout",
            "Settler_Scavenger", "Settler_Marksman", "Settler_Engineer", "Settler_Trader",
            "Settler_Quartermaster", "Settler_Mechanic", "Settler_Farmer", "Settler_Herbalist",
            "Settler_Forager", "Settler_Cook",
        };

        private static readonly string[] Crops =
        {
            "SM_Crop_Wheat", "SM_Crop_Corn", "SM_Crop_CornTall", "SM_Crop_Pumpkin",
            "SM_Crop_Cabbage", "SM_Crop_Broccoli", "SM_Crop_Carrot", "SM_Crop_Beet",
            "SM_Crop_Potato", "SM_Crop_Tomato", "SM_Crop_Pepper", "SM_Crop_Onion",
            "SM_Crop_Garlic", "SM_Crop_Sunflower", "SM_Crop_Poppy", "SM_Crop_Grapes",
        };

        private static readonly string[] Animals =
        {
            "wild_bear", "wild_wolf", "wild_fox", "wild_deer_1", "wild_boar",
            "wild_owl", "wild_rabbit", "wild_hedgehog",
        };

        [MenuItem("Perimeter/Art/Build Craftpix Showcase", false, 11)]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Prefabs/Settlers/Settler_Warden.prefab") == null)
            {
                CraftpixSetup.BuildAll();
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(scene);

            ConfigureLighting();
            BuildGround();
            BuildSettlers();
            BuildGarden();
            BuildAnimals();
            BuildTreeLine();
            BuildSetDressing();
            BuildCamera();
            BuildVolume();

            Directory.CreateDirectory(PreviewDir);
            RenderPreview();
            RestoreCulling();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.Refresh();
            Debug.Log("[CraftpixShowcase] Built " + ScenePath);
        }

        private static void ConfigureLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.60f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.34f, 0.30f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.11f, 0.09f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.34f, 0.38f, 0.38f);
            RenderSettings.fogDensity = 0.008f;

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.92f, 0.80f);
            sun.intensity = 1.9f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.82f;
            sun.cullingMask = 1 << ShowcaseLayer;
            sunGo.transform.rotation = Quaternion.Euler(38f, 188f, 0f);

            var fillGo = new GameObject("Sky Fill");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.62f, 0.76f, 0.92f);
            fill.intensity = 0.72f;
            fill.cullingMask = 1 << ShowcaseLayer;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(18f, 10f, 0f);
        }

        private static void BuildGround()
        {
            Material groundMat = EnsureMaterial("M_CraftpixShowcaseGround",
                new Color(0.17f, 0.19f, 0.15f), 0.10f);
            Material soilMat = EnsureMaterial("M_CraftpixShowcaseSoil",
                new Color(0.20f, 0.14f, 0.09f), 0.05f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Showcase Ground";
            ground.transform.localScale = new Vector3(9f, 1f, 9f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;
            ground.layer = ShowcaseLayer;

            var soil = GameObject.CreatePrimitive(PrimitiveType.Cube);
            soil.name = "Garden Soil";
            soil.transform.position = new Vector3(0f, 0.05f, -2.6f);
            soil.transform.localScale = new Vector3(11.5f, 0.1f, 3.4f);
            soil.GetComponent<Renderer>().sharedMaterial = soilMat;
            soil.isStatic = true;
            soil.layer = ShowcaseLayer;
        }

        private static void BuildSettlers()
        {
            for (int i = 0; i < Settlers.Length; i++)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Prefabs/Settlers/" + Settlers[i] + ".prefab");
                if (prefab == null) continue;
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                int col = i % 7;
                int row = i / 7;
                float x = (col - 3f) * 1.75f + row * 0.875f;
                go.transform.position = new Vector3(x, 0f, 2.2f - row * 1.55f);
                go.transform.rotation = Quaternion.Euler(0f, -x * 1.1f, 0f);
                SetLayerRecursively(go, ShowcaseLayer);
            }
        }

        private static void BuildGarden()
        {
            for (int i = 0; i < Crops.Length; i++)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Prefabs/Props/Crops/" + Crops[i] + ".prefab");
                if (prefab == null) continue;
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                int col = i % 8;
                int row = i / 8;
                go.transform.position = new Vector3((col - 3.5f) * 1.28f, 0.10f, -2.0f - row * 1.25f);
                go.transform.rotation = Quaternion.Euler(0f, (i * 47f) % 360f, 0f);
                float s = 0.9f + (i % 5) * 0.05f;
                go.transform.localScale = new Vector3(s, s, s);
                SetLayerRecursively(go, ShowcaseLayer);
            }
        }

        private static void BuildAnimals()
        {
            Material wildlifeMat = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Art/Materials/M_Wildlife_Apocalypse.mat");
            for (int i = 0; i < Animals.Length; i++)
            {
                GameObject prefab = null;
                string animalPrefab = AnimalPrefabName(Animals[i]);
                if (!string.IsNullOrEmpty(animalPrefab))
                {
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                        "Assets/Prefabs/Wildlife/Craftpix/" + animalPrefab + ".prefab");
                }
                if (prefab == null)
                {
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                        "Assets/Art/Models/AnimalsCraftpix/" + Animals[i] + ".fbx");
                }
                if (prefab == null) continue;
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                float x = (i - (Animals.Length - 1) * 0.5f) * 1.95f;
                go.transform.position = new Vector3(x, 0f, -6.4f - (i % 2) * 1.15f);
                go.transform.rotation = Quaternion.Euler(0f, -16f + (i % 3) * 14f, 0f);
                // display-only: no NavMesh is baked in the showcase scene
                var agent = go.GetComponent<NavMeshAgent>();
                if (agent != null) agent.enabled = false;
                var behaviour = go.GetComponent<WildlifeAnimal>();
                if (behaviour != null) behaviour.enabled = false;
                if (wildlifeMat != null)
                {
                    foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
                    {
                        renderer.sharedMaterial = wildlifeMat;
                    }
                }
                SetLayerRecursively(go, ShowcaseLayer);
            }
        }

        private static void BuildTreeLine()
        {
            string[] pines =
            {
                "Assets/Prefabs/Props/SM_PineTall.prefab",
                "Assets/Prefabs/Props/SM_Spruce.prefab",
                "Assets/Prefabs/Props/SM_DeadTree.prefab",
            };
            for (int i = 0; i < 14; i++)
            {
                string path = pines[i % pines.Length];
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                float x = -16f + (i % 7) * 5.2f;
                float z = -12.5f - (i / 7) * 3.0f;
                go.transform.position = new Vector3(x, 0f, z);
                go.transform.rotation = Quaternion.Euler(0f, i * 37f, 0f);
                go.transform.localScale = Vector3.one * (0.72f + (i % 4) * 0.10f);
                SetLayerRecursively(go, ShowcaseLayer);
            }
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        private static string AnimalPrefabName(string model)
        {
            switch (model)
            {
                case "wild_wolf": return "Wolf";
                case "wild_fox": return "Fox";
                case "wild_bear": return "Bear";
                case "wild_owl": return "Owl";
                case "wild_hedgehog": return "Hedgehog";
                default: return null;
            }
        }

        private static void BuildSetDressing()
        {
            for (int i = 0; i < 5; i++)
            {
                Place("Assets/Prefabs/PalisadeWall.prefab",
                    new Vector3(-8f + i * 4f, 0f, -9.6f), Quaternion.identity, 1f);
            }
            Place("Assets/Prefabs/Props/SM_Watchtower.prefab",
                new Vector3(-12f, 0f, -6.5f), Quaternion.Euler(0f, 25f, 0f), 1f);
            Place("Assets/Prefabs/Campfire.prefab",
                new Vector3(-5.8f, 0f, 4.6f), Quaternion.identity, 1f);
            Place("Assets/Prefabs/Props/SM_Crate.prefab",
                new Vector3(7.6f, 0f, 2.2f), Quaternion.Euler(0f, 18f, 0f), 1f);
            Place("Assets/Prefabs/Props/SM_Barrel.prefab",
                new Vector3(8.6f, 0f, 3.4f), Quaternion.Euler(0f, -12f, 0f), 1f);
            Place("Assets/Prefabs/Props/SM_Woodpile.prefab",
                new Vector3(-9.2f, 0f, 3.0f), Quaternion.Euler(0f, 40f, 0f), 1f);
        }

        private static GameObject Place(string path, Vector3 position, Quaternion rotation, float scale)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning("[CraftpixShowcase] Missing prop: " + path);
                return null;
            }
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = position;
            go.transform.rotation = rotation;
            go.transform.localScale = Vector3.one * scale;
            SetLayerRecursively(go, ShowcaseLayer);
            return go;
        }

        private static void BuildCamera()
        {
            var camGo = new GameObject("Showcase Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.37f, 0.42f, 0.43f);
            cam.fieldOfView = 38f;
            cam.cullingMask = 1 << ShowcaseLayer;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 160f;
            camGo.transform.position = new Vector3(0f, 2.95f, 11.2f);
            camGo.transform.LookAt(new Vector3(0f, 0.85f, -2.1f));
            camGo.tag = "MainCamera";
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }

        private static void BuildVolume()
        {
            string path = MaterialDir + "/M_CraftpixShowcaseVolume.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            if (profile.TryGet(out Tonemapping tone) == false)
            {
                tone = profile.Add<Tonemapping>(true);
            }
            tone.mode.Override(TonemappingMode.ACES);
            if (profile.TryGet(out ColorAdjustments color) == false)
            {
                color = profile.Add<ColorAdjustments>(true);
            }
            color.postExposure.Override(0.25f);
            color.saturation.Override(12f);
            color.contrast.Override(6f);
            EditorUtility.SetDirty(profile);

            var volGo = new GameObject("Global Volume");
            var volume = volGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.profile = profile;
        }

        private static Material EnsureMaterial(string name, Color color, float smoothness)
        {
            string path = MaterialDir + "/" + name + ".mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void RestoreCulling()
        {
            var camGo = GameObject.Find("Showcase Camera");
            if (camGo != null)
            {
                var cam = camGo.GetComponent<Camera>();
                if (cam != null) cam.cullingMask = ~0;
            }
            foreach (string name in new[] { "Sun", "Sky Fill" })
            {
                var go = GameObject.Find(name);
                if (go != null)
                {
                    var light = go.GetComponent<Light>();
                    if (light != null) light.cullingMask = ~0;
                }
            }
        }

        private static void RenderPreview()
        {
            GameObject camGo = GameObject.Find("Showcase Camera");
            Camera cam = camGo != null ? camGo.GetComponent<Camera>() : null;
            if (cam == null) return;
            int w = 1920, h = 1080;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            File.WriteAllBytes(PreviewDir + "/craftpix_showcase.png", tex.EncodeToPNG());
        }
    }
}






