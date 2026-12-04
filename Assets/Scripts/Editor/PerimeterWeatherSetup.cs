using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Perimeter.Environment;

namespace Perimeter.Editor
{
    /// <summary>
    /// Wires the procedural weather module into the Main scene and the URP
    /// renderer. Also bakes the tileable cloud noise texture and the rain
    /// material so nothing has to be generated at runtime.
    /// </summary>
    public static class PerimeterWeatherSetup
    {
        private const string TextureFolder = "Assets/Art/Textures";
        private const string CloudNoisePath = TextureFolder + "/T_CloudNoise.png";
        private const string RainMaterialPath = "Assets/Art/Materials/M_RainStreak.mat";
        private const string RendererPath = "Assets/Settings/PC_Renderer.asset";

        [MenuItem("Perimeter/Environment/Setup Weather System", false, 30)]
        public static void SetupWeatherSystem()
        {
            Texture2D noise = EnsureCloudNoiseTexture();
            Material rainMaterial = EnsureRainMaterial();
            EnsureRendererFeature();

            WeatherManager manager = EnsureWeatherSystemInScene(noise, rainMaterial);

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[PerimeterWeatherSetup] Weather system ready: " +
                      (manager != null ? manager.gameObject.name : "<missing>"));
        }

        /// <summary>
        /// Adds (or refreshes) the WeatherSystem object. Kept separate so the
        /// landscape builder can call it while rebuilding the scene.
        /// </summary>
        public static WeatherManager EnsureWeatherSystemInScene(Texture2D noise = null, Material rainMaterial = null)        {
            if (noise == null) noise = EnsureCloudNoiseTexture();
            if (rainMaterial == null) rainMaterial = EnsureRainMaterial();

            WeatherManager manager = Object.FindFirstObjectByType<WeatherManager>();
            if (manager == null)
            {
                GameObject go = new GameObject("WeatherSystem");
                manager = go.AddComponent<WeatherManager>();
            }

            TaigaLighting lighting = Object.FindFirstObjectByType<TaigaLighting>();

            SerializedObject so = new SerializedObject(manager);
            SetObject(so, "cloudNoiseTexture", noise);
            SetObject(so, "rainMaterialTemplate", rainMaterial);
            SetObject(so, "taigaLighting", lighting);
            so.ApplyModifiedPropertiesWithoutUndo();

            return manager;
        }

        private static void SetObject(SerializedObject so, string propertyName, Object value)
        {
            SerializedProperty property = so.FindProperty(propertyName);
            if (property != null) property.objectReferenceValue = value;
        }

        public static void EnsureRendererFeature()
        {
            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (rendererData == null)
            {
                Debug.LogWarning("[PerimeterWeatherSetup] PC_Renderer.asset not found; cloud shadows disabled.");
                return;
            }

            Shader shader = Shader.Find("Hidden/Perimeter/CloudShadows");
            if (shader == null)
            {
                Debug.LogWarning("[PerimeterWeatherSetup] Cloud shadow shader not found; import may still be running.");
                return;
            }

            CloudShadowFeature feature = null;
            foreach (ScriptableRendererFeature existing in rendererData.rendererFeatures)
            {
                if (existing is CloudShadowFeature cloudFeature)
                {
                    feature = cloudFeature;
                    break;
                }
            }

            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<CloudShadowFeature>();
                feature.name = "Cloud Shadows";
                AssetDatabase.AddObjectToAsset(feature, rendererData);
                rendererData.rendererFeatures.Add(feature);
            }

            SerializedObject featureSo = new SerializedObject(feature);
            SerializedProperty shaderProperty = featureSo.FindProperty("cloudShadowShader");
            if (shaderProperty != null) shaderProperty.objectReferenceValue = shader;
            featureSo.ApplyModifiedPropertiesWithoutUndo();

            rendererData.SetDirty();
            EditorUtility.SetDirty(rendererData);
            AssetDatabase.SaveAssets();
        }

        public static Texture2D EnsureCloudNoiseTexture()
        {
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(CloudNoisePath);
            if (existing != null) return existing;

            if (!AssetDatabase.IsValidFolder(TextureFolder))
            {
                Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), TextureFolder));
                AssetDatabase.Refresh();
            }

            Texture2D generated = WeatherManager.CreateCloudNoiseTexture(256, 1337);
            byte[] png = generated.EncodeToPNG();
            Object.DestroyImmediate(generated);

            string absolutePath = Path.Combine(Directory.GetCurrentDirectory(), CloudNoisePath);
            File.WriteAllBytes(absolutePath, png);
            AssetDatabase.ImportAsset(CloudNoisePath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(CloudNoisePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.anisoLevel = 2;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 512;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(CloudNoisePath);
        }

        public static Material EnsureRainMaterial()
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(RainMaterialPath);
            if (existing != null)
            {
                existing.SetColor("_Color", new Color(0.75f, 0.82f, 0.92f, 0.9f));
                existing.renderQueue = 3000;
                EditorUtility.SetDirty(existing);
                return existing;
            }

            Shader shader = Shader.Find("Hidden/Perimeter/RainStreak");
            if (shader == null)
            {
                Debug.LogWarning("[PerimeterWeatherSetup] Rain shader not found; procedural fallback will be used.");
                return null;
            }

            Material material = new Material(shader) { name = "M_RainStreak" };
            material.SetColor("_Color", new Color(0.75f, 0.82f, 0.92f, 0.9f));
            material.renderQueue = 3000;

            AssetDatabase.CreateAsset(material, RainMaterialPath);
            AssetDatabase.SaveAssets();
            return material;
        }

        // ------------------------------------------------------------------
        // In-play weather control (useful for checking the module quickly).
        // ------------------------------------------------------------------

        [MenuItem("Perimeter/Environment/Weather/Force Clear", false, 40)]
        private static void ForceClear() => ForceWeather(WeatherState.Clear);

        [MenuItem("Perimeter/Environment/Weather/Force Partly Cloudy", false, 41)]
        private static void ForcePartlyCloudy() => ForceWeather(WeatherState.PartlyCloudy);

        [MenuItem("Perimeter/Environment/Weather/Force Overcast", false, 42)]
        private static void ForceOvercast() => ForceWeather(WeatherState.Overcast);

        [MenuItem("Perimeter/Environment/Weather/Force Rain", false, 43)]
        private static void ForceRain() => ForceWeather(WeatherState.Rain);

        [MenuItem("Perimeter/Environment/Weather/Force Thunderstorm", false, 44)]
        private static void ForceStorm() => ForceWeather(WeatherState.Storm);

        [MenuItem("Perimeter/Environment/Weather/Trigger Lightning", false, 45)]
        private static void ForceLightning()
        {
            if (!Application.isPlaying || WeatherManager.Instance == null) return;
            WeatherManager.Instance.TriggerLightning();
        }

        [MenuItem("Perimeter/Environment/Weather/Toggle Auto Cycle", false, 46)]
        private static void ToggleAutoCycle()
        {
            if (!Application.isPlaying || WeatherManager.Instance == null) return;

            bool auto = !WeatherManager.Instance.AutoCycle;
            WeatherManager.Instance.SetAutoCycle(auto);
            Debug.Log("[Weather] Auto cycle " + (auto ? "enabled" : "disabled"));
        }

        private static void ForceWeather(WeatherState state)
        {
            if (!Application.isPlaying || WeatherManager.Instance == null)
            {
                Debug.LogWarning("[Weather] Enter Play Mode to force a weather state.");
                return;
            }

            WeatherManager.Instance.SetWeatherState(state, true);
            Debug.Log("[Weather] Forced " + state);
        }
    }
}
