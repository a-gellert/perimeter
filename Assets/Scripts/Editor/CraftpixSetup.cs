using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Perimeter.AI;

namespace Perimeter.Editor
{
    /// <summary>
    /// Imports the Blender-restyled Craftpix packs and turns them into the
    /// project's flat-shaded prefabs: settlers, feral crops and (optionally)
    /// wildlife. Run "Perimeter/Art/Setup Craftpix Assets".
    ///
    /// The palette PNGs are deliberately tiny, hard-edged strips, so the
    /// importer is configured for point filtering and no compression.
    /// </summary>
    public static class CraftpixSetup
    {
        private const string PeopleModelDir = "Assets/Art/Models/People";
        private const string CropModelDir = "Assets/Art/Models/Crops";
        private const string AnimalModelDir = "Assets/Art/Models/AnimalsCraftpix";
        private const string SettlerPrefabDir = "Assets/Prefabs/Settlers";
        private const string CropPrefabDir = "Assets/Prefabs/Props/Crops";
        private const string MaterialDir = "Assets/Art/Materials";
        private const string TextureDir = "Assets/Art/Textures";

        private static readonly string[,] Settlers =
        {
            { "settler_warden", "Settler_Warden" },
            { "settler_matriarch", "Settler_Matriarch" },
            { "settler_guard", "Settler_Guard" },
            { "settler_scout", "Settler_Scout" },
            { "settler_scavenger", "Settler_Scavenger" },
            { "settler_marksman", "Settler_Marksman" },
            { "settler_engineer", "Settler_Engineer" },
            { "settler_trader", "Settler_Trader" },
            { "settler_quartermaster", "Settler_Quartermaster" },
            { "settler_mechanic", "Settler_Mechanic" },
            { "settler_farmer", "Settler_Farmer" },
            { "settler_herbalist", "Settler_Herbalist" },
            { "settler_forager", "Settler_Forager" },
            { "settler_cook", "Settler_Cook" },
        };

        [MenuItem("Perimeter/Art/Setup Craftpix Assets", false, 10)]
        public static void BuildAll()
        {
            ConfigureTextures();
            Material people = EnsureMaterial("M_People_Apocalypse", "T_People_Apocalypse");
            Material crops = EnsureMaterial("M_Crops_Apocalypse", "T_Crops_Apocalypse");
            Material animals = EnsureMaterial("M_Wildlife_Apocalypse", "T_Wildlife_Apocalypse");

            EnsureFolder(SettlerPrefabDir);
            EnsureFolder(CropPrefabDir);
            BuildSettlerPrefabs(people);
            BuildCropPrefabs(crops);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CraftpixSetup] Settler and crop prefabs rebuilt.");
        }

        private static void ConfigureTextures()
        {
            string[] names = { "T_People_Apocalypse", "T_Crops_Apocalypse", "T_Wildlife_Apocalypse" };
            foreach (string name in names)
            {
                string path = TextureDir + "/" + name + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    Debug.LogWarning("[CraftpixSetup] Missing palette texture: " + path);
                    continue;
                }
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaIsTransparency = false;
                importer.filterMode = FilterMode.Point;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = true;
                importer.anisoLevel = 0;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 256;
                importer.SaveAndReimport();
            }
        }

        private static Material EnsureMaterial(string matName, string texName)
        {
            string path = MaterialDir + "/" + matName + ".mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) shader = Shader.Find("Standard");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureDir + "/" + texName + ".png");
            mat.SetTexture("_BaseMap", tex);
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.08f);
            mat.SetFloat("_Metallic", 0.0f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildSettlerPrefabs(Material material)
        {
            for (int i = 0; i < Settlers.GetLength(0); i++)
            {
                string model = Settlers[i, 0];
                string prefabName = Settlers[i, 1];
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(
                    PeopleModelDir + "/" + model + ".fbx");
                if (source == null)
                {
                    Debug.LogWarning("[CraftpixSetup] Missing settler model: " + model);
                    continue;
                }

                var root = new GameObject(prefabName);
                GameObject visual = Object.Instantiate(source);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = material;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                    r.lightProbeUsage = LightProbeUsage.BlendProbes;
                }

                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0f, 0.92f, 0f);
                capsule.height = 1.84f;
                capsule.radius = 0.29f;

                root.AddComponent<AmbientSettler>();
                PrefabUtility.SaveAsPrefabAsset(root, SettlerPrefabDir + "/" + prefabName + ".prefab");
                Object.DestroyImmediate(root);
            }
        }

        private static void BuildCropPrefabs(Material material)
        {
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { CropModelDir });
            var paths = new List<string>();
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                    paths.Add(path);
            }
            paths.Sort(System.StringComparer.Ordinal);

            foreach (string path in paths)
            {
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (source == null) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                var root = new GameObject(name);
                GameObject visual = Object.Instantiate(source);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
                bool first = true;
                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    Bounds b = mf.sharedMesh.bounds;
                    if (first) { bounds = b; first = false; }
                    else bounds.Encapsulate(b);
                }
                foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterial = material;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                }
                var box = root.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = Vector3.Max(bounds.size, new Vector3(0.1f, 0.1f, 0.1f));

                PrefabUtility.SaveAsPrefabAsset(root, CropPrefabDir + "/" + name + ".prefab");
                Object.DestroyImmediate(root);
            }
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            string name = Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
