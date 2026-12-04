using System;
using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Perimeter.Core;
using Perimeter.Environment;
using Perimeter.Building;
using Perimeter.Interaction;
using Object = UnityEngine.Object;

namespace Perimeter.Editor
{
    /// <summary>
    /// Builds the optimised 1000x1000m Perimeter landscape:
    /// a faceted low-poly valley with a northern mountain massif, a southern river
    /// with a wooden bridge, winding dirt roads, a dense instanced taiga, an abandoned
    /// gas station, an amber quarry, a purple spore basin and the relocated Warden base.
    ///
    /// Everything is generated at edit time and saved into the scene. Re-running the
    /// builder is safe: generated roots / mesh assets are replaced, while gameplay
    /// objects (player, managers, UI, save data) are preserved.
    /// </summary>
    public static class PerimeterLandscapeBuilder
    {
        // ------------------------------------------------------------------
        // World layout
        // ------------------------------------------------------------------
        private const float MapHalf = 500.0f;
        private const int TerrainResolution = 152;           // 152x152 cells = ~46k tris, one draw call
        private const float WaterLevel = 1.35f;

        private static readonly Vector2 BaseCenter = new Vector2(380.0f, 204.0f);
        private static readonly Vector2 SporeCenter = new Vector2(175.0f, -55.0f);
        private static readonly Vector2 TownCenter = new Vector2(-355.0f, -65.0f);
        private static readonly Vector2 GasCenter = new Vector2(-320.0f, -40.0f);
        private static readonly Vector2 QuarryCenter = new Vector2(40.0f, -385.0f);
        private static readonly Vector2 GroveCenter = new Vector2(380.0f, -80.0f);
        private static readonly Vector2 CaveCenter = new Vector2(-120.0f, -438.0f);

        private const float BaseRadius = 16.0f;
        private const int BaseWallSegments = 40;
        private const int BridgeX = 255;

        private const string MeshFolder = "Assets/Art/Models/Landscape";
        private const string MaterialFolder = "Assets/Art/Materials";
        private const string ScreenshotFolder = "Assets/Screenshots";

        // ------------------------------------------------------------------
        // Generated data
        // ------------------------------------------------------------------
        private sealed class RoadDef
        {
            public string Name;
            public float Width;
            public List<Vector2> Control = new List<Vector2>();
            public List<RoadSample> Samples = new List<RoadSample>();
            public bool IsBridgeApproach;
        }

        private struct RoadSample
        {
            public float X;
            public float Z;
            public float Y;
            public float HalfWidth;
            public bool IsBridge;
            public bool IsBridgeApproach;
            public int RoadIndex;
            public int SampleIndex;
        }

        private sealed class MeshBuilder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<int> Triangles = new List<int>();
            public readonly List<Color> Colors = new List<Color>();

            public int AddVertex(Vector3 v, Color c)
            {
                Vertices.Add(v);
                Colors.Add(c.linear);
                return Vertices.Count - 1;
            }

            public void AddTriangle(int a, int b, int c)
            {
                Triangles.Add(a);
                Triangles.Add(b);
                Triangles.Add(c);
            }

            public void AddQuad(int a, int b, int c, int d)
            {
                AddTriangle(a, b, c);
                AddTriangle(a, c, d);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (Vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(Vertices);
                mesh.SetTriangles(Triangles, 0);
                var packed = new Color32[Colors.Count];
                for (int i = 0; i < Colors.Count; i++) packed[i] = Colors[i];
                mesh.SetColors(packed);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private sealed class ForestChunkData
        {
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
            public readonly List<bool> Spruce = new List<bool>();
        }

        private sealed class LodAsset
        {
            public Mesh Mesh;
            public Material Material;
        }

        private static LodAsset LoadLodAsset(string prefabPath, string lodName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return null;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.name == lodName)
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    return new LodAsset
                    {
                        Mesh = mf.sharedMesh,
                        Material = mr != null ? mr.sharedMaterial : null
                    };
                }
            }
            return null;
        }

        private static Mesh LoadModelMesh(string path)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Mesh mesh) return mesh;
            }
            return null;
        }

        private static readonly List<RoadDef> Roads = new List<RoadDef>();
        private static readonly List<int> FlattenSampleIndices = new List<int>();
        private static readonly Dictionary<long, List<int>> RoadGrid = new Dictionary<long, List<int>>();
        private static readonly List<RoadSample> RoadSamples = new List<RoadSample>();
        private const float RoadGridCell = 20.0f;

        private static Material TerrainMaterial;
        private static Material RoadMaterial;
        private static Material PropMaterial;
        private static Material WaterMaterial;
        private static Material DistantForestMaterial;
        private static Material SporeTreeMaterial;
        private static Material LowPolyPineMaterial;
        private static Material LowPolySporePineMaterial;
        private static Material AmberMaterial;
        private static Material KelpMaterial;

        private static float BridgeZ;
        private static float BridgeDeckY;

        // ------------------------------------------------------------------
        // Menu entry
        // ------------------------------------------------------------------
        [MenuItem("Perimeter/Landscape/Build Optimized Landscape", false, 0)]
        public static void BuildLandscape()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Perimeter", "Exit Play Mode before rebuilding the landscape.", "OK");
                return;
            }

            var scene = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("Perimeter", "Open Assets/Scenes/Main.unity first.", "OK");
                return;
            }

            try
            {
                EditorUtility.DisplayProgressBar("Perimeter Landscape", "Preparing assets...", 0.02f);
                AssetDatabase.Refresh();
                EnsureFolders();
                CreateMaterials();

                // Remove everything the generator created on a previous run. Otherwise
                // water, roads and props stack on top of each other and z-fight.
                var staleLandscape = GameObject.Find("Landscape");
                if (staleLandscape != null) Object.DestroyImmediate(staleLandscape);
                var staleForest = GameObject.Find("DistantForest");
                if (staleForest != null) Object.DestroyImmediate(staleForest);

                EditorUtility.DisplayProgressBar("Perimeter Landscape", "Laying out roads...", 0.08f);
                BuildRoadDefinitions();
                GenerateRoadSamples();

                EditorUtility.DisplayProgressBar("Perimeter Landscape", "Sculpting the valley...", 0.18f);
                BuildTerrain();
                BuildTerrainBorderSkirt();
                BuildWorldGroundPlane();

                // Older builds may still have the flat distant-ridge mesh in the scene.
                var staleRidge = GameObject.Find("DistantRidge");
                if (staleRidge != null) Object.DestroyImmediate(staleRidge);

                EditorUtility.DisplayProgressBar("Perimeter Landscape", "Filling the river...", 0.34f);
                BuildWaterAndIslands();
                BuildUnderwaterLife();

                EditorUtility.DisplayProgressBar("Perimeter Landscape", "Paving the roads...", 0.42f);
                BuildRoadMeshes();
                BuildBridge();

                EditorUtility.DisplayProgressBar("Perimeter Landscape", "Building the gas station...", 0.50f);
                BuildTown();

                EditorUtility.DisplayProgressBar("Perimeter Landscape", "Scattering boulders...", 0.56f);
                BuildRocks();
                BuildMeadowsAndBushes();

                EditorUtility.DisplayProgressBar("Perimeter Landscape", "Planting the taiga...", 0.66f);
                BuildForest();

                EditorUtility.DisplayProgressBar("Perimeter Landscape", "Moving the Warden outpost...", 0.82f);
                BuildWardenBase();

                EditorUtility.DisplayProgressBar("Perimeter Landscape", "Adding landmarks...", 0.88f);
                BuildGroveAndQuarry();
                BuildSporeZone();
                BuildCaveMouth();
                BuildWildlife();

                EditorUtility.DisplayProgressBar("Perimeter Landscape", "Lighting and baking...", 0.93f);
                ConfigureLightingAndSky();
                BakeNavMesh();

                EditorUtility.DisplayProgressBar("Perimeter Landscape", "Saving scene...", 0.97f);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                CaptureOverview();
                CaptureGroundView();

                Debug.Log("[PerimeterLandscapeBuilder] Optimized landscape built and saved.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("Perimeter/Landscape/Rebuild River", false, 2)]
        public static void RebuildRiver()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Perimeter", "Exit Play Mode before rebuilding the river.", "OK");
                return;
            }

            var scene = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("Perimeter", "Open Assets/Scenes/Main.unity first.", "OK");
                return;
            }

            try
            {
                EnsureFolders();
                CreateMaterials();

                var staleWater = GameObject.Find("Landscape/Water");
                if (staleWater != null) Object.DestroyImmediate(staleWater);
                var staleBoulders = GameObject.Find("Landscape/Props/Boulders");
                if (staleBoulders != null) Object.DestroyImmediate(staleBoulders);

                BuildWaterAndIslands();
                BuildUnderwaterLife();
                BuildRocks();

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[PerimeterLandscapeBuilder] River rebuilt.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("Perimeter/Landscape/Capture Overview", false, 20)]
        public static void CaptureOverview()
        {
            EnsureFolder(ScreenshotFolder);
            CaptureCamera(
                new Vector3(260.0f, 520.0f, 740.0f),
                new Vector3(20.0f, 25.0f, -40.0f),
                45.0f,
                ScreenshotFolder + "/perimeter_landscape_overview.png",
                1200,
                1200,
                true);
        }

        [MenuItem("Perimeter/Landscape/Capture Ground View", false, 21)]
        public static void CaptureGroundView()
        {
            EnsureFolder(ScreenshotFolder);
            CaptureCamera(
                new Vector3(380.0f, HeightAt(380.0f, 238.0f) + 2.0f, 238.0f),
                new Vector3(380.0f, HeightAt(380.0f, 202.0f) + 2.2f, 202.0f),
                68.0f,
                ScreenshotFolder + "/perimeter_landscape_ground.png",
                1280,
                720);
        }

        // ------------------------------------------------------------------
        // Folders, materials, assets
        // ------------------------------------------------------------------
        private static void EnsureFolders()
        {
            EnsureFolder("Assets/Art");
            EnsureFolder("Assets/Art/Models");
            EnsureFolder(MeshFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(ScreenshotFolder);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static Material CreateMaterial(string path, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError($"[PerimeterLandscapeBuilder] Shader not found: {shaderName}");
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CreateMaterials()
        {
            TerrainMaterial = CreateMaterial(MaterialFolder + "/M_LandscapeTerrain.mat", "Custom/VertexColorLit");
            TerrainMaterial.SetColor("_Color", Color.white);
            TerrainMaterial.SetFloat("_Smoothness", 0.06f);
            TerrainMaterial.SetFloat("_Metallic", 0.0f);
            TerrainMaterial.enableInstancing = true;

            RoadMaterial = CreateMaterial(MaterialFolder + "/M_LandscapeRoads.mat", "Custom/VertexColorLit");
            RoadMaterial.SetColor("_Color", Color.white);
            RoadMaterial.SetFloat("_Smoothness", 0.12f);
            RoadMaterial.SetFloat("_Metallic", 0.0f);

            PropMaterial = CreateMaterial(MaterialFolder + "/M_LandscapeProps.mat", "Custom/VertexColorLit");
            PropMaterial.SetColor("_Color", Color.white);
            PropMaterial.SetFloat("_Smoothness", 0.18f);
            PropMaterial.SetFloat("_Metallic", 0.0f);

            DistantForestMaterial = CreateMaterial(MaterialFolder + "/M_ForestDistant.mat", "Custom/VertexColorLit");
            DistantForestMaterial.SetColor("_Color", Color.white);
            DistantForestMaterial.SetFloat("_Smoothness", 0.0f);
            DistantForestMaterial.SetFloat("_Metallic", 0.0f);

            WaterMaterial = CreateMaterial(MaterialFolder + "/M_RiverWater.mat", "Scripts For Unity/Stylized Water");
            WaterMaterial.SetColor("_ShallowColor", new Color(0.13f, 0.52f, 0.52f, 0.62f));
            WaterMaterial.SetColor("_DeepColor", new Color(0.03f, 0.19f, 0.31f, 0.97f));
            WaterMaterial.SetColor("_HorizonColor", new Color(0.46f, 0.68f, 0.76f, 1.0f));
            WaterMaterial.SetFloat("_FresnelPower", 3.5f);
            WaterMaterial.SetFloat("_WaveHeight", 0.06f);
            WaterMaterial.SetFloat("_WaveFrequency", 1.2f);
            WaterMaterial.SetFloat("_WaveSpeed", 1.0f);
            WaterMaterial.SetColor("_FoamColor", new Color(0.93f, 0.97f, 0.95f, 1.0f));
            WaterMaterial.SetFloat("_FoamScale", 2.5f);
            WaterMaterial.SetFloat("_FoamAmount", 0.12f);
            WaterMaterial.SetFloat("_GlintStrength", 0.5f);
            WaterMaterial.SetFloat("_ShoreFoam", 1.0f);
            WaterMaterial.SetFloat("_ShoreDistance", 0.55f);
            WaterMaterial.EnableKeyword("_SHORE_FOAM");
            WaterMaterial.renderQueue = (int)RenderQueue.Transparent;

            KelpMaterial = CreateMaterial(MaterialFolder + "/M_RiverKelp.mat", "Custom/UnderwaterKelp");
            KelpMaterial.SetColor("_Color", new Color(0.95f, 1.0f, 0.90f, 1.0f));
            KelpMaterial.SetFloat("_SwayStrength", 0.55f);
            KelpMaterial.SetFloat("_SwaySpeed", 1.1f);

            LowPolyPineMaterial = CreateMaterial(MaterialFolder + "/M_LowPolyPine.mat", "Custom/VertexColorLit");
            LowPolyPineMaterial.SetColor("_Color", Color.white);
            LowPolyPineMaterial.SetFloat("_Smoothness", 0.03f);
            LowPolyPineMaterial.SetFloat("_Metallic", 0.0f);

            LowPolySporePineMaterial = CreateMaterial(MaterialFolder + "/M_LowPolySporePine.mat", "Custom/VertexColorLit");
            LowPolySporePineMaterial.SetColor("_Color", Color.white);
            LowPolySporePineMaterial.SetColor("_EmissionColor", new Color(0.06f, 0.0f, 0.10f, 1.0f));
            LowPolySporePineMaterial.SetFloat("_Smoothness", 0.05f);
            LowPolySporePineMaterial.SetFloat("_Metallic", 0.0f);
            LowPolySporePineMaterial.enableInstancing = true;

            AmberMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/M_AmberGlow.mat");

            // The pine foliage is an alpha-cutout card set; without alpha clipping the
            // transparent parts of the cards render as white shards.
            var pineMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/M_PineTree.mat");
            ConfigurePineMaterial(pineMaterial);

            // Copy the pine material once and tint it for the spore woods.
            string sporePath = MaterialFolder + "/M_SporeTree.mat";
            string pinePath = MaterialFolder + "/M_PineTree.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(sporePath) == null && AssetDatabase.LoadAssetAtPath<Material>(pinePath) != null)
            {
                AssetDatabase.CopyAsset(pinePath, sporePath);
                AssetDatabase.SaveAssets();
            }

            SporeTreeMaterial = AssetDatabase.LoadAssetAtPath<Material>(sporePath);
            if (SporeTreeMaterial != null)
            {
                SporeTreeMaterial.SetColor("_BaseColor", new Color(0.68f, 0.52f, 0.82f, 1.0f));
                SporeTreeMaterial.SetColor("_Color", new Color(0.68f, 0.52f, 0.82f, 1.0f));
                SporeTreeMaterial.EnableKeyword("_EMISSION");
                SporeTreeMaterial.SetColor("_EmissionColor", new Color(0.10f, 0.02f, 0.16f));
                SporeTreeMaterial.enableInstancing = true;
                ConfigurePineMaterial(SporeTreeMaterial);
                EditorUtility.SetDirty(SporeTreeMaterial);
            }
        }

        private static void ConfigurePineMaterial(Material mat)
        {
            if (mat == null) return;
            mat.SetFloat("_AlphaClip", 1.0f);
            mat.SetFloat("_Cutoff", 0.42f);
            mat.SetFloat("_Surface", 0.0f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
        }

        private static Mesh SaveMeshAsset(Mesh mesh, string name)
        {
            string path = MeshFolder + "/" + name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
            {
                AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // ------------------------------------------------------------------
        // Terrain math
        // ------------------------------------------------------------------
        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3.0f - 2.0f * t);
        }

        private static float Dist2D(float x, float z, Vector2 c)
        {
            float dx = x - c.x;
            float dz = z - c.y;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float Hash01(int x, int y)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x7fffffff) / 2147483647.0f;
            }
        }

        private static float ValueNoise(float x, float y)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float xf = x - xi;
            float yf = y - yi;
            float u = Smooth01(xf);
            float v = Smooth01(yf);

            float a = Hash01(xi, yi);
            float b = Hash01(xi + 1, yi);
            float c = Hash01(xi, yi + 1);
            float d = Hash01(xi + 1, yi + 1);

            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        private static float Fbm(float x, float y, int octaves)
        {
            float sum = 0.0f;
            float amp = 0.5f;
            float freq = 1.0f;
            float norm = 0.0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += ValueNoise(x * freq, y * freq) * amp;
                norm += amp;
                freq *= 2.03f;
                amp *= 0.5f;
            }
            return sum / Mathf.Max(0.0001f, norm);
        }

        private static float Peak(float x, float z, float cx, float cz, float height, float radius)
        {
            float dx = (x - cx) / radius;
            float dz = (z - cz) / radius;
            return Mathf.Exp(-(dx * dx + dz * dz) * 2.4f) * height;
        }

        private static float RiverCenterZ(float x)
        {
            return 355.0f
                 + 38.0f * Mathf.Sin((x + 80.0f) / 170.0f)
                 + 12.0f * Mathf.Sin(x / 47.0f + 1.3f);
        }

        /// <summary>Height before the road beds are graded into the terrain.</summary>
        private static float BaseHeight(float x, float z)
        {
            float h = 9.0f;
            h += (Fbm(x * 0.012f + 50.0f, z * 0.012f - 20.0f, 4) - 0.5f) * 7.0f;
            h += (Fbm(x * 0.050f - 10.0f, z * 0.050f + 30.0f, 3) - 0.5f) * 2.2f;
            h += Mathf.Sin(x * 0.011f + 0.4f) * Mathf.Cos(z * 0.009f - 0.7f) * 1.8f;

            // The big northern massif from the reference (quarry / mine territory).
            float mdx = (x - 10.0f) / 230.0f;
            float mdz = (z + 315.0f) / 200.0f;
            float massif = Mathf.Exp(-(mdx * mdx + mdz * mdz) * 2.2f);
            float ridge = 1.0f - Mathf.Abs(Fbm(x * 0.007f + 10.0f, z * 0.007f - 5.0f, 4) * 2.0f - 1.0f);
            ridge *= ridge;
            h += massif * (150.0f + 110.0f * ridge);

            h += Peak(x, z, -170.0f, -430.0f, 88.0f, 125.0f);
            h += Peak(x, z, 205.0f, -440.0f, 96.0f, 135.0f);

            // Map-edge ridges keep the 1000m playable area visually contained.
            float east = Smooth01(Mathf.InverseLerp(400.0f, 500.0f, x));
            h += east * (18.0f + 34.0f * Fbm(x * 0.008f, z * 0.008f + 7.0f, 3));

            float west = Smooth01(Mathf.InverseLerp(-395.0f, -500.0f, x));
            h += west * (12.0f + 32.0f * Fbm(x * 0.008f + 3.0f, z * 0.008f, 3));

            float south = Smooth01(Mathf.InverseLerp(455.0f, 500.0f, z));
            h += south * (8.0f + 26.0f * Fbm(x * 0.010f, z * 0.010f + 9.0f, 3));

            float north = Smooth01(Mathf.InverseLerp(-435.0f, -500.0f, z));
            h += north * (14.0f + 26.0f * Fbm(x * 0.010f + 1.0f, z * 0.010f, 3));

            // Quarry shelf.
            float dq = Dist2D(x, z, QuarryCenter);
            h = Mathf.Lerp(h, 124.0f, 1.0f - Smooth01((dq - 8.0f) / 18.0f));

            // Abandoned town / gas station pad.
            float dTown = Dist2D(x, z, TownCenter);
            h = Mathf.Lerp(h, 8.5f, (1.0f - Smooth01((dTown - 55.0f) / 55.0f)) * 0.92f);

            // Warden plateau: deliberately generous so the compound and forecourt are flat.
            float dBase = Dist2D(x, z, BaseCenter);
            h = Mathf.Lerp(h, 16.5f, 1.0f - Smooth01((dBase - 45.0f) / 45.0f));

            // Shallow spore basin.
            float dSpore = Dist2D(x, z, SporeCenter);
            h -= (1.0f - Smooth01((dSpore - 14.0f) / 58.0f)) * 4.0f;

            // Southern river: a broad floodplain with a carved channel.
            float riverZ = RiverCenterZ(x);
            float dz = Mathf.Abs(z - riverZ);
            float flood = 1.0f - Smooth01((dz - 30.0f) / 70.0f);
            h = Mathf.Lerp(h, 3.2f, flood * 0.60f);
            float channel = 1.0f - Smooth01((dz - 16.0f) / 26.0f);
            h = Mathf.Lerp(h, -8.5f, channel);

            return h;
        }

        private static long GridKey(int cx, int cz)
        {
            return ((long)cx << 32) ^ (uint)cz;
        }

        private static int GridCoord(float v)
        {
            return Mathf.FloorToInt(v / RoadGridCell);
        }

        private static void RebuildRoadGrid()
        {
            RoadGrid.Clear();
            for (int i = 0; i < RoadSamples.Count; i++)
            {
                var s = RoadSamples[i];
                if (s.IsBridge) continue;
                long key = GridKey(GridCoord(s.X), GridCoord(s.Z));
                if (!RoadGrid.TryGetValue(key, out var list))
                {
                    list = new List<int>();
                    RoadGrid[key] = list;
                }
                list.Add(i);
            }
        }

        private static float HeightAt(float x, float z)
        {
            float h = BaseHeight(x, z);

            // Grade the road beds into the terrain. The grid keeps this fast enough
            // to call for every terrain vertex and every tree candidate.
            int gx = GridCoord(x);
            int gz = GridCoord(z);
            float bestSq = float.MaxValue;
            RoadSample best = default;

            for (int ox = -1; ox <= 1; ox++)
            {
                for (int oz = -1; oz <= 1; oz++)
                {
                    if (!RoadGrid.TryGetValue(GridKey(gx + ox, gz + oz), out var list)) continue;
                    for (int k = 0; k < list.Count; k++)
                    {
                        var s = RoadSamples[list[k]];
                        float dx = x - s.X;
                        float dz = z - s.Z;
                        float sq = dx * dx + dz * dz;
                        if (sq < bestSq)
                        {
                            bestSq = sq;
                            best = s;
                        }
                    }
                }
            }

            if (bestSq < float.MaxValue)
            {
                // The nearest *sample* is not enough: projecting onto the two
                // adjacent road segments keeps the graded bed continuous along
                // the road. Without this the height jumped by a step at every
                // sample bisector, which made the terrain poke through the road
                // ribbon and gave the trails a torn, crooked edge.
                float roadDistanceSq = bestSq;
                float roadY = best.Y;
                float roadHalfWidth = best.HalfWidth;

                var samples = Roads[best.RoadIndex].Samples;
                for (int side = -1; side <= 1; side += 2)
                {
                    int otherIndex = best.SampleIndex + side;
                    if (otherIndex < 0 || otherIndex >= samples.Count) continue;

                    var other = samples[otherIndex];
                    if (best.IsBridge || other.IsBridge) continue;

                    float ax = best.X;
                    float az = best.Z;
                    float bx = other.X;
                    float bz = other.Z;
                    float abx = bx - ax;
                    float abz = bz - az;
                    float lengthSq = abx * abx + abz * abz;
                    if (lengthSq < 0.0001f) continue;

                    float t = ((x - ax) * abx + (z - az) * abz) / lengthSq;
                    t = Mathf.Clamp01(t);

                    float cx = ax + abx * t;
                    float cz = az + abz * t;
                    float dx = x - cx;
                    float dz = z - cz;
                    float sq = dx * dx + dz * dz;

                    if (sq < roadDistanceSq)
                    {
                        roadDistanceSq = sq;
                        roadY = Mathf.Lerp(best.Y, other.Y, t);
                        roadHalfWidth = Mathf.Lerp(best.HalfWidth, other.HalfWidth, t);
                    }
                }

                float d = Mathf.Sqrt(roadDistanceSq);
                float outer = roadHalfWidth + 7.0f;
                if (d < outer)
                {
                    float t = Smooth01((d - roadHalfWidth) / (outer - roadHalfWidth));
                    h = Mathf.Lerp(roadY, h, t);
                }
            }

            return h;
        }

        // ------------------------------------------------------------------
        // Road definitions
        // ------------------------------------------------------------------
        private static void AddRoad(string name, float width, params float[] xz)
        {
            var road = new RoadDef { Name = name, Width = width };
            for (int i = 0; i + 1 < xz.Length; i += 2)
            {
                road.Control.Add(new Vector2(xz[i], xz[i + 1]));
            }
            Roads.Add(road);
        }

        private static void BuildRoadDefinitions()
        {
            Roads.Clear();

            // Main forest highway: west gate -> abandoned gas station.
            AddRoad("WestHighway", 6.0f,
                363f, 204f,
                340f, 197f,
                310f, 190f,
                280f, 182f,
                245f, 172f,
                205f, 160f,
                160f, 150f,
                110f, 140f,
                55f, 130f,
                0f, 120f,
                -55f, 108f,
                -115f, 90f,
                -175f, 68f,
                -230f, 42f,
                -275f, 16f,
                -305f, -8f,
                -320f, -40f);

            // South gate -> river bank.
            AddRoad("SouthRoad", 5.0f,
                380f, 220f,
                380f, 245f,
                374f, 275f,
                360f, 305f,
                340f, 330f,
                315f, 350f,
                290f, 360f,
                270f, 366f);

            // Branch along the north bank to the fishing pier.
            AddRoad("PierRoad", 3.8f,
                270f, 366f,
                235f, 364f,
                200f, 360f,
                160f, 356f,
                115f, 352f,
                70f, 348f,
                20f, 342f);

            // Grove road: leaves the highway and runs north to the ancient trees.
            AddRoad("GroveRoad", 4.5f,
                310f, 190f,
                320f, 160f,
                330f, 125f,
                335f, 90f,
                330f, 55f,
                330f, 20f,
                340f, -15f,
                355f, -50f,
                380f, -80f);

            // Switchback mountain road up to the amber quarry.
            AddRoad("MountainRoad", 4.5f,
                330f, 55f,
                310f, 20f,
                285f, -10f,
                260f, -45f,
                235f, -75f,
                205f, -105f,
                175f, -135f,
                150f, -165f,
                130f, -195f,
                120f, -225f,
                130f, -255f,
                155f, -275f,
                170f, -300f,
                150f, -320f,
                120f, -332f,
                95f, -345f,
                85f, -365f,
                55f, -378f,
                40f, -390f);

            // Western mine road (gas station -> quarry) closes the loop.
            AddRoad("MineRoad", 4.5f,
                -320f, -40f,
                -300f, -70f,
                -275f, -105f,
                -245f, -140f,
                -210f, -175f,
                -175f, -205f,
                -140f, -230f,
                -105f, -255f,
                -70f, -278f,
                -40f, -300f,
                -10f, -325f,
                10f, -350f,
                30f, -370f,
                40f, -390f);
        }

        private static void GenerateRoadSamples()
        {
            RoadSamples.Clear();
            FlattenSampleIndices.Clear();

            BridgeZ = RiverCenterZ(BridgeX);
            float landingN = BridgeZ - 44.0f;
            float landingS = BridgeZ + 44.0f;
            float bankN = BaseHeight(BridgeX, landingN);
            float bankS = BaseHeight(BridgeX, landingS);
            BridgeDeckY = Mathf.Max(bankN, bankS) + 0.30f;

            foreach (var road in Roads)
            {
                road.Samples.Clear();
                var curve = CatmullRom(road.Control, 2.5f);
                for (int i = 0; i < curve.Count; i++)
                {
                    Vector2 p = curve[i];
                    float y = BaseHeight(p.x, p.y);

                    bool onBridge = road.Name == "BridgeRoad" &&
                                    p.x > BridgeX - 10.0f && p.x < BridgeX + 10.0f &&
                                    p.y > landingN && p.y < landingS;

                    if (onBridge) y = BridgeDeckY;

                    var sample = new RoadSample
                    {
                        X = p.x,
                        Z = p.y,
                        Y = y,
                        HalfWidth = road.Width * 0.5f,
                        IsBridge = onBridge,
                        IsBridgeApproach = road.Name == "BridgeRoad"
                    };
                    road.Samples.Add(sample);
                }
            }

            // Add the dedicated bridge road (approach + span + south bank path).
            var bridgeRoad = new RoadDef
            {
                Name = "BridgeRoad",
                Width = 5.0f,
                IsBridgeApproach = true
            };
            bridgeRoad.Control.AddRange(new[]
            {
                new Vector2(270f, 366f),
                new Vector2(264f, landingN - 12.0f),
                new Vector2(BridgeX, landingN),
                new Vector2(BridgeX, landingS),
                new Vector2(BridgeX - 4f, BridgeZ + 62f),
                new Vector2(235f, BridgeZ + 78f),
                new Vector2(200f, BridgeZ + 90f),
                new Vector2(160f, BridgeZ + 98f),
                new Vector2(115f, BridgeZ + 104f)
            });

            var bridgeCurve = CatmullRom(bridgeRoad.Control, 2.5f);
            foreach (var p in bridgeCurve)
            {
                float y = BaseHeight(p.x, p.y);
                bool onBridge = p.x > BridgeX - 10.0f && p.x < BridgeX + 10.0f &&
                                p.y > landingN && p.y < landingS;
                if (onBridge) y = BridgeDeckY;
                else if (Mathf.Abs(p.y - landingN) < 14.0f || Mathf.Abs(p.y - landingS) < 14.0f)
                {
                    // Blend the approach into the bridge deck.
                    float t = Mathf.Clamp01(1.0f - Mathf.Abs(p.y - (p.y < BridgeZ ? landingN : landingS)) / 14.0f);
                    y = Mathf.Lerp(y, BridgeDeckY - 0.08f, t);
                }

                var sample = new RoadSample
                {
                    X = p.x,
                    Z = p.y,
                    Y = y,
                    HalfWidth = bridgeRoad.Width * 0.5f,
                    IsBridge = onBridge,
                    IsBridgeApproach = true
                };
                bridgeRoad.Samples.Add(sample);
            }
            Roads.Add(bridgeRoad);

            // Longitudinal smoothing removes bumps from the raw noise height.
            foreach (var road in Roads)
            {
                if (road.Samples.Count == 0) continue;
                for (int pass = 0; pass < 3; pass++)
                {
                    var copy = new List<RoadSample>(road.Samples);
                    for (int i = 1; i < road.Samples.Count - 1; i++)
                    {
                        if (copy[i].IsBridge) continue;
                        var s = road.Samples[i];
                        s.Y = (copy[i - 1].Y + copy[i].Y * 2.0f + copy[i + 1].Y) * 0.25f;
                        road.Samples[i] = s;
                    }
                }
            }

            for (int r = 0; r < Roads.Count; r++)
            {
                var road = Roads[r];
                for (int i = 0; i < road.Samples.Count; i++)
                {
                    var sample = road.Samples[i];
                    sample.RoadIndex = r;
                    sample.SampleIndex = i;
                    road.Samples[i] = sample;

                    RoadSamples.Add(sample);
                    if (!sample.IsBridge)
                    {
                        FlattenSampleIndices.Add(RoadSamples.Count - 1);
                    }
                }
            }

            RebuildRoadGrid();
        }

        private static List<Vector2> CatmullRom(List<Vector2> control, float spacing)
        {
            var result = new List<Vector2>();
            if (control == null || control.Count == 0) return result;
            if (control.Count == 1)
            {
                result.Add(control[0]);
                return result;
            }

            for (int i = 0; i < control.Count - 1; i++)
            {
                Vector2 p0 = i == 0 ? control[0] : control[i - 1];
                Vector2 p1 = control[i];
                Vector2 p2 = control[i + 1];
                Vector2 p3 = i + 2 < control.Count ? control[i + 2] : control[control.Count - 1];

                float distance = Vector2.Distance(p1, p2);
                int steps = Mathf.Max(1, Mathf.CeilToInt(distance / spacing));

                for (int s = 0; s < steps; s++)
                {
                    float t = (float)s / steps;
                    result.Add(CatmullRomPoint(p0, p1, p2, p3, t));
                }
            }

            result.Add(control[control.Count - 1]);
            return result;
        }

        private static Vector2 CatmullRomPoint(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                2.0f * p1 +
                (-p0 + p2) * t +
                (2.0f * p0 - 5.0f * p1 + 4.0f * p2 - p3) * t2 +
                (-p0 + 3.0f * p1 - 3.0f * p2 + p3) * t3);
        }

        // ------------------------------------------------------------------
        // Terrain
        // ------------------------------------------------------------------
        private static void BuildTerrain()
        {
            var terrainObj = GameObject.Find("Terrain_Sculpt");
            if (terrainObj == null)
            {
                Debug.LogError("[PerimeterLandscapeBuilder] Terrain_Sculpt not found.");
                return;
            }

            int res = TerrainResolution;
            float step = (MapHalf * 2.0f) / res;
            var heights = new float[res + 1, res + 1];
            for (int iz = 0; iz <= res; iz++)
            {
                for (int ix = 0; ix <= res; ix++)
                {
                    float x = -MapHalf + ix * step;
                    float z = -MapHalf + iz * step;
                    heights[ix, iz] = HeightAt(x, z);
                }
            }

            var vertices = new List<Vector3>((res * res) * 6);
            var triangles = new List<int>((res * res) * 6);
            var colors = new List<Color32>((res * res) * 6);

            for (int iz = 0; iz < res; iz++)
            {
                for (int ix = 0; ix < res; ix++)
                {
                    float x0 = -MapHalf + ix * step;
                    float z0 = -MapHalf + iz * step;
                    float x1 = x0 + step;
                    float z1 = z0 + step;

                    AddTerrainTriangle(vertices, triangles, colors,
                        new Vector3(x0, heights[ix, iz], z0),
                        new Vector3(x0, heights[ix, iz + 1], z1),
                        new Vector3(x1, heights[ix + 1, iz], z0));

                    AddTerrainTriangle(vertices, triangles, colors,
                        new Vector3(x1, heights[ix + 1, iz], z0),
                        new Vector3(x0, heights[ix, iz + 1], z1),
                        new Vector3(x1, heights[ix + 1, iz + 1], z1));
                }
            }

            var mesh = new Mesh { name = "terrain_landscape_optimized" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetColors(colors);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            SaveMeshAsset(mesh, "terrain_landscape_optimized");

            var mf = terrainObj.GetComponent<MeshFilter>();
            var mr = terrainObj.GetComponent<MeshRenderer>();
            var mc = terrainObj.GetComponent<MeshCollider>();

            if (mf != null) mf.sharedMesh = mesh;
            if (mr != null)
            {
                mr.sharedMaterial = TerrainMaterial;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }
            if (mc != null)
            {
                mc.sharedMesh = null;
                mc.sharedMesh = mesh;
                mc.convex = false;
            }

            terrainObj.layer = LayerMask.NameToLayer("Ground");
            Debug.Log($"[PerimeterLandscapeBuilder] Terrain built: {vertices.Count / 3} tris, {res + 1}x{res + 1} height samples.");
        }

        private static void BuildTerrainBorderSkirt()
        {
            var root = GetOrCreateRoot("Landscape");
            var existing = root.Find("TerrainBorderSkirt");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var mb = new MeshBuilder();
            const int borderRes = 100;
            const float bottomY = -90.0f;
            float step = (MapHalf * 2.0f) / borderRes;
            Color topColor = new Color(0.22f, 0.32f, 0.18f);
            Color bottomColor = new Color(0.12f, 0.17f, 0.12f);

            // South edge.
            for (int i = 0; i < borderRes; i++)
            {
                float x0 = -MapHalf + i * step;
                float x1 = x0 + step;
                AddSkirtQuad(mb, x0, MapHalf, x1, MapHalf, bottomY, topColor, bottomColor);
            }
            // North edge.
            for (int i = 0; i < borderRes; i++)
            {
                float x0 = -MapHalf + i * step;
                float x1 = x0 + step;
                AddSkirtQuad(mb, x0, -MapHalf, x1, -MapHalf, bottomY, topColor, bottomColor);
            }
            // East edge.
            for (int i = 0; i < borderRes; i++)
            {
                float z0 = -MapHalf + i * step;
                float z1 = z0 + step;
                AddSkirtQuad(mb, MapHalf, z0, MapHalf, z1, bottomY, topColor, bottomColor);
            }
            // West edge.
            for (int i = 0; i < borderRes; i++)
            {
                float z0 = -MapHalf + i * step;
                float z1 = z0 + step;
                AddSkirtQuad(mb, -MapHalf, z0, -MapHalf, z1, bottomY, topColor, bottomColor);
            }

            var mesh = mb.ToMesh("terrain_border_skirt");
            SaveMeshAsset(mesh, "terrain_border_skirt");
            var go = new GameObject("TerrainBorderSkirt");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void BuildWorldGroundPlane()
        {
            var root = GetOrCreateRoot("Landscape");
            var existing = root.Find("WorldGroundPlane");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var mb = new MeshBuilder();
            const float half = 8000.0f;
            const float y = -18.0f;
            Color color = new Color(0.13f, 0.19f, 0.13f);
            int a = mb.AddVertex(new Vector3(-half, y, -half), color);
            int b = mb.AddVertex(new Vector3(half, y, -half), color);
            int c = mb.AddVertex(new Vector3(half, y, half), color);
            int d = mb.AddVertex(new Vector3(-half, y, half), color);
            mb.AddTriangle(a, c, b);
            mb.AddTriangle(a, d, c);

            var mesh = mb.ToMesh("world_ground_plane");
            SaveMeshAsset(mesh, "world_ground_plane");
            var go = new GameObject("WorldGroundPlane");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void AddSkirtQuad(MeshBuilder mb, float x0, float z0, float x1, float z1, float bottomY,
            Color topColor, Color bottomColor)
        {
            float h0 = HeightAt(x0, z0);
            float h1 = HeightAt(x1, z1);
            Vector3 top0 = new Vector3(x0, h0, z0);
            Vector3 top1 = new Vector3(x1, h1, z1);
            Vector3 bot0 = new Vector3(x0, bottomY, z0);
            Vector3 bot1 = new Vector3(x1, bottomY, z1);

            // Draw both sides so the rim is visible from any camera angle.
            AddSkirtTri(mb, top0, bot0, bot1, topColor, bottomColor);
            AddSkirtTri(mb, top0, bot1, top1, topColor, bottomColor);
            AddSkirtTri(mb, top0, bot1, bot0, topColor, bottomColor);
            AddSkirtTri(mb, top0, top1, bot1, topColor, bottomColor);
        }

        private static void AddSkirtTri(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Color top, Color bottom)
        {
            Color ca = Color.Lerp(bottom, top, Mathf.InverseLerp(-90f, 160f, a.y));
            Color cb = Color.Lerp(bottom, top, Mathf.InverseLerp(-90f, 160f, b.y));
            Color cc = Color.Lerp(bottom, top, Mathf.InverseLerp(-90f, 160f, c.y));
            int i0 = mb.AddVertex(a, ca);
            int i1 = mb.AddVertex(b, cb);
            int i2 = mb.AddVertex(c, cc);
            mb.AddTriangle(i0, i1, i2);
        }

        private static void AddTerrainTriangle(
            List<Vector3> vertices,
            List<int> triangles,
            List<Color32> colors,
            Vector3 a,
            Vector3 b,
            Vector3 c)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (normal.y < 0.0f) normal = -normal;

            Vector3 center = (a + b + c) / 3.0f;
            Color color = TerrainColor(center, normal).linear;

            int index = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            colors.Add(color);
            colors.Add(color);
            colors.Add(color);
            triangles.Add(index);
            triangles.Add(index + 1);
            triangles.Add(index + 2);
        }

        private static Color TerrainColor(Vector3 p, Vector3 n)
        {
            float x = p.x;
            float z = p.z;
            float h = p.y;
            float slope = 1.0f - Mathf.Clamp01(n.y);

            Color grassLow = new Color(0.30f, 0.45f, 0.20f);
            Color grassHigh = new Color(0.46f, 0.61f, 0.27f);
            Color meadow = new Color(0.56f, 0.68f, 0.33f);
            Color rock = new Color(0.43f, 0.42f, 0.38f);
            Color rockDark = new Color(0.28f, 0.27f, 0.25f);
            Color snow = new Color(0.86f, 0.88f, 0.87f);
            Color sand = new Color(0.72f, 0.64f, 0.44f);
            Color mud = new Color(0.22f, 0.28f, 0.25f);
            Color sporeGrass = new Color(0.29f, 0.32f, 0.17f);
            Color wornGrass = new Color(0.47f, 0.50f, 0.30f);

            float variation = Fbm(x * 0.035f + 4.0f, z * 0.035f - 8.0f, 2);
            Color color = Color.Lerp(grassLow, grassHigh, variation);

            float meadowMask = Fbm(x * 0.006f + 11.0f, z * 0.006f - 3.0f, 3);
            if (meadowMask > 0.52f)
            {
                color = Color.Lerp(color, meadow, Smooth01((meadowMask - 0.52f) / 0.25f) * 0.55f);
            }

            if (slope > 0.24f)
            {
                float rockT = Smooth01((slope - 0.24f) / 0.40f);
                float rockMix = Fbm(x * 0.06f, z * 0.06f, 2);
                Color rockColor = Color.Lerp(rockDark, rock, rockMix);
                color = Color.Lerp(color, rockColor, rockT);
            }

            if (h > 82.0f)
            {
                float highT = Smooth01((h - 82.0f) / 45.0f);
                color = Color.Lerp(color, Color.Lerp(rock, snow, 0.18f), highT * 0.85f);
            }

            if (h > 148.0f && slope < 0.48f)
            {
                color = Color.Lerp(color, snow, Smooth01((h - 148.0f) / 28.0f) * 0.80f);
            }

            float riverZ = RiverCenterZ(x);
            float distRiver = Mathf.Abs(z - riverZ);
            if (distRiver < 82.0f)
            {
                float shoreT = Smooth01((82.0f - distRiver) / 32.0f);
                if (h < 4.9f) color = Color.Lerp(color, sand, shoreT * 0.90f);
                if (h < 1.0f) color = Color.Lerp(color, mud, shoreT * 0.85f);
            }

            float dBase = Dist2D(x, z, BaseCenter);
            if (dBase < 62.0f)
            {
                color = Color.Lerp(color, wornGrass, (1.0f - Smooth01((dBase - 18.0f) / 44.0f)) * 0.65f);
            }

            float dSpore = Dist2D(x, z, SporeCenter);
            if (dSpore < 78.0f)
            {
                color = Color.Lerp(color, sporeGrass, (1.0f - Smooth01((dSpore - 18.0f) / 60.0f)) * 0.42f);
                // Warm tectonic-amber contamination patches in the basin.
                float amberPatch = Fbm(x * 0.07f + 3.0f, z * 0.07f - 2.0f, 2);
                if (amberPatch > 0.58f)
                {
                    Color amberDirt = new Color(0.42f, 0.26f, 0.09f);
                    color = Color.Lerp(color, amberDirt, Smooth01((amberPatch - 0.58f) / 0.22f) * 0.55f);
                }
            }

            // The trails themselves are drawn by dedicated road ribbons. Painting
            // a dirt tint into the terrain vertex colours here produced a wide,
            // blocky shoulder (one colour per ~6.5m terrain triangle), which read
            // as if the paths had been painted crookedly onto the grass. Let the
            // ribbons and their skirts define the road silhouette instead.

            // Subtle per-face value variation for the low-poly look.
            float faceJitter = Hash01(Mathf.RoundToInt(x * 3.1f), Mathf.RoundToInt(z * 3.7f));
            float brightness = 0.94f + faceJitter * 0.12f;
            color = new Color(color.r * brightness, color.g * brightness, color.b * brightness, 1.0f);

            return color;
        }

        // ------------------------------------------------------------------
        // Water, islands and pier
        // ------------------------------------------------------------------
        private static void BuildWaterAndIslands()
        {
            var root = GetOrCreateRoot("Landscape/Water");

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int across = 32;
            var rows = new List<int>();

            float xStart = -MapHalf;
            float xEnd = MapHalf;
            float dx = 2.5f;
            int count = Mathf.CeilToInt((xEnd - xStart) / dx) + 1;

            // The carved channel crosses the water line roughly 33m either side of
            // the centre line. The ribbon therefore has to be much wider than the
            // 46m it used to be, otherwise a strip of dry riverbed is left between
            // the water and the banks.
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Min(xEnd, xStart + i * dx);
                float zc = RiverCenterZ(x);
                float width = 72.0f + Mathf.Sin(x * 0.031f + 1.7f) * 4.0f;

                int rowStart = verts.Count;
                for (int j = 0; j < across; j++)
                {
                    float u = (float)j / (across - 1);
                    float z = zc + (u - 0.5f) * width;
                    verts.Add(new Vector3(x, WaterLevel, z));

                    // Encode the depth to the riverbed in UV.y: 0 at the bank,
                    // 1 in the deepest part of the channel. The shader uses it
                    // for the shallow/deep tint, transparency and shore foam.
                    float ground = HeightAt(x, z);
                    float depth01 = Mathf.Clamp01((WaterLevel - ground) / 6.0f);
                    uvs.Add(new Vector2(u, depth01));
                }
                rows.Add(rowStart);
            }

            for (int i = 0; i < rows.Count - 1; i++)
            {
                int a = rows[i];
                int b = rows[i + 1];
                for (int j = 0; j < across - 1; j++)
                {
                    tris.Add(a + j);
                    tris.Add(a + j + 1);
                    tris.Add(b + j);
                    tris.Add(a + j + 1);
                    tris.Add(b + j + 1);
                    tris.Add(b + j);
                }
            }

            var mesh = new Mesh { name = "river_water" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            SaveMeshAsset(mesh, "river_water");

            var water = new GameObject("RiverWater");
            water.transform.SetParent(root, false);
            var mf = water.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = water.AddComponent<MeshRenderer>();
            mr.sharedMaterial = WaterMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            BuildIslands(root);
            BuildPier(root);
        }

        private static void BuildIslands(Transform root)
        {
            var mb = new MeshBuilder();
            float[] islandX = { -95.0f, 95.0f, 345.0f };
            System.Random rng = new System.Random(4242);

            foreach (float cx in islandX)
            {
                float cz = RiverCenterZ(cx);
                float radius = 6.0f + (float)rng.NextDouble() * 5.0f;
                float topY = WaterLevel + 0.55f;
                int segments = 10;
                Color sand = new Color(0.70f, 0.63f, 0.46f);
                Color sandEdge = new Color(0.55f, 0.50f, 0.37f);
                Color wetStone = new Color(0.34f, 0.34f, 0.30f);

                Vector3 center = new Vector3(cx, topY, cz);
                var ring = new List<Vector3>();
                var lowerRing = new List<Vector3>();
                for (int i = 0; i < segments; i++)
                {
                    float a = (float)i / segments * Mathf.PI * 2.0f;
                    float r = radius * (0.85f + 0.22f * Mathf.Sin(a * 3.0f + cx));
                    ring.Add(new Vector3(cx + Mathf.Cos(a) * r, topY, cz + Mathf.Sin(a) * r));
                    lowerRing.Add(new Vector3(cx + Mathf.Cos(a) * r * 1.18f, WaterLevel - 2.4f,
                        cz + Mathf.Sin(a) * r * 1.18f));
                }

                // Flat-shaded sandbar top and a short, steep, wet gravel skirt.
                for (int i = 0; i < segments; i++)
                {
                    int next = (i + 1) % segments;
                    AddFlatTriangle(mb, center, ring[i], ring[next], sand, Vector3.up);
                    AddFlatTriangle(mb, ring[i], lowerRing[i], lowerRing[next], wetStone,
                        new Vector3(ring[i].x - cx, 0f, ring[i].z - cz));
                    AddFlatTriangle(mb, ring[i], lowerRing[next], ring[next], sandEdge,
                        new Vector3(ring[i].x - cx, 0f, ring[i].z - cz));
                }

                AddRock(mb, new Vector3(cx - radius * 0.35f, topY + 0.1f, cz + radius * 0.2f),
                    new Vector3(0.9f, 0.55f, 0.8f), 0.4f, new Color(0.45f, 0.44f, 0.40f));
                AddRock(mb, new Vector3(cx + radius * 0.42f, topY + 0.05f, cz - radius * 0.1f),
                    new Vector3(0.6f, 0.4f, 0.55f), 2.1f, new Color(0.40f, 0.39f, 0.36f));
            }

            var mesh = mb.ToMesh("river_islands");
            SaveMeshAsset(mesh, "river_islands");
            var go = new GameObject("RiverIslands");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;

            // A few pines braving the sandbars.
            var pinePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ChoppablePineTree.prefab");
            if (pinePrefab != null)
            {
                foreach (float cx in islandX)
                {
                    float cz = RiverCenterZ(cx);
                    var pine = (GameObject)PrefabUtility.InstantiatePrefab(pinePrefab);
                    pine.name = "IslandPine";
                    pine.transform.position = new Vector3(cx + 1.5f, WaterLevel + 0.5f, cz - 1.0f);
                    pine.transform.rotation = Quaternion.Euler(0f, cx * 1.7f, 0f);
                    pine.transform.localScale = Vector3.one * 0.7f;
                    pine.transform.SetParent(root, true);
                }
            }
        }

        private static void BuildPier(Transform root)
        {
            var mb = new MeshBuilder();
            float x = 20.0f;
            // Start the pier at the waterline and run it out over the river.
            float zStart = 354.0f;
            float zEnd = 370.0f;
            float deckY = WaterLevel + 1.2f;
            int segments = 10;

            for (int i = 0; i < segments; i++)
            {
                float z0 = Mathf.Lerp(zStart, zEnd, (float)i / segments);
                float z1 = Mathf.Lerp(zStart, zEnd, (float)(i + 1) / segments);
                AddBox(mb, new Vector3(x, deckY, (z0 + z1) * 0.5f), new Vector3(3.0f, 0.22f, Mathf.Abs(z1 - z0) * 0.92f), 0.0f,
                    i % 2 == 0 ? new Color(0.52f, 0.42f, 0.29f) : new Color(0.46f, 0.37f, 0.26f));

                if (i % 2 == 0)
                {
                    AddBox(mb, new Vector3(x - 1.3f, deckY - 1.2f, z0), new Vector3(0.22f, 2.6f, 0.22f), 0f, new Color(0.33f, 0.27f, 0.19f));
                    AddBox(mb, new Vector3(x + 1.3f, deckY - 1.2f, z0), new Vector3(0.22f, 2.6f, 0.22f), 0f, new Color(0.33f, 0.27f, 0.19f));
                }
            }

            // Crates and a barrel at the pier head.
            AddBox(mb, new Vector3(x - 0.9f, deckY + 0.55f, zStart + 1.0f), new Vector3(0.9f, 0.9f, 0.9f), 0.2f, new Color(0.50f, 0.38f, 0.24f));
            AddCylinder(mb, new Vector3(x + 1.0f, deckY + 0.55f, zStart + 1.0f), 0.42f, 1.1f, new Color(0.38f, 0.34f, 0.28f));

            var mesh = mb.ToMesh("fishing_pier");
            SaveMeshAsset(mesh, "fishing_pier");
            var go = new GameObject("FishingPier");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(x, deckY, (zStart + zEnd) * 0.5f);
            col.size = new Vector3(3.2f, 0.25f, Mathf.Abs(zEnd - zStart));
        }

        // ------------------------------------------------------------------
        // Underwater life and swimming support
        // ------------------------------------------------------------------
        private static void BuildUnderwaterLife()
        {
            var waterRoot = GetOrCreateRoot("Landscape/Water");
            var water = waterRoot.Find("RiverWater");
            if (water != null)
            {
                var volume = water.GetComponent<RiverWaterVolume>();
                if (volume == null) volume = water.gameObject.AddComponent<RiverWaterVolume>();
                volume.Configure(WaterLevel, water.GetComponent<MeshFilter>());
            }

            EnsureUnderwaterSystem();
            BuildRiverbedRocks(waterRoot);
            BuildRiverKelp(waterRoot);
            BuildFishSchools(waterRoot);
        }

        private static void EnsureUnderwaterSystem()
        {
            var system = GameObject.Find("UnderwaterSystem");
            if (system == null) system = new GameObject("UnderwaterSystem");
            if (system.GetComponent<UnderwaterVisuals>() == null)
            {
                system.AddComponent<UnderwaterVisuals>();
            }
        }

        private static void BuildRiverbedRocks(Transform root)
        {
            var existing = root.Find("RiverbedRocks");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var mb = new MeshBuilder();
            System.Random rng = new System.Random(55123);

            for (int i = 0; i < 210; i++)
            {
                float x = -MapHalf + 12.0f + (float)rng.NextDouble() * (MapHalf * 2.0f - 24.0f);
                float zc = RiverCenterZ(x);
                float side = rng.NextDouble() < 0.5 ? -1.0f : 1.0f;
                float z = zc + side * (5.0f + (float)rng.NextDouble() * 27.0f);
                float bed = HeightAt(x, z);
                if (bed > WaterLevel - 0.6f) continue;

                float scale = 0.5f + (float)rng.NextDouble() * 2.3f;
                if (rng.NextDouble() < 0.12f) scale += 1.6f;
                Color color = Color.Lerp(new Color(0.24f, 0.28f, 0.25f), new Color(0.42f, 0.45f, 0.39f),
                    (float)rng.NextDouble());
                if (rng.NextDouble() < 0.35f)
                {
                    color = Color.Lerp(color, new Color(0.30f, 0.42f, 0.26f), 0.35f);
                }

                AddRock(mb, new Vector3(x, bed + scale * 0.12f, z),
                    new Vector3(scale, scale * (0.5f + (float)rng.NextDouble() * 0.7f), scale),
                    (float)rng.NextDouble() * 360.0f, color);
            }

            var mesh = mb.ToMesh("riverbed_rocks");
            SaveMeshAsset(mesh, "riverbed_rocks");
            var go = new GameObject("RiverbedRocks");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void BuildRiverKelp(Transform root)
        {
            var existing = root.Find("RiverKelp");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            System.Random rng = new System.Random(9031);

            // Tall swaying kelp beds near the banks.
            for (float x = -MapHalf + 10.0f; x <= MapHalf - 10.0f; x += 4.5f)
            {
                if (rng.NextDouble() > 0.68) continue;

                float zc = RiverCenterZ(x);
                float side = rng.NextDouble() < 0.5 ? -1.0f : 1.0f;
                float z = zc + side * (5.0f + (float)rng.NextDouble() * 22.0f);

                int blades = 4 + rng.Next(5);
                for (int b = 0; b < blades; b++)
                {
                    float bx = x + ((float)rng.NextDouble() - 0.5f) * 4.0f;
                    float bz = z + ((float)rng.NextDouble() - 0.5f) * 4.0f;
                    float bedY = HeightAt(bx, bz);
                    float depth = WaterLevel - bedY;
                    if (depth < 1.2f) continue;

                    float height = Mathf.Min(depth - 0.35f, 1.8f + (float)rng.NextDouble() * 4.0f);
                    if (height < 0.9f) continue;

                    AddKelpBlade(verts, colors, uvs, tris, new Vector3(bx, bedY - 0.05f, bz), height,
                        (float)rng.NextDouble() * Mathf.PI * 2.0f,
                        0.20f + (float)rng.NextDouble() * 0.18f,
                        new Color(0.15f, 0.26f, 0.11f), new Color(0.50f, 0.72f, 0.30f), 6, rng);
                }
            }

            // Short grass carpet so the riverbed stops reading as bare polygons.
            for (float x = -MapHalf + 6.0f; x <= MapHalf - 6.0f; x += 2.2f)
            {
                if (rng.NextDouble() > 0.55) continue;

                int tufts = 1 + rng.Next(3);
                for (int tuft = 0; tuft < tufts; tuft++)
                {
                    float tx = x + ((float)rng.NextDouble() - 0.5f) * 2.2f;
                    float zc = RiverCenterZ(tx);
                    float tz = zc + ((float)rng.NextDouble() - 0.5f) * 58.0f;
                    float bedY = HeightAt(tx, tz);
                    if (WaterLevel - bedY < 0.8f) continue;

                    float height = 0.25f + (float)rng.NextDouble() * 0.7f;
                    AddKelpBlade(verts, colors, uvs, tris, new Vector3(tx, bedY - 0.03f, tz), height,
                        (float)rng.NextDouble() * Mathf.PI * 2.0f,
                        0.10f + (float)rng.NextDouble() * 0.10f,
                        new Color(0.20f, 0.36f, 0.14f), new Color(0.52f, 0.74f, 0.30f), 3, rng);
                }
            }

            var mesh = new Mesh { name = "river_kelp" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            SaveMeshAsset(mesh, "river_kelp");

            var go = new GameObject("RiverKelp");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = KelpMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void AddKelpBlade(List<Vector3> verts, List<Color> colors, List<Vector2> uvs,
            List<int> tris, Vector3 basePosition, float height, float yaw, float width,
            Color rootColor, Color tipColor, int segments, System.Random rng)
        {
            Vector3 right = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Vector3 bendDir = new Vector3(Mathf.Cos(yaw + 1.7f), 0f, Mathf.Sin(yaw + 1.7f));
            float bend = 0.15f + (float)rng.NextDouble() * 0.85f;
            int start = verts.Count;

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector3 center = basePosition + Vector3.up * (height * t) + bendDir * (bend * t * t);
                float w = width * (1.0f - 0.75f * t);

                verts.Add(center - right * (w * 0.5f));
                verts.Add(center + right * (w * 0.5f));

                Color c = Color.Lerp(rootColor, tipColor, t).linear;
                colors.Add(c);
                colors.Add(c);
                uvs.Add(new Vector2(0f, t));
                uvs.Add(new Vector2(1f, t));

                if (i < segments)
                {
                    int a = start + i * 2;
                    tris.Add(a);
                    tris.Add(a + 1);
                    tris.Add(a + 2);
                    tris.Add(a + 1);
                    tris.Add(a + 3);
                    tris.Add(a + 2);
                }
            }
        }

        private static void BuildFishSchools(Transform root)
        {
            var existing = root.Find("RiverFish");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var go = new GameObject("RiverFish");
            go.transform.SetParent(root, false);
            go.AddComponent<RiverFishSchool>();
        }

        // ------------------------------------------------------------------
        // Roads and bridge
        // ------------------------------------------------------------------
        private static void BuildRoadMeshes()
        {
            var root = GetOrCreateRoot("Landscape/Roads");
            var mb = new MeshBuilder();

            foreach (var road in Roads)
            {
                if (road.Samples.Count < 2) continue;
                if (road.Name == "BridgeRoad") continue;

                BuildRoadRibbon(mb, road, 0.10f + Roads.IndexOf(road) * 0.02f);
            }

            var mesh = mb.ToMesh("roads_combined");
            SaveMeshAsset(mesh, "roads_combined");
            var go = new GameObject("DirtRoads");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = RoadMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static void BuildRoadRibbon(MeshBuilder mb, RoadDef road, float yOffset)
        {
            int count = road.Samples.Count;
            float halfWidth = road.Width * 0.5f;
            int previousRow = -1;

            for (int i = 0; i < count; i++)
            {
                var s = road.Samples[i];
                if (s.IsBridge)
                {
                    previousRow = -1;
                    continue;
                }

                Vector2 forward;
                if (i == 0) forward = new Vector2(road.Samples[1].X - s.X, road.Samples[1].Z - s.Z);
                else if (i == count - 1) forward = new Vector2(s.X - road.Samples[i - 1].X, s.Z - road.Samples[i - 1].Z);
                else forward = new Vector2(road.Samples[i + 1].X - road.Samples[i - 1].X, road.Samples[i + 1].Z - road.Samples[i - 1].Z);
                forward.Normalize();
                Vector2 right = new Vector2(-forward.y, forward.x);

                float y = HeightAt(s.X, s.Z) + yOffset;
                float skirtY = y - 0.85f;

                Color edge = new Color(0.40f, 0.34f, 0.24f);
                Color center = new Color(0.62f, 0.53f, 0.38f);
                Color side = new Color(0.31f, 0.27f, 0.20f);

                int row = mb.Vertices.Count;
                AddRoadVertex(mb, s, right, -halfWidth, y, edge);
                AddRoadVertex(mb, s, right, -halfWidth * 0.62f, y, center);
                AddRoadVertex(mb, s, right, halfWidth * 0.62f, y, center);
                AddRoadVertex(mb, s, right, halfWidth, y, edge);
                AddRoadVertex(mb, s, right, -halfWidth, skirtY, side);
                AddRoadVertex(mb, s, right, halfWidth, skirtY, side);

                if (previousRow >= 0)
                {
                    // Top surface (three strips).
                    mb.AddQuad(previousRow + 0, previousRow + 1, row + 1, row + 0);
                    mb.AddQuad(previousRow + 1, previousRow + 2, row + 2, row + 1);
                    mb.AddQuad(previousRow + 2, previousRow + 3, row + 3, row + 2);
                    // Side skirts.
                    mb.AddQuad(previousRow + 0, previousRow + 4, row + 4, row + 0);
                    mb.AddQuad(previousRow + 3, row + 3, row + 5, previousRow + 5);
                }

                previousRow = row;
            }
        }

        private static void AddRoadVertex(MeshBuilder mb, RoadSample s, Vector2 right, float offset, float y, Color color)
        {
            mb.AddVertex(new Vector3(s.X + right.x * offset, y, s.Z + right.y * offset), color);
        }

        private static void BuildBridge()
        {
            var root = GetOrCreateRoot("Landscape/Water");
            var mb = new MeshBuilder();

            float zc = BridgeZ;
            float halfSpan = 44.0f;
            float deckY = BridgeDeckY;
            float width = 5.2f;
            int planks = 26;

            for (int i = 0; i < planks; i++)
            {
                float z0 = zc - halfSpan + (float)i / planks * halfSpan * 2.0f;
                float z1 = zc - halfSpan + (float)(i + 1) / planks * halfSpan * 2.0f;
                Color plank = i % 3 == 0 ? new Color(0.52f, 0.42f, 0.29f) : new Color(0.45f, 0.36f, 0.25f);
                AddBox(mb, new Vector3(BridgeX, deckY, (z0 + z1) * 0.5f), new Vector3(width, 0.20f, Mathf.Abs(z1 - z0) * 0.90f), 0f, plank);
            }

            // Beams under the deck.
            AddBox(mb, new Vector3(BridgeX, deckY - 0.32f, zc), new Vector3(width + 0.6f, 0.35f, halfSpan * 2.0f), 0f, new Color(0.34f, 0.27f, 0.19f));

            // Rail posts and handrails.
            for (float z = zc - halfSpan + 2.0f; z <= zc + halfSpan - 2.0f; z += 4.0f)
            {
                AddBox(mb, new Vector3(BridgeX - width * 0.5f + 0.18f, deckY + 0.70f, z), new Vector3(0.20f, 1.40f, 0.20f), 0f, new Color(0.36f, 0.29f, 0.21f));
                AddBox(mb, new Vector3(BridgeX + width * 0.5f - 0.18f, deckY + 0.70f, z), new Vector3(0.20f, 1.40f, 0.20f), 0f, new Color(0.36f, 0.29f, 0.21f));
            }
            AddBox(mb, new Vector3(BridgeX - width * 0.5f + 0.18f, deckY + 1.35f, zc), new Vector3(0.16f, 0.18f, halfSpan * 2.0f - 2.0f), 0f, new Color(0.45f, 0.36f, 0.25f));
            AddBox(mb, new Vector3(BridgeX + width * 0.5f - 0.18f, deckY + 1.35f, zc), new Vector3(0.16f, 0.18f, halfSpan * 2.0f - 2.0f), 0f, new Color(0.45f, 0.36f, 0.25f));

            // Piers down into the river.
            for (float z = zc - 26.0f; z <= zc + 26.0f; z += 26.0f)
            {
                AddBox(mb, new Vector3(BridgeX - 2.0f, deckY - 4.0f, z), new Vector3(0.40f, 8.0f, 0.40f), 0f, new Color(0.30f, 0.25f, 0.18f));
                AddBox(mb, new Vector3(BridgeX + 2.0f, deckY - 4.0f, z), new Vector3(0.40f, 8.0f, 0.40f), 0f, new Color(0.30f, 0.25f, 0.18f));
                AddBox(mb, new Vector3(BridgeX, deckY - 2.0f, z), new Vector3(width + 1.0f, 0.28f, 0.35f), 0f, new Color(0.33f, 0.27f, 0.19f));
            }

            var mesh = mb.ToMesh("wooden_bridge");
            SaveMeshAsset(mesh, "wooden_bridge");

            var go = new GameObject("WoodenBridge");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            var deck = go.AddComponent<BoxCollider>();
            deck.center = new Vector3(BridgeX, deckY - 0.05f, zc);
            deck.size = new Vector3(width, 0.4f, halfSpan * 2.0f);

            // Approach road ribbons for the bridge span.
            var mbRoad = new MeshBuilder();
            foreach (var road in Roads)
            {
                if (road.Name != "BridgeRoad") continue;
                BuildRoadRibbon(mbRoad, road, 0.09f);
            }
            if (mbRoad.Vertices.Count > 0)
            {
                var roadMesh = mbRoad.ToMesh("bridge_approaches");
                SaveMeshAsset(roadMesh, "bridge_approaches");
                var roadGo = new GameObject("BridgeApproaches");
                roadGo.transform.SetParent(root, false);
                roadGo.AddComponent<MeshFilter>().sharedMesh = roadMesh;
                var roadMr = roadGo.AddComponent<MeshRenderer>();
                roadMr.sharedMaterial = RoadMaterial;
                roadMr.shadowCastingMode = ShadowCastingMode.Off;
                roadMr.receiveShadows = true;
            }
        }

        // ------------------------------------------------------------------
        // Town / gas station
        // ------------------------------------------------------------------
        private static void BuildTown()
        {
            var root = GetOrCreateRoot("Landscape/Props");
            var mb = new MeshBuilder();

            float padY = 8.7f;
            AddBox(mb, new Vector3(GasCenter.x, padY, GasCenter.y), new Vector3(30f, 0.35f, 22f), 0f, new Color(0.42f, 0.42f, 0.40f));
            AddBox(mb, new Vector3(GasCenter.x, padY + 0.02f, GasCenter.y), new Vector3(26f, 0.06f, 18f), 0f, new Color(0.47f, 0.47f, 0.45f));

            // Canopy.
            Vector3 canopy = new Vector3(GasCenter.x, padY, GasCenter.y);
            AddBox(mb, new Vector3(canopy.x, padY + 5.4f, canopy.z), new Vector3(14f, 0.50f, 10f), 0f, new Color(0.53f, 0.28f, 0.22f));
            AddBox(mb, new Vector3(canopy.x, padY + 5.0f, canopy.z + 5.2f), new Vector3(14f, 0.8f, 0.35f), 0f, new Color(0.40f, 0.22f, 0.18f));
            foreach (var corner in new[]
            {
                new Vector3(-5.6f, 0f, -3.6f),
                new Vector3(5.6f, 0f, -3.6f),
                new Vector3(-5.6f, 0f, 3.6f),
                new Vector3(5.6f, 0f, 3.6f)
            })
            {
                AddBox(mb, new Vector3(canopy.x + corner.x, padY + 2.7f, canopy.z + corner.z), new Vector3(0.35f, 5.4f, 0.35f), 0f, new Color(0.38f, 0.37f, 0.34f));
            }

            // Pumps.
            for (int i = -1; i <= 1; i += 2)
            {
                Vector3 pump = new Vector3(canopy.x + i * 2.6f, padY + 0.9f, canopy.z + 0.4f);
                AddBox(mb, pump, new Vector3(0.85f, 1.7f, 0.55f), 0f, new Color(0.58f, 0.54f, 0.46f));
                AddBox(mb, pump + new Vector3(0f, 0.45f, -0.30f), new Vector3(0.55f, 0.45f, 0.06f), 0f, new Color(0.12f, 0.13f, 0.12f));
            }

            // Shop.
            Vector3 shop = new Vector3(GasCenter.x + 8.5f, padY + 1.9f, GasCenter.y + 5.6f);
            AddBox(mb, shop, new Vector3(9f, 3.8f, 6f), 0f, new Color(0.47f, 0.43f, 0.35f));
            AddGableRoof(mb, new Vector3(shop.x, padY + 3.8f, shop.z), new Vector3(10f, 1.3f, 7f), 0f, new Color(0.30f, 0.24f, 0.20f));
            AddBox(mb, new Vector3(shop.x - 2.3f, shop.y - 0.7f, shop.z - 3.03f), new Vector3(1.4f, 2.2f, 0.08f), 0f, new Color(0.17f, 0.18f, 0.16f));
            AddBox(mb, new Vector3(shop.x + 1.6f, shop.y + 0.2f, shop.z - 3.03f), new Vector3(2.8f, 1.1f, 0.08f), 0f, new Color(0.14f, 0.19f, 0.20f));

            // Tall sign.
            AddBox(mb, new Vector3(GasCenter.x - 14.5f, padY + 3.6f, GasCenter.y - 7.0f), new Vector3(0.28f, 7.2f, 0.28f), 0f, new Color(0.33f, 0.31f, 0.28f));
            AddBox(mb, new Vector3(GasCenter.x - 14.5f, padY + 7.3f, GasCenter.y - 7.0f), new Vector3(4.0f, 1.7f, 0.22f), 0f, new Color(0.56f, 0.26f, 0.20f));

            // Abandoned car under the canopy.
            BuildCar(mb, new Vector3(GasCenter.x + 1.8f, padY + 0.30f, GasCenter.y - 3.1f), 28f);

            // Ruined houses of the little town.
            BuildRuin(mb, new Vector3(-402f, 8.5f, -62f), 0f, new Vector3(7.5f, 3.2f, 6.0f), new Color(0.43f, 0.38f, 0.30f), true);
            BuildRuin(mb, new Vector3(-382f, 8.5f, -108f), 18f, new Vector3(8.0f, 3.5f, 6.5f), new Color(0.40f, 0.36f, 0.29f), false);
            BuildRuin(mb, new Vector3(-422f, 8.5f, -98f), -12f, new Vector3(6.5f, 2.8f, 5.5f), new Color(0.38f, 0.35f, 0.29f), true);

            // A few barrels and crates.
            AddCylinder(mb, new Vector3(GasCenter.x - 11.5f, padY + 0.55f, GasCenter.y + 6f), 0.44f, 1.1f, new Color(0.42f, 0.30f, 0.20f));
            AddCylinder(mb, new Vector3(GasCenter.x - 10.4f, padY + 0.55f, GasCenter.y + 6.4f), 0.44f, 1.1f, new Color(0.38f, 0.32f, 0.24f));
            AddBox(mb, new Vector3(GasCenter.x + 11.5f, padY + 0.45f, GasCenter.y - 6.4f), new Vector3(0.9f, 0.9f, 0.9f), 12f, new Color(0.50f, 0.39f, 0.25f));
            AddBox(mb, new Vector3(GasCenter.x + 12.5f, padY + 0.35f, GasCenter.y - 7.2f), new Vector3(0.7f, 0.7f, 0.7f), -8f, new Color(0.47f, 0.37f, 0.24f));

            var mesh = mb.ToMesh("town_gas_station");
            SaveMeshAsset(mesh, "town_gas_station");
            var go = new GameObject("AbandonedGasStation");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void BuildRuin(MeshBuilder mb, Vector3 basePos, float yaw, Vector3 size, Color wallColor, bool missingRoof)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 p = basePos + new Vector3(0f, size.y * 0.5f, 0f);
            AddBox(mb, p, size, yaw, wallColor);

            // Dark interior face to read as an opening.
            Vector3 doorOffset = rot * new Vector3(0f, -size.y * 0.15f, size.z * 0.51f);
            AddBox(mb, p + doorOffset, new Vector3(1.4f, 2.0f, 0.08f), yaw, new Color(0.12f, 0.12f, 0.11f));

            if (!missingRoof)
            {
                AddGableRoof(mb, basePos + new Vector3(0f, size.y, 0f), new Vector3(size.x + 0.8f, 1.2f, size.z + 0.8f), yaw, new Color(0.29f, 0.23f, 0.19f));
            }
            else
            {
                // Exposed beams on the roofless ruin.
                AddBox(mb, p + rot * new Vector3(0f, size.y * 0.55f, -size.z * 0.35f), new Vector3(size.x * 1.02f, 0.18f, 0.18f), yaw, new Color(0.25f, 0.21f, 0.17f));
            }
        }

        private static void BuildCar(MeshBuilder mb, Vector3 p, float yaw)
        {
            Color body = new Color(0.45f, 0.28f, 0.20f);
            Color dark = new Color(0.18f, 0.18f, 0.17f);
            AddBox(mb, p + new Vector3(0f, 0.55f, 0f), new Vector3(4.3f, 0.8f, 1.9f), yaw, body);
            AddBox(mb, p + new Vector3(-0.4f, 1.25f, 0f), new Vector3(2.1f, 0.9f, 1.7f), yaw, body);
            AddBox(mb, p + new Vector3(-0.4f, 1.27f, 0f), new Vector3(1.8f, 0.65f, 1.72f), yaw, dark);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3[] wheels =
            {
                new Vector3(-1.35f, 0.25f, -0.95f),
                new Vector3(1.35f, 0.25f, -0.95f),
                new Vector3(-1.35f, 0.25f, 0.95f),
                new Vector3(1.35f, 0.25f, 0.95f)
            };
            foreach (var w in wheels)
            {
                AddCylinder(mb, p + rot * w, 0.42f, 0.28f, dark, 8);
            }
        }

        // ------------------------------------------------------------------
        // Rocks / ridge
        // ------------------------------------------------------------------
        private struct RockRecord
        {
            public Vector3 Center;
            public Vector3 Scale;
            public float Yaw;
        }

        private static void BuildRocks()
        {
            var root = GetOrCreateRoot("Landscape/Props");
            var mb = new MeshBuilder();
            var records = new List<RockRecord>();
            System.Random rng = new System.Random(9271);

            // River bank boulders: small and on dry land so they read as scattered
            // stones rather than smooth boulders sitting in the water.
            for (int i = 0; i < 70; i++)
            {
                float x = -MapHalf + 10.0f + (float)rng.NextDouble() * (MapHalf * 2.0f - 20.0f);
                float zc = RiverCenterZ(x);
                float side = rng.NextDouble() < 0.5 ? -1.0f : 1.0f;
                float z = zc + side * (33.0f + (float)rng.NextDouble() * 20.0f);
                float h = HeightAt(x, z);
                if (h < WaterLevel + 0.25f) continue;

                float scale = 0.35f + (float)rng.NextDouble() * 1.1f;
                AddRock(mb, new Vector3(x, h + scale * 0.15f, z),
                    new Vector3(scale, scale * (0.55f + (float)rng.NextDouble() * 0.55f), scale),
                    (float)rng.NextDouble() * 360.0f,
                    Color.Lerp(new Color(0.38f, 0.37f, 0.34f), new Color(0.55f, 0.53f, 0.48f), (float)rng.NextDouble()),
                    records);
            }

            // Mountain scree.
            for (int i = 0; i < 70; i++)
            {
                float x = -220.0f + (float)rng.NextDouble() * 500.0f;
                float z = -470.0f + (float)rng.NextDouble() * 250.0f;
                float h = HeightAt(x, z);
                if (h < 45.0f) continue;
                float scale = 1.2f + (float)rng.NextDouble() * 4.2f;
                AddRock(mb, new Vector3(x, h + scale * 0.1f, z),
                    new Vector3(scale, scale * 0.75f, scale),
                    (float)rng.NextDouble() * 360.0f,
                    Color.Lerp(new Color(0.36f, 0.35f, 0.33f), new Color(0.57f, 0.55f, 0.50f), (float)rng.NextDouble()),
                    records);
            }

            // A handful near the base clearing.
            for (int i = 0; i < 18; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2.0f;
                float r = 24.0f + (float)rng.NextDouble() * 38.0f;
                float x = BaseCenter.x + Mathf.Cos(a) * r;
                float z = BaseCenter.y + Mathf.Sin(a) * r;
                float scale = 0.6f + (float)rng.NextDouble() * 1.5f;
                AddRock(mb, new Vector3(x, HeightAt(x, z) + scale * 0.1f, z),
                    new Vector3(scale, scale * 0.7f, scale), (float)rng.NextDouble() * 360.0f,
                    new Color(0.43f, 0.42f, 0.39f), records);
            }

            // Loose stones and boulders scattered through the open taiga, so the
            // meadows and forest floor read as natural terrain instead of empty
            // green planes. Keep them off roads, water and the immediate camp.
            for (int i = 0; i < 240; i++)
            {
                float x = -MapHalf + 25.0f + (float)rng.NextDouble() * (MapHalf * 2.0f - 50.0f);
                float z = -MapHalf + 25.0f + (float)rng.NextDouble() * (MapHalf * 2.0f - 50.0f);
                float h = HeightAt(x, z);
                if (h < WaterLevel + 0.35f) continue;
                if (Dist2D(x, z, BaseCenter) < 20.0f) continue;
                if (Dist2D(x, z, TownCenter) < 24.0f) continue;
                if (RoadDistance(x, z) < 6.0f) continue;

                float hx = HeightAt(x + 2.0f, z) - HeightAt(x - 2.0f, z);
                float hz = HeightAt(x, z + 2.0f) - HeightAt(x, z - 2.0f);
                if (Mathf.Sqrt(hx * hx + hz * hz) / 4.0f > 0.72f) continue;

                float scale = 0.22f + (float)rng.NextDouble() * (rng.NextDouble() < 0.82 ? 0.65f : 1.8f);
                AddRock(mb, new Vector3(x, h + scale * 0.10f, z),
                    new Vector3(scale, scale * (0.45f + (float)rng.NextDouble() * 0.6f), scale),
                    (float)rng.NextDouble() * 360.0f,
                    Color.Lerp(new Color(0.40f, 0.39f, 0.36f), new Color(0.58f, 0.56f, 0.51f), (float)rng.NextDouble()),
                    records);
            }

            var mesh = mb.ToMesh("landscape_rocks");
            SaveMeshAsset(mesh, "landscape_rocks");
            var go = new GameObject("Boulders");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            // Simple blocky colliders for each boulder. These block the player
            // and let StickProjectile ricochet arrows off stone instead of
            // embedding them in decorative geometry.
            var colliderRoot = new GameObject("RockColliders");
            colliderRoot.transform.SetParent(go.transform, false);
            for (int i = 0; i < records.Count; i++)
            {
                RockRecord rock = records[i];
                var colliderGo = new GameObject("Rock_" + i);
                colliderGo.transform.SetParent(colliderRoot.transform, false);
                colliderGo.transform.position = rock.Center;
                colliderGo.transform.rotation = Quaternion.Euler(0f, rock.Yaw, 0f);

                var box = colliderGo.AddComponent<BoxCollider>();
                box.size = new Vector3(
                    Mathf.Max(0.22f, rock.Scale.x * 2.2f),
                    Mathf.Max(0.20f, rock.Scale.y * 2.0f),
                    Mathf.Max(0.22f, rock.Scale.z * 2.2f));

                colliderGo.AddComponent<RockSurface>();
            }
        }

        private static readonly Vector3[] IcoVertices =
        {
            new Vector3(-1, 1.618034f, 0), new Vector3(1, 1.618034f, 0),
            new Vector3(-1, -1.618034f, 0), new Vector3(1, -1.618034f, 0),
            new Vector3(0, -1, 1.618034f), new Vector3(0, 1, 1.618034f),
            new Vector3(0, -1, -1.618034f), new Vector3(0, 1, -1.618034f),
            new Vector3(1.618034f, 0, -1), new Vector3(1.618034f, 0, 1),
            new Vector3(-1.618034f, 0, -1), new Vector3(-1.618034f, 0, 1)
        };

        private static readonly int[] IcoFaces =
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
            1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
            4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };

        private static void AddFlatTriangle(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Color color, Vector3 facing)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0.0f)
            {
                Vector3 tmp = b;
                b = c;
                c = tmp;
            }
            int i0 = mb.AddVertex(a, color);
            int i1 = mb.AddVertex(b, color);
            int i2 = mb.AddVertex(c, color);
            mb.AddTriangle(i0, i1, i2);
        }

        private static void AddRock(MeshBuilder mb, Vector3 center, Vector3 scale, float yaw, Color color,
            List<RockRecord> records = null)
        {
            if (records != null)
            {
                records.Add(new RockRecord { Center = center, Scale = scale, Yaw = yaw });
            }
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float seed = center.x * 1.37f + center.z * 2.11f + yaw;

            var points = new Vector3[IcoVertices.Length];
            for (int i = 0; i < IcoVertices.Length; i++)
            {
                Vector3 v = IcoVertices[i].normalized;
                float n = ValueNoise(v.x * 3.1f + seed, v.z * 3.1f - seed);
                v *= 0.78f + n * 0.42f;
                v = Vector3.Scale(v, scale);
                points[i] = center + rot * v;
            }

            // Each face gets its own vertices so the rock keeps the faceted
            // low-poly reading instead of turning into a smooth grey blob.
            for (int i = 0; i < IcoFaces.Length; i += 3)
            {
                Vector3 pa = points[IcoFaces[i]];
                Vector3 pb = points[IcoFaces[i + 1]];
                Vector3 pc = points[IcoFaces[i + 2]];
                Vector3 faceCenter = (pa + pb + pc) / 3.0f;
                float shade = 0.92f + 0.16f * Hash01(Mathf.RoundToInt(faceCenter.x * 3.7f),
                    Mathf.RoundToInt(faceCenter.z * 3.1f));
                Color faceColor = new Color(color.r * shade, color.g * shade, color.b * shade, 1.0f);
                AddFlatTriangle(mb, pa, pb, pc, faceColor, faceCenter - center);
            }
        }

        // ------------------------------------------------------------------
        // Meadows, flower patches and bushes
        // ------------------------------------------------------------------
        private static void BuildMeadowsAndBushes()
        {
            var root = GetOrCreateRoot("Landscape/Vegetation");
            ClearChildren(root);
            var flowers = new MeshBuilder();
            var bushes = new MeshBuilder();
            System.Random rng = new System.Random(48151);

            Color stemColor = new Color(0.20f, 0.36f, 0.14f);
            Color[] petalPalettes =
            {
                new Color(0.93f, 0.91f, 0.82f),   // white
                new Color(0.95f, 0.82f, 0.24f),   // yellow
                new Color(0.86f, 0.48f, 0.66f),   // pink
                new Color(0.56f, 0.55f, 0.90f),   // blue-violet
                new Color(0.92f, 0.56f, 0.22f)    // orange
            };

            // Hand-placed meadows around the starting camp and along the roads
            // keep the first minutes of play from looking empty.
            Vector2[] anchors =
            {
                new Vector2(418.0f, 244.0f), new Vector2(340.0f, 252.0f),
                new Vector2(414.0f, 168.0f), new Vector2(330.0f, 150.0f),
                new Vector2(280.0f, 205.0f), new Vector2(250.0f, 120.0f),
                new Vector2(160.0f, 95.0f), new Vector2(40.0f, 165.0f),
                new Vector2(-110.0f, 70.0f), new Vector2(-250.0f, 20.0f),
                new Vector2(120.0f, 270.0f), new Vector2(-40.0f, -120.0f),
                // Roadside colour right around the starting camp.
                new Vector2(362.0f, 226.0f), new Vector2(399.0f, 226.0f),
                new Vector2(356.0f, 250.0f), new Vector2(405.0f, 250.0f),
                new Vector2(334.0f, 210.0f), new Vector2(426.0f, 210.0f),
                new Vector2(364.0f, 274.0f), new Vector2(397.0f, 274.0f)
            };

            for (int cluster = 0; cluster < anchors.Length + 26; cluster++)
            {
                Vector2 center;
                if (cluster < anchors.Length)
                {
                    center = anchors[cluster];
                }
                else
                {
                    bool found = false;
                    center = Vector2.zero;
                    for (int attempt = 0; attempt < 50; attempt++)
                    {
                        float x = -MapHalf + 30.0f + (float)rng.NextDouble() * (MapHalf * 2.0f - 60.0f);
                        float z = -MapHalf + 30.0f + (float)rng.NextDouble() * (MapHalf * 2.0f - 60.0f);
                        if (!IsOpenGround(x, z, 4.0f, 0.55f, out _, out _)) continue;
                        center = new Vector2(x, z);
                        found = true;
                        break;
                    }
                    if (!found) continue;
                }

                if (!IsOpenGround(center.x, center.y, 3.0f, 0.55f, out _, out _)) continue;

                Color petal = petalPalettes[rng.Next(petalPalettes.Length)];
                Color accent = petalPalettes[rng.Next(petalPalettes.Length)];
                float radius = 4.5f + (float)rng.NextDouble() * 9.0f;
                int flowerCount = 55 + rng.Next(70);
                for (int i = 0; i < flowerCount; i++)
                {
                    float angle = (float)rng.NextDouble() * Mathf.PI * 2.0f;
                    float distance = Mathf.Sqrt((float)rng.NextDouble()) * radius;
                    float x = center.x + Mathf.Cos(angle) * distance;
                    float z = center.y + Mathf.Sin(angle) * distance;
                    if (!IsOpenGround(x, z, 1.2f, 0.55f, out float h, out _)) continue;

                    Color flowerColor = rng.NextDouble() < 0.18f ? accent : petal;
                    AddFlower(flowers, new Vector3(x, h, z),
                        (float)rng.NextDouble() * 360.0f,
                        0.95f + (float)rng.NextDouble() * 0.65f,
                        flowerColor, stemColor, rng);
                }

                int grassCount = 30 + rng.Next(45);
                for (int i = 0; i < grassCount; i++)
                {
                    float angle = (float)rng.NextDouble() * Mathf.PI * 2.0f;
                    float distance = Mathf.Sqrt((float)rng.NextDouble()) * (radius + 2f);
                    float x = center.x + Mathf.Cos(angle) * distance;
                    float z = center.y + Mathf.Sin(angle) * distance;
                    if (!IsOpenGround(x, z, 0.5f, 0.6f, out float h, out _)) continue;

                    AddGrassTuft(flowers, new Vector3(x, h, z),
                        0.55f + (float)rng.NextDouble() * 0.8f, rng);
                }
            }

            // Sparse flowers through the rest of the meadows so the whole map
            // gets a little colour instead of only the hand-placed patches.
            for (float x = -MapHalf + 25.0f; x < MapHalf - 25.0f; x += 7.0f)
            {
                for (float z = -MapHalf + 25.0f; z < MapHalf - 25.0f; z += 7.0f)
                {
                    if (rng.NextDouble() > 0.20) continue;
                    float mask = Fbm(x * 0.012f + 5.0f, z * 0.012f - 9.0f, 2);
                    if (mask < 0.48f) continue;

                    float px = x + ((float)rng.NextDouble() - 0.5f) * 5.5f;
                    float pz = z + ((float)rng.NextDouble() - 0.5f) * 5.5f;
                    if (!IsOpenGround(px, pz, 1.2f, 0.55f, out float h, out _)) continue;

                    AddFlower(flowers, new Vector3(px, h, pz),
                        (float)rng.NextDouble() * 360.0f,
                        0.85f + (float)rng.NextDouble() * 0.65f,
                        petalPalettes[rng.Next(petalPalettes.Length)], stemColor, rng);
                }
            }

            // Bush clusters: denser at the forest edge and in the meadow belts.
            Color bushDark = new Color(0.12f, 0.24f, 0.09f);
            Color bushMid = new Color(0.17f, 0.33f, 0.12f);
            Color bushLight = new Color(0.26f, 0.44f, 0.17f);

            // A guaranteed ring of shrubs around the starting camp so the
            // clearing does not read as an empty lawn.
            for (int i = 0; i < 18; i++)
            {
                float angle = (float)i / 18f * Mathf.PI * 2.0f + (float)rng.NextDouble() * 0.18f;
                float radius = 26.0f + (float)rng.NextDouble() * 24.0f;
                float x = BaseCenter.x + Mathf.Cos(angle) * radius;
                float z = BaseCenter.y + Mathf.Sin(angle) * radius;
                if (!IsOpenGround(x, z, 3.0f, 0.62f, out float h, out _)) continue;

                Color bushColor = Color.Lerp(bushDark, bushLight, (float)rng.NextDouble());
                AddBush(bushes, new Vector3(x, h, z),
                    0.45f + (float)rng.NextDouble() * 0.55f,
                    bushColor, bushMid, rng);
            }

            for (int cluster = 0; cluster < 230; cluster++)
            {
                float cx = -MapHalf + 25.0f + (float)rng.NextDouble() * (MapHalf * 2.0f - 50.0f);
                float cz = -MapHalf + 25.0f + (float)rng.NextDouble() * (MapHalf * 2.0f - 50.0f);
                if (!IsOpenGround(cx, cz, 3.5f, 0.6f, out _, out _)) continue;
                if (Dist2D(cx, cz, BaseCenter) < 18.0f) continue;

                // Small clearings favour bushes, but lone bushes still appear.
                float density = Fbm(cx * 0.02f + 1.3f, cz * 0.02f - 4.1f, 2);
                int count = density > 0.52f ? 2 + rng.Next(4) : 1 + rng.Next(2);
                for (int i = 0; i < count; i++)
                {
                    float angle = (float)rng.NextDouble() * Mathf.PI * 2.0f;
                    float distance = (float)rng.NextDouble() * 3.2f;
                    float x = cx + Mathf.Cos(angle) * distance;
                    float z = cz + Mathf.Sin(angle) * distance;
                    if (!IsOpenGround(x, z, 2.0f, 0.62f, out float h, out _)) continue;

                    Color bushColor = Color.Lerp(bushDark, bushLight, (float)rng.NextDouble());
                    AddBush(bushes, new Vector3(x, h, z),
                        0.42f + (float)rng.NextDouble() * 0.55f,
                        bushColor, bushMid, rng);
                }
            }

            var flowerMesh = flowers.ToMesh("meadow_flowers");
            SaveMeshAsset(flowerMesh, "meadow_flowers");
            var flowerGo = new GameObject("MeadowFlowers");
            flowerGo.transform.SetParent(root, false);
            flowerGo.AddComponent<MeshFilter>().sharedMesh = flowerMesh;
            var flowerMr = flowerGo.AddComponent<MeshRenderer>();
            flowerMr.sharedMaterial = PropMaterial;
            flowerMr.shadowCastingMode = ShadowCastingMode.Off;
            flowerMr.receiveShadows = true;

            var bushMesh = bushes.ToMesh("meadow_bushes");
            SaveMeshAsset(bushMesh, "meadow_bushes");
            var bushGo = new GameObject("MeadowBushes");
            bushGo.transform.SetParent(root, false);
            bushGo.AddComponent<MeshFilter>().sharedMesh = bushMesh;
            var bushMr = bushGo.AddComponent<MeshRenderer>();
            bushMr.sharedMaterial = PropMaterial;
            bushMr.shadowCastingMode = ShadowCastingMode.Off;
            bushMr.receiveShadows = true;

            // A single 200k-triangle mesh covering the whole map cannot be
            // frustum-culled: if one flower is visible, the entire mesh is
            // submitted. Split into spatial tiles so off-screen meadows cost
            // nothing while the visible geometry stays exactly the same.
            PerimeterMeshChunker.SplitRenderer(flowerGo, 200.0f, "meadow_flowers");
            PerimeterMeshChunker.SplitRenderer(bushGo, 200.0f, "meadow_bushes");

            // Small decorative meshes are invisible past a short distance; culling
            // them removes hundreds of thousands of triangles from the frame.
            if (root.GetComponent<LandscapeDetailCuller>() == null)
            {
                root.gameObject.AddComponent<LandscapeDetailCuller>();
            }
        }

        private static bool IsOpenGround(float x, float z, float roadClearance, float maxSlope,
            out float height, out float slope)
        {
            height = HeightAt(x, z);
            slope = 1.0f;
            if (height < WaterLevel + 0.55f) return false;
            if (Dist2D(x, z, BaseCenter) < 15.0f) return false;
            if (Dist2D(x, z, TownCenter) < 20.0f) return false;
            if (Dist2D(x, z, QuarryCenter) < 12.0f) return false;
            if (RoadDistance(x, z) < roadClearance) return false;

            float hx = HeightAt(x + 1.5f, z) - HeightAt(x - 1.5f, z);
            float hz = HeightAt(x, z + 1.5f) - HeightAt(x, z - 1.5f);
            slope = Mathf.Sqrt(hx * hx + hz * hz) / 3.0f;
            return slope <= maxSlope;
        }

        private static void AddFlower(MeshBuilder mb, Vector3 basePosition, float yaw, float scale,
            Color petalColor, Color stemColor, System.Random rng)
        {
            float height = (0.22f + (float)rng.NextDouble() * 0.22f) * scale;
            float stemRadius = 0.012f * scale;

            // Stem (a tiny box is enough at this scale and keeps the mesh cheap).
            AddBox(mb, basePosition + Vector3.up * (height * 0.5f),
                new Vector3(stemRadius, height, stemRadius), yaw, stemColor);

            // A pair of leaves low on the stem.
            Vector3 leafDir = Quaternion.Euler(0f, yaw + 70.0f, 0f) * Vector3.forward;
            AddFlatTriangle(mb,
                basePosition + Vector3.up * (height * 0.30f),
                basePosition + Vector3.up * (height * 0.42f) + leafDir * (0.05f * scale),
                basePosition + Vector3.up * (height * 0.34f) + leafDir * (0.11f * scale),
                stemColor * 1.15f, Vector3.up);

            // Five flat petals around a small bright centre.
            Vector3 head = basePosition + Vector3.up * height;
            Color centreColor = new Color(0.96f, 0.80f, 0.28f);
            for (int p = 0; p < 5; p++)
            {
                float angle = (yaw + p * 72.0f) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x);
                Vector3 inner = head + dir * (0.012f * scale);
                Vector3 outer = head + dir * (0.105f * scale) + Vector3.up * (0.012f * scale);
                Vector3 left = head + side * (0.042f * scale);
                Vector3 right = head - side * (0.042f * scale);

                AddFlatTriangle(mb, inner, left, outer, petalColor, Vector3.up);
                AddFlatTriangle(mb, inner, outer, right, petalColor * 0.92f, Vector3.up);
            }

            AddBox(mb, head + Vector3.up * 0.012f * scale,
                new Vector3(0.045f * scale, 0.032f * scale, 0.045f * scale), yaw, centreColor);
        }

        private static void AddGrassTuft(MeshBuilder mb, Vector3 basePosition, float scale, System.Random rng)
        {
            Color low = new Color(0.18f, 0.30f, 0.12f);
            Color high = new Color(0.34f, 0.50f, 0.20f);
            for (int blade = 0; blade < 3; blade++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2.0f;
                Vector3 side = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 forward = new Vector3(-side.z, 0f, side.x);
                Vector3 root = basePosition + forward * (((float)rng.NextDouble() - 0.5f) * 0.10f * scale);
                float height = (0.18f + (float)rng.NextDouble() * 0.30f) * scale;
                Vector3 tip = root + Vector3.up * height
                    + side * (((float)rng.NextDouble() - 0.5f) * 0.08f * scale);
                Vector3 left = root - side * (0.035f * scale);
                Vector3 right = root + side * (0.035f * scale);

                AddFlatTriangle(mb, left, right, tip, low, forward);
                AddFlatTriangle(mb, right, left, tip, high, -forward);
            }
        }

        private static void AddBush(MeshBuilder mb, Vector3 basePosition, float radius,
            Color dark, Color mid, System.Random rng)
        {
            int blobs = 2 + rng.Next(3);
            for (int i = 0; i < blobs; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2.0f;
                float distance = (float)rng.NextDouble() * radius * 0.55f;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * distance,
                    radius * (0.35f + (float)rng.NextDouble() * 0.45f),
                    Mathf.Sin(angle) * distance);
                float blob = radius * (0.55f + (float)rng.NextDouble() * 0.40f);
                Color color = Color.Lerp(dark, mid, (float)rng.NextDouble());
                AddRock(mb, basePosition + offset,
                    new Vector3(blob, blob * (0.55f + (float)rng.NextDouble() * 0.25f), blob),
                    (float)rng.NextDouble() * 360.0f, color);
            }

            // A few berry bushes add a small red accent without becoming noisy.
            if (rng.NextDouble() < 0.14)
            {
                int berries = 3 + rng.Next(4);
                Color berryColor = rng.NextDouble() < 0.5f
                    ? new Color(0.62f, 0.10f, 0.12f)
                    : new Color(0.34f, 0.10f, 0.40f);
                for (int i = 0; i < berries; i++)
                {
                    float angle = (float)rng.NextDouble() * Mathf.PI * 2.0f;
                    float distance = (float)rng.NextDouble() * radius * 0.65f;
                    Vector3 p = basePosition
                        + new Vector3(Mathf.Cos(angle) * distance, radius * (0.55f + (float)rng.NextDouble() * 0.45f),
                            Mathf.Sin(angle) * distance);
                    AddBox(mb, p, Vector3.one * (0.045f * radius), 0f, berryColor);
                }
            }
        }

        private static void BuildDistantRidge()
        {
            var root = GetOrCreateRoot("Landscape");
            var mb = new MeshBuilder();
            System.Random rng = new System.Random(1337);

            for (int i = 0; i < 32; i++)
            {
                float angle = (float)i / 32.0f * Mathf.PI * 2.0f + (float)rng.NextDouble() * 0.10f;
                // Leave the southern gap open so the river can run to the horizon.
                if (Mathf.Sin(angle) < -0.55f) continue;

                float radius = 950.0f + (float)rng.NextDouble() * 300.0f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                float height = 70.0f + (float)rng.NextDouble() * 150.0f;
                float baseRadius = 180.0f + (float)rng.NextDouble() * 130.0f;
                int sides = 5;

                Color foot = new Color(0.18f, 0.24f, 0.23f);
                Color peak = new Color(0.28f, 0.35f, 0.37f);
                int apex = mb.AddVertex(new Vector3(x, height, z), peak);
                int center = mb.AddVertex(new Vector3(x, -12.0f, z), foot);
                int ringStart = mb.Vertices.Count;
                for (int s = 0; s < sides; s++)
                {
                    float a = angle + (float)s / sides * Mathf.PI * 2.0f;
                    mb.AddVertex(new Vector3(x + Mathf.Cos(a) * baseRadius, -12.0f, z + Mathf.Sin(a) * baseRadius), foot);
                }
                for (int s = 0; s < sides; s++)
                {
                    int next = (s + 1) % sides;
                    mb.AddTriangle(apex, ringStart + next, ringStart + s);
                    mb.AddTriangle(center, ringStart + next, ringStart + s);
                }
            }

            var mesh = mb.ToMesh("distant_ridge");
            SaveMeshAsset(mesh, "distant_ridge");
            var go = new GameObject("DistantRidge");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // ------------------------------------------------------------------
        // Forest
        // ------------------------------------------------------------------
        private static void BuildForest()
        {
            var forestObj = GameObject.Find("ChoppableForest");
            if (forestObj == null)
            {
                forestObj = new GameObject("ChoppableForest");
            }

            var manager = forestObj.GetComponent<MultiMeshForestManager>();
            if (manager == null) manager = forestObj.AddComponent<MultiMeshForestManager>();

            ClearChildren(forestObj.transform);

            var distantRoot = GameObject.Find("DistantForest");
            if (distantRoot != null) Object.DestroyImmediate(distantRoot);
            var distant = new GameObject("DistantForest");

            // Tall, bare-trunked trees. The old POLYGON pines had branches right
            // at eye height, so walking up to a trunk put the camera inside the
            // needles. These keep the first canopy tier above 5 metres.
            var highTrees = HighCanopyTreeGenerator.EnsureAssets();
            var pineNear = new LodAsset { Mesh = highTrees.PineNear, Material = highTrees.Material };
            var pineFar = new LodAsset { Mesh = highTrees.PineFar, Material = highTrees.Material };
            var spruceNear = new LodAsset { Mesh = highTrees.SpruceNear, Material = highTrees.Material };
            var spruceFar = new LodAsset { Mesh = highTrees.SpruceFar, Material = highTrees.Material };
            var deadNear = LoadLodAsset("Assets/Prefabs/Props/SM_DeadTree.prefab", "LOD0");
            var deadFar = LoadLodAsset("Assets/Prefabs/Props/SM_DeadTree.prefab", "LOD1");
            var amberClusterMesh = LoadModelMesh("Assets/Art/Models/Landscape/SM_SporeAmberClusters.fbx");
            var fallingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ChoppablePineTree.prefab");

            Material atlas = highTrees.Material;
            if (pineNear == null || pineFar == null || spruceNear == null || spruceFar == null || atlas == null)
            {
                Debug.LogError("[PerimeterLandscapeBuilder] High-canopy tree assets could not be generated; forest skipped.");
                return;
            }

            atlas.enableInstancing = true;
            EditorUtility.SetDirty(atlas);
            if (AmberMaterial != null)
            {
                AmberMaterial.enableInstancing = true;
                EditorUtility.SetDirty(AmberMaterial);
            }

            var greenConfig = new ForestChunkLodConfig
            {
                nearPineMesh = pineNear.Mesh,
                nearPineMaterial = pineNear.Material != null ? pineNear.Material : atlas,
                nearPineScale = 1.0f,
                nearSpruceMesh = spruceNear.Mesh,
                nearSpruceMaterial = spruceNear.Material != null ? spruceNear.Material : atlas,
                nearSpruceScale = 1.0f,
                farPineMesh = pineFar.Mesh,
                farPineMaterial = pineFar.Material != null ? pineFar.Material : atlas,
                farPineScale = 1.0f,
                farSpruceMesh = spruceFar.Mesh,
                farSpruceMaterial = spruceFar.Material != null ? spruceFar.Material : atlas,
                farSpruceScale = 1.0f,
                nearDistance = 120.0f,
                nearHysteresis = 10.0f
            };

            var sporeConfig = new ForestChunkLodConfig
            {
                nearPineMesh = deadNear != null ? deadNear.Mesh : null,
                nearPineMaterial = deadNear != null && deadNear.Material != null ? deadNear.Material : atlas,
                nearPineScale = 2.40f,
                nearSpruceMesh = null,
                nearSpruceMaterial = null,
                nearSpruceScale = 1.0f,
                nearExtraMesh = amberClusterMesh,
                nearExtraMaterial = AmberMaterial,
                nearExtraScale = 1.0f,
                farPineMesh = deadFar != null ? deadFar.Mesh : null,
                farPineMaterial = deadFar != null && deadFar.Material != null ? deadFar.Material : atlas,
                farPineScale = 2.40f,
                farSpruceMesh = null,
                farSpruceMaterial = null,
                farSpruceScale = 1.0f,
                nearDistance = 130.0f,
                nearHysteresis = 10.0f
            };

            if (amberClusterMesh == null)
            {
                Debug.LogWarning("[PerimeterLandscapeBuilder] Spore amber cluster FBX missing; near spore trees will have no amber clusters.");
            }

            var greenChunkData = new Dictionary<Vector2Int, ForestChunkData>();
            var purpleChunkData = new Dictionary<Vector2Int, ForestChunkData>();
            var regionGreen = new Dictionary<Vector2Int, List<Matrix4x4>>();
            var regionPurple = new Dictionary<Vector2Int, List<Matrix4x4>>();
            int totalGreen = 0;
            int totalPurple = 0;
            int silhouetteCounter = 0;

            for (int cx = 0; cx < 10; cx++)
            {
                for (int cz = 0; cz < 10; cz++)
                {
                    var rng = new System.Random(7717 + cx * 73 + cz * 179);
                    var green = new ForestChunkData();
                    var purple = new ForestChunkData();

                    float xStart = -MapHalf + cx * 100.0f;
                    float zStart = -MapHalf + cz * 100.0f;
                    const float step = 5.2f;

                    for (float lx = 2.0f; lx < 98.0f; lx += step)
                    {
                        for (float lz = 2.0f; lz < 98.0f; lz += step)
                        {
                            float x = xStart + lx + ((float)rng.NextDouble() - 0.5f) * 4.6f;
                            float z = zStart + lz + ((float)rng.NextDouble() - 0.5f) * 4.6f;

                            if (!TryPlaceTree(x, z, rng)) continue;

                            bool isPurple = Dist2D(x, z, SporeCenter) < 78.0f;
                            float chance = 0.60f + 0.28f * Fbm(x * 0.008f + 2.0f, z * 0.008f - 4.0f, 2);
                            if (isPurple) chance = 0.68f;
                            if (Dist2D(x, z, BaseCenter) < 82.0f) chance = 0.78f;
                            if ((float)rng.NextDouble() > chance) continue;

                            float scale = 0.78f + (float)rng.NextDouble() * 0.55f;
                            float y = HeightAt(x, z) - 0.12f;
                            var matrix = Matrix4x4.TRS(
                                new Vector3(x, y, z),
                                Quaternion.Euler(0f, (float)rng.NextDouble() * 360.0f, 0f),
                                Vector3.one * scale);

                            if (isPurple)
                            {
                                purple.Matrices.Add(matrix);
                                purple.Spruce.Add(false);
                            }
                            else
                            {
                                green.Matrices.Add(matrix);
                                // 62% pine / 38% spruce, matching the reference mix.
                                green.Spruce.Add((float)rng.NextDouble() < 0.38f);
                            }

                            // Every second tree gets a cheap distant silhouette.
                            silhouetteCounter++;
                            if (silhouetteCounter % 2 == 0)
                            {
                                int rx = cx / 2;
                                int rz = cz / 2;
                                var regionKey = new Vector2Int(rx, rz);
                                var dict = isPurple ? regionPurple : regionGreen;
                                if (!dict.TryGetValue(regionKey, out var regionList))
                                {
                                    regionList = new List<Matrix4x4>();
                                    dict[regionKey] = regionList;
                                }
                                regionList.Add(matrix);
                            }
                        }
                    }

                    if (green.Matrices.Count > 0)
                    {
                        greenChunkData[new Vector2Int(cx, cz)] = green;
                        totalGreen += green.Matrices.Count;
                    }
                    if (purple.Matrices.Count > 0)
                    {
                        purpleChunkData[new Vector2Int(cx, cz)] = purple;
                        totalPurple += purple.Matrices.Count;
                    }
                }
            }

            // Create GPU-instanced chunks.
            foreach (var kvp in greenChunkData)
            {
                CreateForestChunk(forestObj.transform, kvp.Key, kvp.Value, greenConfig, fallingPrefab, "Chunk");
            }

            GameObject sporeRoot = null;
            // Rebuilt each run; old spore roots are not children of ChoppableForest,
            // so clear every previous one to avoid stacked duplicate spore chunks.
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root != null && root.name == "SporeForest")
                {
                    Object.DestroyImmediate(root);
                }
            }

            if (totalPurple > 0)
            {
                sporeRoot = new GameObject("SporeForest");
                foreach (var kvp in purpleChunkData)
                {
                    CreateForestChunk(sporeRoot.transform, kvp.Key, kvp.Value, sporeConfig, fallingPrefab, "SporeChunk");
                }
            }

            // Build 5x5 distant silhouette regions.
            var allRegions = new HashSet<Vector2Int>();
            foreach (var k in regionGreen.Keys) allRegions.Add(k);
            foreach (var k in regionPurple.Keys) allRegions.Add(k);

            foreach (var region in allRegions)
            {
                var mb = new MeshBuilder();
                if (regionGreen.TryGetValue(region, out var gList))
                {
                    foreach (var m in gList) AddSilhouetteTree(mb, m, new Color(0.18f, 0.28f, 0.14f), new Color(0.30f, 0.43f, 0.20f));
                }
                if (regionPurple.TryGetValue(region, out var pList))
                {
                    foreach (var m in pList) AddSilhouetteTree(mb, m, new Color(0.16f, 0.20f, 0.09f), new Color(0.56f, 0.29f, 0.07f));
                }
                if (mb.Vertices.Count == 0) continue;

                var regionCenter = new Vector3(-450.0f + region.x * 200.0f + 100.0f, 25.0f, -450.0f + region.y * 200.0f + 100.0f);
                // The builder accumulates world-space geometry; move it into the
                // region's local space BEFORE saving the mesh asset.
                for (int i = 0; i < mb.Vertices.Count; i++)
                {
                    mb.Vertices[i] -= regionCenter;
                }

                var mesh = mb.ToMesh($"forest_silhouette_{region.x}_{region.y}");
                SaveMeshAsset(mesh, $"forest_silhouette_{region.x}_{region.y}");

                var go = new GameObject($"ForestRegion_{region.x}_{region.y}");
                go.transform.SetParent(distant.transform, false);
                go.transform.position = regionCenter;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = DistantForestMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                var silhouette = go.AddComponent<DistantForestSilhouette>();
                silhouette.Configure(mr, 230.0f, 195.0f);
            }

            Debug.Log($"[PerimeterLandscapeBuilder] Forest: {totalGreen} green + {totalPurple} spore trees.");
        }

        private static Mesh CreateLowPolyPineMesh(bool spore = false)
        {
            var mb = new MeshBuilder();

            Color trunkBottom = spore ? new Color(0.20f, 0.12f, 0.24f) : new Color(0.26f, 0.18f, 0.12f);
            Color trunkTop = spore ? new Color(0.26f, 0.16f, 0.32f) : new Color(0.33f, 0.24f, 0.16f);
            AddTaperedTrunk(mb, 0.0f, 4.0f, 0.42f, 0.26f, 8, trunkBottom, trunkTop);

            Color canopyDark = spore ? new Color(0.20f, 0.08f, 0.30f) : new Color(0.12f, 0.23f, 0.09f);
            Color canopyMid = spore ? new Color(0.28f, 0.12f, 0.40f) : new Color(0.18f, 0.31f, 0.12f);
            Color canopyLight = spore ? new Color(0.40f, 0.20f, 0.54f) : new Color(0.28f, 0.43f, 0.17f);

            AddPineTier(mb, 2.0f, 5.0f, 3.2f, 8, canopyDark, canopyMid);
            AddPineTier(mb, 4.8f, 4.6f, 2.7f, 8, canopyDark, canopyMid);
            AddPineTier(mb, 7.1f, 4.2f, 2.0f, 8, canopyMid, canopyLight);
            AddPineTier(mb, 9.2f, 3.6f, 1.25f, 8, canopyMid, canopyLight);

            string meshName = spore ? "pine_tree_lowpoly_spore" : "pine_tree_lowpoly";
            var mesh = mb.ToMesh(meshName);
            SaveMeshAsset(mesh, meshName);
            return mesh;
        }

        private static void AddTaperedTrunk(MeshBuilder mb, float baseY, float height, float bottomRadius, float topRadius,
            int sides, Color bottomColor, Color topColor)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = (float)i / sides * Mathf.PI * 2.0f;
                float a1 = (float)(i + 1) / sides * Mathf.PI * 2.0f;

                Vector3 b0 = new Vector3(Mathf.Cos(a0) * bottomRadius, baseY, Mathf.Sin(a0) * bottomRadius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * bottomRadius, baseY, Mathf.Sin(a1) * bottomRadius);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * topRadius, baseY + height, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * topRadius, baseY + height, Mathf.Sin(a1) * topRadius);

                int i0 = mb.AddVertex(b0, bottomColor);
                int i1 = mb.AddVertex(t0, topColor);
                int i2 = mb.AddVertex(t1, topColor);
                mb.AddTriangle(i0, i1, i2);

                i0 = mb.AddVertex(b0, bottomColor);
                i1 = mb.AddVertex(t1, topColor);
                i2 = mb.AddVertex(b1, bottomColor);
                mb.AddTriangle(i0, i1, i2);
            }

            Vector3 bottomCenter = new Vector3(0f, baseY, 0f);
            Vector3 topCenter = new Vector3(0f, baseY + height, 0f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = (float)i / sides * Mathf.PI * 2.0f;
                float a1 = (float)(i + 1) / sides * Mathf.PI * 2.0f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * bottomRadius, baseY, Mathf.Sin(a0) * bottomRadius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * bottomRadius, baseY, Mathf.Sin(a1) * bottomRadius);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * topRadius, baseY + height, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * topRadius, baseY + height, Mathf.Sin(a1) * topRadius);

                int c = mb.AddVertex(bottomCenter, bottomColor * 0.7f);
                int i0 = mb.AddVertex(b0, bottomColor);
                int i1 = mb.AddVertex(b1, bottomColor);
                mb.AddTriangle(c, i0, i1);

                c = mb.AddVertex(topCenter, topColor);
                i0 = mb.AddVertex(t1, topColor);
                i1 = mb.AddVertex(t0, topColor);
                mb.AddTriangle(c, i0, i1);
            }
        }

        private static void AddPineTier(MeshBuilder mb, float baseY, float height, float radius, int sides,
            Color bottomColor, Color topColor)
        {
            Vector3 apex = new Vector3(0f, baseY + height, 0f);

            for (int i = 0; i < sides; i++)
            {
                float a0 = (float)i / sides * Mathf.PI * 2.0f;
                float a1 = (float)(i + 1) / sides * Mathf.PI * 2.0f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, baseY, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, baseY, Mathf.Sin(a1) * radius);

                // Flat-shaded side triangle, outward-facing winding.
                int i0 = mb.AddVertex(apex, topColor);
                int i1 = mb.AddVertex(p1, bottomColor);
                int i2 = mb.AddVertex(p0, bottomColor);
                mb.AddTriangle(i0, i1, i2);

                // Close the tier from below with a shallow recessed funnel so
                // the canopy is opaque when seen from underneath without the
                // flat "stacked plates" silhouette a horizontal lid gives.
                float funnelDepth = Mathf.Max(0.18f, height * 0.20f);
                int c = mb.AddVertex(new Vector3(0f, baseY + funnelDepth, 0f), bottomColor * 0.70f);
                int b0 = mb.AddVertex(p0, bottomColor * 0.85f);
                int b1 = mb.AddVertex(p1, bottomColor * 0.85f);
                mb.AddTriangle(c, b0, b1);
            }
        }

        private static void ReplacePinePrefabVisual(Mesh mesh, Material material)
        {
            const string prefabPath = "Assets/Prefabs/ChoppablePineTree.prefab";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return;

            var visual = root.transform.Find("LowPolyVisual");
            if (visual == null)
            {
                var go = new GameObject("LowPolyVisual");
                go.transform.SetParent(root.transform, false);
                visual = go.transform;
            }

            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one;

            var mf = visual.GetComponent<MeshFilter>();
            if (mf == null) mf = visual.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = visual.GetComponent<MeshRenderer>();
            if (mr == null) mr = visual.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            // The old prefab used two opaque foliage-card meshes with a white atlas
            // background. Hide them completely and use the low-poly mesh instead.
            foreach (var oldRenderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (oldRenderer.transform != visual)
                {
                    oldRenderer.enabled = false;
                }
            }

            var col = root.GetComponent<CapsuleCollider>();
            if (col != null)
            {
                col.height = 11.5f;
                col.radius = 0.55f;
                col.center = new Vector3(0f, 5.75f, 0f);
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static bool TryPlaceTree(float x, float z, System.Random rng)
        {
            float h = HeightAt(x, z);
            if (h < 4.2f || h > 80.0f) return false;

            float hx = HeightAt(x + 2.0f, z) - HeightAt(x - 2.0f, z);
            float hz = HeightAt(x, z + 2.0f) - HeightAt(x, z - 2.0f);
            float slope = Mathf.Sqrt(hx * hx + hz * hz) / 4.0f;
            if (slope > 0.62f) return false;

            if (Dist2D(x, z, BaseCenter) < 55.0f) return false;
            if (Dist2D(x, z, TownCenter) < 72.0f) return false;
            if (Dist2D(x, z, QuarryCenter) < 18.0f) return false;
            if (Dist2D(x, z, GroveCenter) < 15.0f) return false;
            if (Dist2D(x, z, SporeCenter) < 16.0f) return false;

            if (RoadDistance(x, z) < 5.5f) return false;

            float dSpore = Dist2D(x, z, SporeCenter);
            if (dSpore > 110.0f)
            {
                float meadow = Fbm(x * 0.006f + 7.1f, z * 0.006f - 2.3f, 3);
                if (meadow > 0.58f && rng.NextDouble() < 0.72) return false;
            }

            return true;
        }

        private static float RoadDistance(float x, float z)
        {
            int gx = GridCoord(x);
            int gz = GridCoord(z);
            float best = float.MaxValue;
            for (int ox = -1; ox <= 1; ox++)
            {
                for (int oz = -1; oz <= 1; oz++)
                {
                    if (!RoadGrid.TryGetValue(GridKey(gx + ox, gz + oz), out var list)) continue;
                    for (int k = 0; k < list.Count; k++)
                    {
                        var s = RoadSamples[list[k]];
                        float dx = x - s.X;
                        float dz = z - s.Z;
                        float d = Mathf.Sqrt(dx * dx + dz * dz) - s.HalfWidth;
                        if (d < best) best = d;
                    }
                }
            }
            return best;
        }

        private static void CreateForestChunk(Transform parent, Vector2Int coord, ForestChunkData data,
            ForestChunkLodConfig config, GameObject fallingPrefab, string prefix)
        {
            var chunkObj = new GameObject($"{prefix}_{coord.x}_{coord.y}");
            chunkObj.transform.SetParent(parent, false);
            var chunk = chunkObj.AddComponent<MultiMeshForestChunk>();
            chunk.Initialize(coord, data.Matrices, data.Spruce.ToArray(), config, fallingPrefab);
        }

        private static void AddSilhouetteTree(MeshBuilder mb, Matrix4x4 m, Color lower, Color upper)
        {
            Vector3 pos = m.GetColumn(3);
            Vector3 scale = m.lossyScale;
            Quaternion rot = m.rotation;

            // Two six-sided cone tiers read as a pine at distance for 12 triangles.
            AddSilhouetteCone(mb, pos, rot, scale, 2.85f, 6.2f, 1.2f, lower, upper);
            AddSilhouetteCone(mb, pos, rot, scale, 1.70f, 5.2f, 6.2f, lower * 1.08f, upper * 0.95f);
        }

        private static void AddSilhouetteCone(MeshBuilder mb, Vector3 pos, Quaternion rot, Vector3 scale, float radius, float height, float baseY, Color lower, Color upper)
        {
            const int sides = 6;
            int apex = mb.AddVertex(pos + Vector3.Scale(rot * new Vector3(0f, baseY + height, 0f), scale), upper);

            int ringStart = mb.Vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2.0f;
                Vector3 v = new Vector3(Mathf.Cos(a) * radius, baseY, Mathf.Sin(a) * radius);
                mb.AddVertex(pos + Vector3.Scale(rot * v, scale), lower);
            }
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                mb.AddTriangle(apex, ringStart + next, ringStart + i);
            }
        }

        // ------------------------------------------------------------------
        // Warden base
        // ------------------------------------------------------------------
        private static void BuildWardenBase()
        {
            var oldRoot = GameObject.Find("WardenCompound");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);

            // Remove the five loose starter ghost walls from the original scene.
            var roots = EditorSceneManager.GetActiveScene().GetRootGameObjects();
            foreach (var root in roots)
            {
                if (root == null) continue;
                if (root.name == "PalisadeWall")
                {
                    // Only remove the five loose starter ghost walls from the old
                    // (320, 120) camp. Player-built walls near the new base are kept.
                    float dx = root.transform.position.x - 320f;
                    float dz = root.transform.position.z - 120f;
                    if (dx * dx + dz * dz < 40f * 40f)
                    {
                        Object.DestroyImmediate(root);
                    }
                }
            }

            var compound = new GameObject("WardenCompound");
            var mb = new MeshBuilder();

            float groundY = HeightAt(BaseCenter.x, BaseCenter.y);

            // Dirt forecourt.
            AddDisc(mb, new Vector3(BaseCenter.x, groundY + 0.06f, BaseCenter.y), 11.5f, 28,
                new Color(0.53f, 0.47f, 0.34f), new Color(0.46f, 0.41f, 0.30f));

            // Open wooden gateways instead of solid gate doors, so the compound
            // reads as an open frontier outpost rather than a sealed box.
            AddCompoundGateway(mb, 90.0f, groundY);
            AddCompoundGateway(mb, 180.0f, groundY);

            var padMesh = mb.ToMesh("warden_compound_pad");
            SaveMeshAsset(padMesh, "warden_compound_pad");
            var pad = new GameObject("CompoundForecourt");
            pad.transform.SetParent(compound.transform, false);
            pad.AddComponent<MeshFilter>().sharedMesh = padMesh;
            var padMr = pad.AddComponent<MeshRenderer>();
            padMr.sharedMaterial = PropMaterial;
            padMr.shadowCastingMode = ShadowCastingMode.On;
            padMr.receiveShadows = true;

            var wallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/PalisadeWall.prefab");
            var towerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Watchtower.prefab");

            // Replace the old wattle-fence mesh with a clean, straight palisade
            // segment so the starter perimeter reads as a deliberate wall and not
            // as a row of leaning fence posts. Player-built walls use the same
            // prefab, so the improvement carries over to construction.
            CleanPalisadePrefabVisuals();
            LoadPalisadeVisual(out Mesh palisadeMesh, out Material palisadeMaterial);

            // Chord length of one wall segment on the perimeter circle.
            float segmentWidth = 2.0f * BaseRadius * Mathf.Sin(Mathf.PI / BaseWallSegments);

            for (int i = 0; i < BaseWallSegments; i++)
            {
                float angleDeg = (float)i / BaseWallSegments * 360.0f;
                // Gates at south (90 deg) and west (180 deg). Skip exactly one
                // segment so the opening matches the gateway frame instead of
                // letting the neighbouring walls punch through the gate posts.
                if (Mathf.Abs(Mathf.DeltaAngle(angleDeg, 90f)) < 1.0f ||
                    Mathf.Abs(Mathf.DeltaAngle(angleDeg, 180f)) < 1.0f)
                {
                    continue;
                }

                float a = angleDeg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(
                    BaseCenter.x + Mathf.Cos(a) * BaseRadius,
                    groundY,
                    BaseCenter.y + Mathf.Sin(a) * BaseRadius);

                if (wallPrefab != null)
                {
                    var wall = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab);
                    wall.name = "CompoundWall";
                    wall.transform.SetParent(compound.transform, true);
                    wall.transform.position = pos;
                    // The palisade mesh's decorated/notched face is local -Z.
                    // Use a consistent outward-facing yaw on every ring segment
                    // instead of flipping alternate sections 180 degrees.
                    wall.transform.rotation = Quaternion.Euler(0f, 270.0f - angleDeg, 0f);
                    ApplyPalisadeVisual(wall, palisadeMesh, palisadeMaterial, segmentWidth);
                    MakeWallCompleted(wall);
                }
            }

            if (towerPrefab != null)
            {
                var tower = (GameObject)PrefabUtility.InstantiatePrefab(towerPrefab);
                tower.name = "Watchtower";
                tower.transform.SetParent(compound.transform, true);
                tower.transform.position = new Vector3(BaseCenter.x + 22.5f, HeightAt(BaseCenter.x + 22.5f, BaseCenter.y + 9f), BaseCenter.y + 9f);
                tower.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                MakeTowerCompleted(tower);
            }

            // Move every gameplay anchor onto the new eastern shelf.
            PositionObject("WardenCabin", new Vector3(BaseCenter.x, 0f, BaseCenter.y - 3f), 0f, true);
            PositionObject("WardenBed", new Vector3(BaseCenter.x - 1.8f, 0f, BaseCenter.y - 4.2f), 90f, true);
            var placedBed = GameObject.Find("WardenBed");
            if (placedBed != null)
            {
                Vector3 bedPos = placedBed.transform.position;
                placedBed.transform.position = new Vector3(bedPos.x, HeightAt(bedPos.x, bedPos.z) + 0.14f, bedPos.z);
            }
            PositionObject("Campfire", new Vector3(BaseCenter.x - 2f, 0f, BaseCenter.y + 8f), 0f, true);
            PositionObject("SporeCanningStation", new Vector3(BaseCenter.x - 6f, 0f, BaseCenter.y + 6f), 0f, true);
            PositionObject("SurvivorNPC", new Vector3(BaseCenter.x - 1f, 0f, BaseCenter.y + 11f), 0f, true);
            PositionObject("NPC_WorkPoint", new Vector3(BaseCenter.x - 10f, 0f, BaseCenter.y + 5f), 0f, true);
            PositionObject("NPC_GuardPoint", new Vector3(BaseCenter.x + 6f, 0f, BaseCenter.y + 13f), 0f, true);
            PositionObject("SleeperMutant", new Vector3(BaseCenter.x - 28f, 0f, BaseCenter.y + 20f), 0f, true);

            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                player.transform.position = new Vector3(BaseCenter.x, HeightAt(BaseCenter.x, BaseCenter.y + 34f) + 0.25f, BaseCenter.y + 34f);
                player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            }

            // Tutorial logs near the fire.
            var logs = GameObject.FindObjectsByType<LogItem>(FindObjectsSortMode.None);
            Vector3[] logPositions =
            {
                new Vector3(BaseCenter.x - 2.0f, 0f, BaseCenter.y + 10.0f),
                new Vector3(BaseCenter.x + 4.3f, 0f, BaseCenter.y + 10.5f),
                new Vector3(BaseCenter.x + 1.0f, 0f, BaseCenter.y + 12.0f)
            };
            for (int i = 0; i < logs.Length && i < logPositions.Length; i++)
            {
                logs[i].transform.position = new Vector3(logPositions[i].x, HeightAt(logPositions[i].x, logPositions[i].z) + 0.25f, logPositions[i].z);
                // Pickup prefabs are being migrated to POLY models; normalise any
                // grossly over-scaled instance so the three starter logs stay logs.
                NormalizeVisual(logs[i].gameObject, 1.8f, false, Vector3.zero, 0f);
            }

            // Choppable tutorial trees framing the clearing.
            var treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ChoppablePineTree.prefab");
            var oldTrees = GameObject.FindObjectsByType<ChoppableTree>(FindObjectsSortMode.None);
            float[] angles = { 24f, 50f, 118f, 148f, 214f, 244f, 302f, 332f };
            for (int i = 0; i < oldTrees.Length && i < angles.Length; i++)
            {
                float a = angles[i] * Mathf.Deg2Rad;
                float r = 27.0f + (i % 3) * 3.5f;
                float x = BaseCenter.x + Mathf.Cos(a) * r;
                float z = BaseCenter.y + Mathf.Sin(a) * r;
                oldTrees[i].transform.position = new Vector3(x, HeightAt(x, z), z);
                oldTrees[i].transform.rotation = Quaternion.Euler(0f, i * 41f, 0f);
            }

            // Snap the rescue beacon to the new mountain shelf.
            var beacon = GameObject.Find("RescueRadioBeacon");
            if (beacon != null)
            {
                float bx = QuarryCenter.x;
                float bz = QuarryCenter.y + 5.0f;
                beacon.transform.position = new Vector3(bx, HeightAt(bx, bz) + 0.2f, bz);
            }

            FixWardenBedVisual();
            FixPrefabVisualScales();
            BuildCabinVisual();

            // Update the serialized world-zone bounds used by the scene component.
            var zoneManager = Object.FindFirstObjectByType<WorldZoneManager>();
            if (zoneManager != null)
            {
                var so = new SerializedObject(zoneManager);
                var center = so.FindProperty("outpostCenter");
                var size = so.FindProperty("outpostSize");
                if (center != null) center.vector3Value = new Vector3(BaseCenter.x, 16.0f, BaseCenter.y);
                if (size != null) size.vector3Value = new Vector3(130.0f, 50.0f, 130.0f);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var raid = Object.FindFirstObjectByType<NightRaidManager>();
            if (raid != null)
            {
                var so = new SerializedObject(raid);
                var fallback = so.FindProperty("spawnCenterFallback");
                if (fallback != null) fallback.vector3Value = new Vector3(BaseCenter.x, 16.0f, BaseCenter.y);
                var radius = so.FindProperty("spawnRadius");
                if (radius != null) radius.floatValue = 42.0f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = new Vector3(BaseCenter.x, HeightAt(BaseCenter.x, BaseCenter.y + 34f) + 2.4f, BaseCenter.y + 34f);
                camera.transform.rotation = Quaternion.Euler(12f, 180f, 0f);
                camera.farClipPlane = 300f;
            }
        }

        private static void BuildCabinVisual()
        {
            var cabin = GameObject.Find("WardenCabin");
            if (cabin == null) return;

            var existing = cabin.transform.Find("LowPolyCabin");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            var existingLight = cabin.transform.Find("CabinInteriorLight");
            if (existingLight != null) Object.DestroyImmediate(existingLight.gameObject);

            // If the base prop pack already supplies a POLY cabin, leave it alone.
            foreach (var t in cabin.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("SM_")) return;
            }

            var mb = new MeshBuilder();
            Color wall = new Color(0.42f, 0.31f, 0.20f);
            Color wallDark = new Color(0.33f, 0.24f, 0.16f);
            Color roof = new Color(0.34f, 0.22f, 0.17f);
            Color trim = new Color(0.27f, 0.19f, 0.13f);
            Color glass = new Color(0.12f, 0.18f, 0.20f);
            Color stone = new Color(0.38f, 0.37f, 0.34f);
            Color floor = new Color(0.30f, 0.22f, 0.15f);
            Color rug = new Color(0.36f, 0.20f, 0.15f);

            const float halfX = 3.0f;
            const float halfZ = 2.5f;
            const float wallThickness = 0.22f;
            const float wallHeight = 3.2f;
            const float doorWidth = 1.4f;
            const float doorTop = 2.42f;
            const float frontZ = halfZ - wallThickness * 0.5f;
            const float rearZ = -frontZ;
            const float sideX = halfX - wallThickness * 0.5f;
            const float sideWidth = (halfX * 2f - doorWidth) * 0.5f;
            const float sideCenterX = doorWidth * 0.5f + sideWidth * 0.5f;

            // Interior floor and threshold. The cabin is hollow: four walls, a
            // floor and a roof, with a real doorway on the south side.
            AddBox(mb, new Vector3(0f, 0.06f, 0f), new Vector3(halfX * 2f - wallThickness * 2f, 0.12f, halfZ * 2f - wallThickness * 2f), 0f, floor);
            AddBox(mb, new Vector3(0f, 0.05f, frontZ), new Vector3(doorWidth, 0.10f, wallThickness + 0.12f), 0f, floor);

            // Walls. The front wall is split around the doorway and bridged by a
            // lintel, so the player can actually walk into the cabin.
            AddBox(mb, new Vector3(0f, wallHeight * 0.5f, rearZ), new Vector3(halfX * 2f, wallHeight, wallThickness), 0f, wall);
            AddBox(mb, new Vector3(-sideX, wallHeight * 0.5f, 0f), new Vector3(wallThickness, wallHeight, halfZ * 2f), 0f, wall);
            AddBox(mb, new Vector3(sideX, wallHeight * 0.5f, 0f), new Vector3(wallThickness, wallHeight, halfZ * 2f), 0f, wall);
            AddBox(mb, new Vector3(-sideCenterX, wallHeight * 0.5f, frontZ), new Vector3(sideWidth, wallHeight, wallThickness), 0f, wall);
            AddBox(mb, new Vector3(sideCenterX, wallHeight * 0.5f, frontZ), new Vector3(sideWidth, wallHeight, wallThickness), 0f, wall);
            AddBox(mb, new Vector3(0f, (doorTop + wallHeight) * 0.5f, frontZ), new Vector3(doorWidth, wallHeight - doorTop, wallThickness), 0f, wall);

            // Horizontal log courses on the outside faces.
            for (int i = 0; i < 5; i++)
            {
                float y = 0.55f + i * 0.62f;
                AddBox(mb, new Vector3(-sideCenterX, y, halfZ + 0.02f), new Vector3(sideWidth, 0.07f, 0.05f), 0f, wallDark);
                AddBox(mb, new Vector3(sideCenterX, y, halfZ + 0.02f), new Vector3(sideWidth, 0.07f, 0.05f), 0f, wallDark);
                AddBox(mb, new Vector3(0f, y, rearZ - 0.02f), new Vector3(halfX * 2f, 0.07f, 0.05f), 0f, wallDark);
            }

            // Corner posts and top plates.
            AddBox(mb, new Vector3(-halfX, (wallHeight + 0.12f) * 0.5f, -halfZ), new Vector3(0.28f, wallHeight + 0.12f, 0.28f), 0f, trim);
            AddBox(mb, new Vector3(halfX, (wallHeight + 0.12f) * 0.5f, -halfZ), new Vector3(0.28f, wallHeight + 0.12f, 0.28f), 0f, trim);
            AddBox(mb, new Vector3(-halfX, (wallHeight + 0.12f) * 0.5f, halfZ), new Vector3(0.28f, wallHeight + 0.12f, 0.28f), 0f, trim);
            AddBox(mb, new Vector3(halfX, (wallHeight + 0.12f) * 0.5f, halfZ), new Vector3(0.28f, wallHeight + 0.12f, 0.28f), 0f, trim);
            AddBox(mb, new Vector3(0f, wallHeight + 0.06f, frontZ), new Vector3(halfX * 2f + 0.3f, 0.12f, 0.26f), 0f, trim);
            AddBox(mb, new Vector3(0f, wallHeight + 0.06f, rearZ), new Vector3(halfX * 2f + 0.3f, 0.12f, 0.26f), 0f, trim);
            AddBox(mb, new Vector3(-sideX, wallHeight + 0.06f, 0f), new Vector3(0.26f, 0.12f, halfZ * 2f), 0f, trim);
            AddBox(mb, new Vector3(sideX, wallHeight + 0.06f, 0f), new Vector3(0.26f, 0.12f, halfZ * 2f), 0f, trim);

            // Gabled roof, ridge and chimney. The roof mesh includes an underside
            // so the interior does not look open to the sky.
            AddGableRoof(mb, new Vector3(0f, wallHeight + 0.08f, 0f), new Vector3(6.9f, 1.62f, 5.7f), 0f, roof);
            AddBox(mb, new Vector3(0f, wallHeight + 1.72f, 0f), new Vector3(7.0f, 0.16f, 0.22f), 0f, trim);
            AddBox(mb, new Vector3(2.25f, 4.02f, -0.78f), new Vector3(0.72f, 1.7f, 0.72f), 0f, stone);
            AddBox(mb, new Vector3(2.25f, 4.92f, -0.78f), new Vector3(0.86f, 0.12f, 0.86f), 0f, stone);

            // Door frame and an outward-open leaf (the doorway itself stays clear).
            AddBox(mb, new Vector3(-doorWidth * 0.5f - 0.08f, doorTop * 0.5f, halfZ + 0.02f), new Vector3(0.16f, doorTop + 0.08f, 0.18f), 0f, trim);
            AddBox(mb, new Vector3(doorWidth * 0.5f + 0.08f, doorTop * 0.5f, halfZ + 0.02f), new Vector3(0.16f, doorTop + 0.08f, 0.18f), 0f, trim);
            AddBox(mb, new Vector3(0f, doorTop + 0.08f, halfZ + 0.02f), new Vector3(doorWidth + 0.32f, 0.16f, 0.18f), 0f, trim);
            AddBox(mb, new Vector3(-doorWidth * 0.5f - 0.04f, 1.18f, halfZ + 0.51f), new Vector3(0.98f, 2.15f, 0.08f), 90f, wallDark);
            AddBox(mb, new Vector3(-doorWidth * 0.5f - 0.04f, 1.10f, halfZ + 0.92f), new Vector3(0.05f, 0.12f, 0.05f), 0f, trim);

            // Windows on the front and side faces.
            AddCabinWindow(mb, new Vector3(-1.78f, 2.22f, halfZ + 0.01f), false, trim, glass);
            AddCabinWindow(mb, new Vector3(1.78f, 2.22f, halfZ + 0.01f), false, trim, glass);
            AddCabinWindow(mb, new Vector3(-halfX - 0.01f, 2.22f, 0.45f), true, trim, glass);
            AddCabinWindow(mb, new Vector3(halfX + 0.01f, 2.22f, 0.45f), true, trim, glass);

            // Porch, posts and a step up from the dirt.
            AddBox(mb, new Vector3(0f, 0.12f, 3.35f), new Vector3(3.2f, 0.24f, 1.8f), 0f, wallDark);
            AddBox(mb, new Vector3(0f, 2.82f, 3.30f), new Vector3(3.4f, 0.16f, 1.9f), 0f, roof);
            AddBox(mb, new Vector3(-1.4f, 1.35f, 4.15f), new Vector3(0.18f, 2.7f, 0.18f), 0f, trim);
            AddBox(mb, new Vector3(1.4f, 1.35f, 4.15f), new Vector3(0.18f, 2.7f, 0.18f), 0f, trim);
            AddBox(mb, new Vector3(-1.45f, 0.72f, 3.75f), new Vector3(0.10f, 0.10f, 1.0f), 0f, trim);
            AddBox(mb, new Vector3(1.45f, 0.72f, 3.75f), new Vector3(0.10f, 0.10f, 1.0f), 0f, trim);
            AddBox(mb, new Vector3(0f, 0.06f, 4.48f), new Vector3(2.0f, 0.12f, 0.55f), 0f, wallDark);

            // Simple interior: rug, table, stool, chest and a wall shelf.
            AddBox(mb, new Vector3(0.15f, 0.14f, 0.55f), new Vector3(1.9f, 0.03f, 1.5f), 0f, rug);
            AddBox(mb, new Vector3(1.25f, 0.82f, -0.60f), new Vector3(1.35f, 0.09f, 0.85f), 0f, wallDark);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    AddBox(mb, new Vector3(1.25f + sx * 0.58f, 0.40f, -0.60f + sz * 0.33f), new Vector3(0.08f, 0.72f, 0.08f), 0f, trim);
                }
            }
            AddBox(mb, new Vector3(0.55f, 0.48f, -0.15f), new Vector3(0.42f, 0.10f, 0.42f), 0f, wallDark);
            AddBox(mb, new Vector3(0.55f, 0.24f, -0.15f), new Vector3(0.08f, 0.48f, 0.08f), 0f, trim);
            AddBox(mb, new Vector3(2.10f, 0.39f, -1.90f), new Vector3(1.0f, 0.60f, 0.60f), 0f, wallDark);
            AddBox(mb, new Vector3(2.10f, 0.71f, -1.90f), new Vector3(1.04f, 0.08f, 0.64f), 0f, trim);
            AddBox(mb, new Vector3(2.10f, 0.39f, -1.90f), new Vector3(1.04f, 0.06f, 0.64f), 0f, trim);
            AddBox(mb, new Vector3(1.52f, 1.80f, -2.25f), new Vector3(1.7f, 0.08f, 0.30f), 0f, trim);
            AddBox(mb, new Vector3(0.75f, 1.56f, -2.28f), new Vector3(0.08f, 0.42f, 0.24f), 0f, trim);
            AddBox(mb, new Vector3(2.29f, 1.56f, -2.28f), new Vector3(0.08f, 0.42f, 0.24f), 0f, trim);

            var mesh = mb.ToMesh("warden_cabin_lowpoly");
            SaveMeshAsset(mesh, "warden_cabin_lowpoly");

            var visual = new GameObject("LowPolyCabin");
            visual.transform.SetParent(cabin.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = visual.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            // Hide the old, unreadable cabin silhouette.
            foreach (var r in cabin.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.transform != visual.transform) r.enabled = false;
            }

            // The prefab's single box collider used to seal the whole building.
            // Disable it and give each wall panel its own collider, leaving the
            // doorway open.
            var rootCol = cabin.GetComponent<BoxCollider>();
            if (rootCol != null) rootCol.enabled = false;

            AddCabinCollider(visual, new Vector3(0f, wallHeight * 0.5f, rearZ), new Vector3(halfX * 2f, wallHeight, wallThickness));
            AddCabinCollider(visual, new Vector3(-sideX, wallHeight * 0.5f, 0f), new Vector3(wallThickness, wallHeight, halfZ * 2f));
            AddCabinCollider(visual, new Vector3(sideX, wallHeight * 0.5f, 0f), new Vector3(wallThickness, wallHeight, halfZ * 2f));
            AddCabinCollider(visual, new Vector3(-sideCenterX, wallHeight * 0.5f, frontZ), new Vector3(sideWidth, wallHeight, wallThickness));
            AddCabinCollider(visual, new Vector3(sideCenterX, wallHeight * 0.5f, frontZ), new Vector3(sideWidth, wallHeight, wallThickness));
            AddCabinCollider(visual, new Vector3(0f, (doorTop + wallHeight) * 0.5f, frontZ), new Vector3(doorWidth, wallHeight - doorTop, wallThickness));
            AddCabinCollider(visual, new Vector3(0f, 0.06f, 0f), new Vector3(halfX * 2f - wallThickness * 2f, 0.12f, halfZ * 2f - wallThickness * 2f));
            AddCabinCollider(visual, new Vector3(0f, 0.06f, frontZ), new Vector3(doorWidth, 0.12f, wallThickness + 0.12f));
            AddCabinCollider(visual, new Vector3(0f, 0.12f, 3.35f), new Vector3(3.2f, 0.24f, 1.8f));
            AddCabinCollider(visual, new Vector3(-doorWidth * 0.5f - 0.04f, 1.18f, halfZ + 0.51f), new Vector3(0.08f, 2.15f, 0.98f));
            AddCabinCollider(visual, new Vector3(1.25f, 0.82f, -0.60f), new Vector3(1.35f, 0.10f, 0.85f));
            AddCabinCollider(visual, new Vector3(2.10f, 0.39f, -1.90f), new Vector3(1.0f, 0.60f, 0.60f));

            // Known interior: rain fades out while the player is inside the cabin.
            if (cabin.GetComponent<RainShelterVolume>() == null)
            {
                cabin.AddComponent<RainShelterVolume>();
            }

            // Warm interior light so the cabin stays usable at night.
            var lightGo = new GameObject("CabinInteriorLight");
            lightGo.transform.SetParent(cabin.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.55f, 0.35f);
            var cabinLight = lightGo.AddComponent<Light>();
            cabinLight.type = LightType.Point;
            cabinLight.color = new Color(1.0f, 0.78f, 0.52f);
            cabinLight.intensity = 8.0f;
            cabinLight.range = 8.0f;
            cabinLight.shadows = LightShadows.None;

            EnsureCabinJournal();
        }

        private static void EnsureCabinJournal()
        {
            var cabin = GameObject.Find("WardenCabin");
            if (cabin == null) return;

            var existing = cabin.transform.Find("CabinJournal");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            const string materialPath = "Assets/Art/Materials/M_StoryNote.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader != null)
                {
                    material = new Material(shader) { name = "M_StoryNote" };
                    material.SetColor("_BaseColor", new Color(0.82f, 0.73f, 0.52f, 1f));
                    material.SetFloat("_Smoothness", 0.15f);
                    AssetDatabase.CreateAsset(material, materialPath);
                }
            }

            var note = GameObject.CreatePrimitive(PrimitiveType.Cube);
            note.name = "CabinJournal";
            note.transform.SetParent(cabin.transform, false);
            note.transform.localPosition = new Vector3(1.25f, 0.90f, -0.60f);
            note.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);
            note.transform.localScale = new Vector3(0.26f, 0.035f, 0.20f);

            var renderer = note.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }

            var storyNote = note.AddComponent<Perimeter.Interaction.StoryNote>();
            var serialized = new SerializedObject(storyNote);
            serialized.FindProperty("noteId").stringValue = "cabin_journal";
            serialized.FindProperty("title").stringValue = "Дневник егеря";
            serialized.FindProperty("text").stringValue =
                "Запись от 14 октября. Смена не пришла. На Северном хребте по ночам что-то светится, " +
                "а из штолен идёт гул. Если со мной что-то случится — радиомаяк на хребте ещё работает. " +
                "Передайте SOS и уходите до темноты. — Илья, егерь кордона «Красный Ключ».";
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddCabinWindow(MeshBuilder mb, Vector3 center, bool onSideWall, Color frame, Color glass)
        {
            if (!onSideWall)
            {
                AddBox(mb, center, new Vector3(1.0f, 0.95f, 0.08f), 0f, frame);
                AddBox(mb, center + new Vector3(0f, 0f, 0.05f), new Vector3(0.82f, 0.77f, 0.06f), 0f, glass);
                AddBox(mb, center + new Vector3(0f, 0f, 0.09f), new Vector3(0.06f, 0.77f, 0.03f), 0f, frame);
                AddBox(mb, center + new Vector3(0f, 0f, 0.09f), new Vector3(0.82f, 0.06f, 0.03f), 0f, frame);
            }
            else
            {
                float outward = center.x >= 0f ? 0.05f : -0.05f;
                float outwardFrame = center.x >= 0f ? 0.09f : -0.09f;
                AddBox(mb, center, new Vector3(0.08f, 0.95f, 1.0f), 0f, frame);
                AddBox(mb, center + new Vector3(outward, 0f, 0f), new Vector3(0.06f, 0.77f, 0.82f), 0f, glass);
                AddBox(mb, center + new Vector3(outwardFrame, 0f, 0f), new Vector3(0.03f, 0.77f, 0.06f), 0f, frame);
                AddBox(mb, center + new Vector3(outwardFrame, 0f, 0f), new Vector3(0.03f, 0.06f, 0.82f), 0f, frame);
            }
        }

        private static void AddCabinCollider(GameObject target, Vector3 center, Vector3 size)
        {
            var col = target.AddComponent<BoxCollider>();
            col.center = center;
            col.size = size;
        }

        private static void LoadPalisadeVisual(out Mesh mesh, out Material material)
        {
            mesh = null;
            material = null;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Props/SM_Palisade.prefab");
            if (source == null) return;

            foreach (var mf in source.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.name != "LOD0") continue;
                mesh = mf.sharedMesh;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null) material = mr.sharedMaterial;
                return;
            }
        }

        private static void CleanPalisadePrefabVisuals()
        {
            LoadPalisadeVisual(out Mesh mesh, out Material material);
            if (mesh == null) return;

            float width = 2.0f * BaseRadius * Mathf.Sin(Mathf.PI / BaseWallSegments);
            const string prefabPath = "Assets/Prefabs/PalisadeWall.prefab";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return;

            try
            {
                ApplyPalisadeVisual(root, mesh, material, width);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ApplyPalisadeVisual(GameObject root, Mesh mesh, Material material, float segmentWidth)
        {
            if (mesh == null) return;

            float sourceWidth = mesh.bounds.size.x;
            if (sourceWidth < 0.001f) sourceWidth = 3.18f;
            float scaleX = segmentWidth / sourceWidth * 1.10f;

            foreach (var childName in new[] { "GhostVisual", "CompletedVisual" })
            {
                var t = root.transform.Find(childName);
                if (t == null) continue;

                t.localPosition = Vector3.zero;
                t.localRotation = Quaternion.identity;
                t.localScale = new Vector3(scaleX, 1f, 1f);

                var mf = t.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = mesh;

                var mr = t.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = material;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                }
            }
        }

        private static void FixWardenBedVisual()
        {
            var bed = GameObject.Find("WardenBed");
            if (bed == null) return;

            var visual = bed.transform.Find("Visual");
            var smBed = visual != null ? visual.Find("SM_Bed") : bed.transform.Find("SM_Bed");
            if (smBed != null && smBed.parent != bed.transform)
            {
                smBed.SetParent(bed.transform, false);
            }

            if (visual != null)
            {
                var staleRenderer = visual.GetComponent<MeshRenderer>();
                if (staleRenderer != null) staleRenderer.enabled = false;
            }
        }

        private static void FixPrefabVisualScales()
        {
            // The base props are being migrated to a POLY asset pack in parallel.
            // Normalise only grossly mis-scaled visuals, leaving correctly sized
            // prefabs untouched, and give each interactable a sensible collider.
            // The cabin is rebuilt as a hollow, walk-in structure by BuildCabinVisual,
            // which supplies its own per-wall colliders. Do not seal it with a box.
            NormalizeVisual("WardenCabin", 6.0f, false, Vector3.zero, 0f);
            NormalizeVisual("WardenBed", 2.4f, true, new Vector3(1.0f, 0.6f, 2.0f), 0.3f);
            NormalizeVisual("Campfire", 1.8f, false, Vector3.zero, 0f);
            NormalizeVisual("SporeCanningStation", 1.0f, true, new Vector3(0.8f, 0.9f, 0.8f), 0.45f);
            NormalizeVisual("RescueRadioBeacon", 1.9f, true, new Vector3(0.6f, 1.9f, 0.6f), 0.95f);
        }

        private static void NormalizeVisual(string objectName, float targetMaxDimension, bool fixCollider,
            Vector3 colliderSize, float colliderCenterY)
        {
            var go = GameObject.Find(objectName);
            if (go != null) NormalizeVisual(go, targetMaxDimension, fixCollider, colliderSize, colliderCenterY);
        }

        private static void NormalizeVisual(GameObject go, float targetMaxDimension, bool fixCollider,
            Vector3 colliderSize, float colliderCenterY)
        {
            if (go == null) return;

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            float maxSize = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            if (maxSize > 0.001f)
            {
                float factor = targetMaxDimension / maxSize;
                // Only intervene when a prefab is out by a full order of magnitude.
                if (factor < 0.2f || factor > 5.0f)
                {
                    var visual = go.transform.Find("Visual");
                    Transform target = visual != null ? visual : go.transform;
                    target.localScale *= factor;
                }
            }

            if (fixCollider)
            {
                var col = go.GetComponent<BoxCollider>();
                if (col != null)
                {
                    col.size = colliderSize;
                    col.center = new Vector3(0f, colliderCenterY, 0f);
                }
            }
        }

        private static void PositionObject(string name, Vector3 xz, float yaw, bool snap)
        {
            var go = GameObject.Find(name);
            if (go == null) return;
            float y = snap ? HeightAt(xz.x, xz.z) : xz.y;
            go.transform.position = new Vector3(xz.x, y, xz.z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static void AddCompoundGateway(MeshBuilder mb, float angleDeg, float groundY)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            Vector3 center = new Vector3(
                BaseCenter.x + Mathf.Cos(a) * BaseRadius,
                groundY,
                BaseCenter.y + Mathf.Sin(a) * BaseRadius);
            Quaternion rot = Quaternion.Euler(0f, angleDeg + 90.0f, 0f);
            Color wood = new Color(0.44f, 0.32f, 0.21f);
            Color beam = new Color(0.38f, 0.27f, 0.18f);

            AddBox(mb, center + rot * new Vector3(-1.15f, 1.6f, 0f), new Vector3(0.30f, 3.2f, 0.30f), angleDeg + 90f, wood);
            AddBox(mb, center + rot * new Vector3(1.15f, 1.6f, 0f), new Vector3(0.30f, 3.2f, 0.30f), angleDeg + 90f, wood);
            AddBox(mb, center + rot * new Vector3(0f, 3.25f, 0f), new Vector3(2.9f, 0.30f, 0.34f), angleDeg + 90f, beam);
        }

        private static void MakeWallCompleted(GameObject wall)
        {
            var ghost = wall.GetComponent<GhostWall>();
            if (ghost != null)
            {
                var so = new SerializedObject(ghost);
                int reqLogs = so.FindProperty("requiredLogs").intValue;
                int reqScrap = so.FindProperty("requiredScrap").intValue;
                so.FindProperty("currentLogs").intValue = reqLogs;
                so.FindProperty("currentScrap").intValue = reqScrap;
                so.FindProperty("isCompleted").boolValue = true;
                so.FindProperty("currentHp").floatValue = so.FindProperty("maxHp").floatValue;
                var ghostVis = wall.transform.Find("GhostVisual");
                var compVis = wall.transform.Find("CompletedVisual");
                if (ghostVis != null) so.FindProperty("ghostVisual").objectReferenceValue = ghostVis.gameObject;
                if (compVis != null) so.FindProperty("completedVisual").objectReferenceValue = compVis.gameObject;
                so.FindProperty("solidCollider").objectReferenceValue = wall.GetComponent<Collider>();
                so.ApplyModifiedPropertiesWithoutUndo();

                if (ghostVis != null) ghostVis.gameObject.SetActive(false);
                if (compVis != null) compVis.gameObject.SetActive(true);
            }

            var col = wall.GetComponent<Collider>();
            if (col != null) col.enabled = true;
        }

        private static void MakeGateCompletedAndOpen(GameObject gate)
        {
            var comp = gate.GetComponent<FortifiedGate>();
            if (comp != null)
            {
                var so = new SerializedObject(comp);
                int reqLogs = so.FindProperty("requiredLogs").intValue;
                int reqScrap = so.FindProperty("requiredScrap").intValue;
                so.FindProperty("currentLogs").intValue = reqLogs;
                so.FindProperty("currentScrap").intValue = reqScrap;
                so.FindProperty("isCompleted").boolValue = true;
                so.FindProperty("isOpen").boolValue = true;
                so.FindProperty("currentHp").floatValue = so.FindProperty("maxHp").floatValue;
                var ghostVis = gate.transform.Find("GhostVisual");
                var compVis = gate.transform.Find("CompletedVisual");
                if (ghostVis != null) so.FindProperty("ghostVisual").objectReferenceValue = ghostVis.gameObject;
                if (compVis != null) so.FindProperty("completedVisual").objectReferenceValue = compVis.gameObject;
                so.FindProperty("solidCollider").objectReferenceValue = gate.GetComponent<Collider>();
                so.ApplyModifiedPropertiesWithoutUndo();

                if (ghostVis != null) ghostVis.gameObject.SetActive(false);
                if (compVis != null) compVis.gameObject.SetActive(true);
            }

            // Decorative open gate: passable, so the player is never trapped in the ring.
            var col = gate.GetComponent<Collider>();
            if (col != null) col.enabled = false;
            var navObstacle = gate.GetComponent<UnityEngine.AI.NavMeshObstacle>();
            if (navObstacle != null) navObstacle.enabled = false;
        }

        private static void MakeTowerCompleted(GameObject tower)
        {
            var comp = tower.GetComponent<Watchtower>();
            if (comp != null)
            {
                var so = new SerializedObject(comp);
                so.FindProperty("currentLogs").intValue = so.FindProperty("requiredLogs").intValue;
                so.FindProperty("currentScrap").intValue = so.FindProperty("requiredScrap").intValue;
                so.FindProperty("isCompleted").boolValue = true;
                var ghostVis = tower.transform.Find("GhostVisual");
                var compVis = tower.transform.Find("CompletedVisual");
                if (ghostVis != null) so.FindProperty("ghostVisual").objectReferenceValue = ghostVis.gameObject;
                if (compVis != null) so.FindProperty("completedVisual").objectReferenceValue = compVis.gameObject;
                var sentryPost = tower.transform.Find("SentryPost");
                if (sentryPost != null) so.FindProperty("sentryPostTransform").objectReferenceValue = sentryPost;
                so.ApplyModifiedPropertiesWithoutUndo();

                if (ghostVis != null) ghostVis.gameObject.SetActive(false);
                if (compVis != null) compVis.gameObject.SetActive(true);
            }
        }

        // ------------------------------------------------------------------
        // Landmarks: grove, quarry, spore zone, cave
        // ------------------------------------------------------------------
        private static void BuildGroveAndQuarry()
        {
            var root = GetOrCreateRoot("Landscape/Props");
            var pinePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ChoppablePineTree.prefab");
            var crystalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/amber_crystal.fbx");
            System.Random rng = new System.Random(5511);

            if (pinePrefab != null)
            {
                for (int i = 0; i < 7; i++)
                {
                    float a = (float)i / 7.0f * Mathf.PI * 2.0f;
                    float r = 10.0f + (float)rng.NextDouble() * 5.0f;
                    float x = GroveCenter.x + Mathf.Cos(a) * r;
                    float z = GroveCenter.y + Mathf.Sin(a) * r;
                    var pine = (GameObject)PrefabUtility.InstantiatePrefab(pinePrefab);
                    pine.name = "AncientPine";
                    pine.transform.SetParent(root, true);
                    pine.transform.position = new Vector3(x, HeightAt(x, z), z);
                    pine.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    pine.transform.localScale = Vector3.one * (2.0f + (float)rng.NextDouble() * 0.8f);
                }
            }

            if (crystalPrefab != null)
            {
                for (int i = 0; i < 8; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2.0f;
                    float r = 4.0f + (float)rng.NextDouble() * 10.0f;
                    float x = GroveCenter.x + Mathf.Cos(a) * r;
                    float z = GroveCenter.y + Mathf.Sin(a) * r;
                    SpawnCrystal(crystalPrefab, root, new Vector3(x, HeightAt(x, z), z), 0.7f + (float)rng.NextDouble() * 0.7f);
                }
                for (int i = 0; i < 7; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2.0f;
                    float r = 3.0f + (float)rng.NextDouble() * 9.0f;
                    float x = QuarryCenter.x + Mathf.Cos(a) * r;
                    float z = QuarryCenter.y + Mathf.Sin(a) * r;
                    SpawnCrystal(crystalPrefab, root, new Vector3(x, HeightAt(x, z), z), 1.0f + (float)rng.NextDouble() * 1.2f);
                }
            }

            // A couple of mine props at the quarry.
            var mb = new MeshBuilder();
            AddBox(mb, new Vector3(QuarryCenter.x + 5f, HeightAt(QuarryCenter.x + 5f, QuarryCenter.y + 2f) + 0.5f, QuarryCenter.y + 2f),
                new Vector3(0.9f, 1.0f, 0.9f), 18f, new Color(0.42f, 0.36f, 0.26f));
            AddBox(mb, new Vector3(QuarryCenter.x - 3f, HeightAt(QuarryCenter.x - 3f, QuarryCenter.y - 2f) + 0.8f, QuarryCenter.y - 2f),
                new Vector3(1.4f, 1.6f, 1.0f), -22f, new Color(0.35f, 0.32f, 0.27f));
            var mesh = mb.ToMesh("quarry_props");
            SaveMeshAsset(mesh, "quarry_props");
            var go = new GameObject("QuarryProps");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        private static void SpawnCrystal(GameObject prefab, Transform parent, Vector3 position, float scale)
        {
            var crystal = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            crystal.name = "AmberCrystal";
            crystal.transform.SetParent(parent, true);
            crystal.transform.position = position;
            crystal.transform.rotation = Quaternion.Euler(0f, (position.x * 17f + position.z * 31f) % 360f, 0f);
            crystal.transform.localScale = crystal.transform.localScale * scale;

            if (AmberMaterial != null)
            {
                foreach (var r in crystal.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = AmberMaterial;
                    r.shadowCastingMode = ShadowCastingMode.On;
                }
            }
        }

        private static void BuildSporeZone()
        {
            var root = GetOrCreateRoot("Landscape/SporeZone");
            float ground = HeightAt(SporeCenter.x, SporeCenter.y);

            var mb = new MeshBuilder();
            System.Random rng = new System.Random(8080);
            for (int i = 0; i < 14; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2.0f;
                float r = 4.0f + (float)rng.NextDouble() * 20.0f;
                float x = SporeCenter.x + Mathf.Cos(a) * r;
                float z = SporeCenter.y + Mathf.Sin(a) * r;
                float scale = 0.8f + (float)rng.NextDouble() * 2.0f;
                AddCrystal(mb, new Vector3(x, HeightAt(x, z), z), scale, new Color(0.95f, 0.58f, 0.14f));
            }
            var mesh = mb.ToMesh("spore_crystals");
            SaveMeshAsset(mesh, "spore_crystals");
            var crystals = new GameObject("SporeCrystals");
            crystals.transform.SetParent(root, false);
            crystals.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = crystals.AddComponent<MeshRenderer>();
            mr.sharedMaterial = AmberMaterial != null ? AmberMaterial : PropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;

            // A few larger tectonic amber outcrops around the basin, matching
            // the reference bible's bright amber anomaly language.
            var crystalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/amber_crystal.fbx");
            if (crystalPrefab != null)
            {
                var crystalRng = new System.Random(4242);
                for (int i = 0; i < 10; i++)
                {
                    float a = (float)crystalRng.NextDouble() * Mathf.PI * 2.0f;
                    float r = 4.0f + (float)crystalRng.NextDouble() * 20.0f;
                    float x = SporeCenter.x + Mathf.Cos(a) * r;
                    float z = SporeCenter.y + Mathf.Sin(a) * r;
                    float scale = i < 4
                        ? 3.0f + (float)crystalRng.NextDouble() * 2.0f
                        : 1.1f + (float)crystalRng.NextDouble() * 1.4f;
                    SpawnCrystal(crystalPrefab, root, new Vector3(x, HeightAt(x, z), z), scale);
                }
            }

            // Amber point light + cool spore mist.
            var lightGo = new GameObject("SporeGlow");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.position = new Vector3(SporeCenter.x, ground + 8f, SporeCenter.y);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1.0f, 0.55f, 0.15f);
            light.intensity = 3.0f;
            light.range = 90f;
            light.shadows = LightShadows.None;

            var fogGo = new GameObject("SporeFog");
            fogGo.transform.SetParent(root, false);
            fogGo.transform.position = new Vector3(SporeCenter.x, ground + 10f, SporeCenter.y);
            var ps = fogGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 16f;
            main.startSpeed = 0.35f;
            main.startSize = new ParticleSystem.MinMaxCurve(16f, 34f);
            main.startColor = new Color(0.32f, 0.42f, 0.33f, 0.15f);
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.duration = 8f;

            var emission = ps.emission;
            emission.rateOverTime = 3.2f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 26f;

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.30f, 0.40f, 0.31f), 0f), new GradientColorKey(new Color(0.18f, 0.24f, 0.18f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.20f, 0.2f), new GradientAlphaKey(0f, 1f) });
            colorOverLife.color = new ParticleSystem.MinMaxGradient(gradient);

            var psr = fogGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.material = CreateSporeParticleMaterial();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        private static Material CreateSporeParticleMaterial()
        {
            string texturePath = "Assets/Art/Textures/T_SporeFog.png";
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (tex == null)
            {
                const int size = 128;
                tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f;
                        float dy = (y + 0.5f) / size * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                tex.Apply();
                System.IO.File.WriteAllBytes(texturePath, tex.EncodeToPNG());
                AssetDatabase.ImportAsset(texturePath);
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            }

            string matPath = MaterialFolder + "/M_SporeFog.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                // Sprites/Default is a simple alpha-blended unlit shader. The URP
                // particle Unlit material was opaque by default, which turned each
                // large fog billboard into a solid square.
                Shader shader = Shader.Find("Sprites/Default");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = Shader.Find("Sprites/Default");
            }
            if (tex != null)
            {
                mat.SetTexture("_MainTex", tex);
            }
            mat.SetColor("_Color", Color.white);
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildCaveMouth()
        {
            var root = GetOrCreateRoot("Landscape/Props");
            var mb = new MeshBuilder();
            float x = CaveCenter.x;
            float z = CaveCenter.y;
            float y = HeightAt(x, z);

            // Dark portal.
            AddBox(mb, new Vector3(x, y + 2.2f, z), new Vector3(5.5f, 4.4f, 0.5f), 0f, new Color(0.06f, 0.06f, 0.07f));
            // Rock arch.
            AddRock(mb, new Vector3(x - 3.5f, y + 1.5f, z), new Vector3(2.6f, 3.2f, 2.2f), 12f, new Color(0.32f, 0.31f, 0.29f));
            AddRock(mb, new Vector3(x + 3.5f, y + 1.5f, z), new Vector3(2.4f, 3.0f, 2.2f), 73f, new Color(0.34f, 0.33f, 0.30f));
            AddRock(mb, new Vector3(x, y + 5.5f, z), new Vector3(4.6f, 2.2f, 2.6f), 41f, new Color(0.30f, 0.29f, 0.27f));

            var mesh = mb.ToMesh("cave_mouth");
            SaveMeshAsset(mesh, "cave_mouth");
            var go = new GameObject("CaveMouth");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        // ------------------------------------------------------------------
        // Wildlife
        // ------------------------------------------------------------------
        private static void BuildWildlife()
        {
            var oldRoot = GameObject.Find("Wildlife");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);

            GameObject rabbit = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Wildlife/Rabbit.prefab");
            GameObject squirrel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Wildlife/Squirrel.prefab");
            GameObject deer = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Wildlife/Deer.prefab");
            GameObject boar = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Wildlife/Boar.prefab");

            if (rabbit == null || squirrel == null || deer == null || boar == null)
            {
                Debug.LogWarning("[PerimeterLandscapeBuilder] Wildlife prefabs missing. Run Perimeter/World/Build Wildlife Prefabs first.");
            }

            var root = new GameObject("Wildlife");
            var manager = root.AddComponent<WildlifeManager>();
            var so = new SerializedObject(manager);
            SetObject(so, "rabbitPrefab", rabbit);
            SetObject(so, "squirrelPrefab", squirrel);
            SetObject(so, "deerPrefab", deer);
            SetObject(so, "boarPrefab", boar);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObject(SerializedObject so, string propertyName, Object value)
        {
            var property = so.FindProperty(propertyName);
            if (property != null) property.objectReferenceValue = value;
        }

        // ------------------------------------------------------------------
        // Lighting, sky, post processing, navmesh
        // ------------------------------------------------------------------
        private static void ConfigureLightingAndSky()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 95.0f;
            RenderSettings.fogEndDistance = 270.0f;
            RenderSettings.fogColor = new Color(0.57f, 0.68f, 0.71f);
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 0.78f;

            var skyMat = CreateMaterial(MaterialFolder + "/M_SkyboxGradient.mat", "Custom/GradientSkybox");
            skyMat.SetColor("_ZenithColor", new Color(0.25f, 0.55f, 0.84f));
            skyMat.SetColor("_HorizonColor", new Color(0.76f, 0.88f, 0.93f));
            skyMat.SetColor("_GroundColor", new Color(0.36f, 0.44f, 0.37f));
            skyMat.SetFloat("_Exponent", 1.55f);
            RenderSettings.skybox = skyMat;

            Light sun = null;
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (var light in lights)
            {
                if (light != null && light.type == LightType.Directional)
                {
                    sun = light;
                    break;
                }
            }

            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(48f, -34f, 0f);
                sun.color = new Color(1.0f, 0.91f, 0.76f);
                sun.intensity = 1.38f;
                sun.shadows = LightShadows.Soft;
                RenderSettings.sun = sun;
            }

            QualitySettings.shadowDistance = 60f;
            QualitySettings.shadowCascades = 4;
            QualitySettings.shadowResolution = UnityEngine.ShadowResolution.High;

            var timeManager = Object.FindFirstObjectByType<TimeManager>();
            if (timeManager != null)
            {
                var so = new SerializedObject(timeManager);
                var start = so.FindProperty("startHour");
                var current = so.FindProperty("currentHour");
                if (start != null) start.floatValue = 9.0f;
                if (current != null) current.floatValue = 9.0f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var lighting = Object.FindFirstObjectByType<TaigaLighting>();
            if (lighting != null)
            {
                var so = new SerializedObject(lighting);
                var dayFog = so.FindProperty("dayFogColor");
                var density = so.FindProperty("fogDensity");
                var useLinear = so.FindProperty("useLinearHaze");
                var hazeStart = so.FindProperty("hazeStart");
                var hazeEnd = so.FindProperty("hazeEnd");
                if (dayFog != null) dayFog.colorValue = new Color(0.57f, 0.68f, 0.71f);
                if (density != null) density.floatValue = 0.0005f;
                if (useLinear != null) useLinear.boolValue = true;
                if (hazeStart != null) hazeStart.floatValue = 95.0f;
                if (hazeEnd != null) hazeEnd.floatValue = 270.0f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            CreatePostProcessingVolume();

            // Weather module (clouds, cloud shadows, rain, thunderstorms).
            PerimeterWeatherSetup.EnsureRendererFeature();
            PerimeterWeatherSetup.EnsureWeatherSystemInScene();

            DynamicGI.UpdateEnvironment();
        }

        private static void CreatePostProcessingVolume()
        {
            var existing = GameObject.Find("GlobalVolume");
            if (existing != null) Object.DestroyImmediate(existing);

            string profilePath = "Assets/Settings/PerimeterLandscapeProfile.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath) != null)
            {
                AssetDatabase.DeleteAsset(profilePath);
            }

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.30f);
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.62f);
            bloom.tint.Override(new Color(1.0f, 0.94f, 0.86f));

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.12f);
            color.contrast.Override(16f);
            color.saturation.Override(18f);
            color.colorFilter.Override(new Color(1.0f, 0.99f, 0.97f));

            var whiteBalance = profile.Add<WhiteBalance>(true);
            whiteBalance.temperature.Override(6f);
            whiteBalance.tint.Override(2f);

            var splitToning = profile.Add<SplitToning>(true);
            splitToning.shadows.Override(new Color(0.22f, 0.28f, 0.38f));
            splitToning.highlights.Override(new Color(0.55f, 0.48f, 0.33f));
            splitToning.balance.Override(-8f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.17f);
            vignette.smoothness.Override(0.42f);
            vignette.rounded.Override(false);

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var go = new GameObject("GlobalVolume");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = profile;

            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null) data.renderPostProcessing = true;
            }
        }

        private static void BakeNavMesh()
        {
            var terrain = GameObject.Find("Terrain_Sculpt");
            if (terrain == null) return;
            var surface = terrain.GetComponent<NavMeshSurface>();
            if (surface != null)
            {
                try
                {
                    surface.BuildNavMesh();
                    Debug.Log("[PerimeterLandscapeBuilder] NavMesh rebuilt for the new terrain.");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[PerimeterLandscapeBuilder] NavMesh rebuild skipped: " + ex.Message);
                }
            }
        }

        // ------------------------------------------------------------------
        // Geometry helpers
        // ------------------------------------------------------------------
        private static Transform GetOrCreateRoot(string path)
        {
            string[] parts = path.Split('/');
            Transform current = null;
            foreach (var part in parts)
            {
                Transform found = current == null
                    ? GameObject.Find(part)?.transform
                    : current.Find(part);

                if (found == null)
                {
                    var go = new GameObject(part);
                    if (current != null) go.transform.SetParent(current, false);
                    found = go.transform;
                }
                current = found;
            }
            return current;
        }

        private static void ClearChildren(Transform parent)
        {
            var children = new List<GameObject>();
            for (int i = 0; i < parent.childCount; i++) children.Add(parent.GetChild(i).gameObject);
            foreach (var child in children) Object.DestroyImmediate(child);
        }

        private static void AddBox(MeshBuilder mb, Vector3 center, Vector3 size, float yaw, Color color)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 half = size * 0.5f;
            Vector3[] corners =
            {
                new Vector3(-half.x, -half.y, -half.z), new Vector3(half.x, -half.y, -half.z),
                new Vector3(half.x, -half.y, half.z), new Vector3(-half.x, -half.y, half.z),
                new Vector3(-half.x, half.y, -half.z), new Vector3(half.x, half.y, -half.z),
                new Vector3(half.x, half.y, half.z), new Vector3(-half.x, half.y, half.z)
            };

            int[] baseFaces =
            {
                0,1,2, 0,2,3,    // bottom
                4,6,5, 4,7,6,    // top
                0,5,1, 0,4,5,    // -z
                1,6,2, 1,5,6,    // +x
                2,7,3, 2,6,7,    // +z
                3,4,0, 3,7,4     // -x
            };

            float[] faceShades =
            {
                0.72f, 0.72f, 1.10f, 1.10f, 0.86f, 0.86f,
                0.92f, 0.92f, 0.80f, 0.80f, 0.88f, 0.88f
            };

            for (int f = 0; f < baseFaces.Length; f += 3)
            {
                float shade = faceShades[f / 3];
                Color c = new Color(color.r * shade, color.g * shade, color.b * shade, 1f);
                int a = mb.AddVertex(center + rot * corners[baseFaces[f]], c);
                int b = mb.AddVertex(center + rot * corners[baseFaces[f + 1]], c);
                int d = mb.AddVertex(center + rot * corners[baseFaces[f + 2]], c);
                mb.AddTriangle(a, b, d);
            }
        }

        private static void AddGableRoof(MeshBuilder mb, Vector3 basePos, Vector3 size, float yaw, Color color)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float hx = size.x * 0.5f;
            float hz = size.z * 0.5f;
            float height = size.y;

            Vector3 v0 = basePos + rot * new Vector3(-hx, 0f, -hz);
            Vector3 v1 = basePos + rot * new Vector3(hx, 0f, -hz);
            Vector3 v2 = basePos + rot * new Vector3(hx, 0f, hz);
            Vector3 v3 = basePos + rot * new Vector3(-hx, 0f, hz);
            Vector3 ridgeL = basePos + rot * new Vector3(-hx, height, 0f);
            Vector3 ridgeR = basePos + rot * new Vector3(hx, height, 0f);

            Color slopeA = new Color(color.r * 1.08f, color.g * 1.08f, color.b * 1.08f);
            Color slopeB = new Color(color.r * 0.78f, color.g * 0.78f, color.b * 0.78f);
            Color end = new Color(color.r * 0.92f, color.g * 0.92f, color.b * 0.92f);

            // North slope (z = -hz -> ridge).
            AddTri(mb, v0, v1, ridgeR, slopeA);
            AddTri(mb, v0, ridgeR, ridgeL, slopeA);
            // South slope (z = +hz -> ridge).
            AddTri(mb, v3, ridgeR, ridgeL, slopeB);
            AddTri(mb, v3, v2, ridgeR, slopeB);
            // Gable ends.
            AddTri(mb, v0, v3, ridgeL, end);
            AddTri(mb, v1, ridgeR, v2, end);
            // Underside.
            AddTri(mb, v0, v2, v1, slopeB);
            AddTri(mb, v0, v3, v2, slopeB);
        }

        private static void AddTri(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            int i0 = mb.AddVertex(a, color);
            int i1 = mb.AddVertex(b, color);
            int i2 = mb.AddVertex(c, color);
            mb.AddTriangle(i0, i1, i2);
        }

        private static void AddCylinder(MeshBuilder mb, Vector3 basePos, float radius, float height, Color color, int sides = 10)
        {
            Color top = new Color(color.r * 1.12f, color.g * 1.12f, color.b * 1.12f);
            int topCenter = mb.AddVertex(basePos + Vector3.up * height, top);
            int bottomCenter = mb.AddVertex(basePos, color);
            int topStart = mb.Vertices.Count;
            int bottomStart = topStart + sides;

            for (int i = 0; i < sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2.0f;
                float x = Mathf.Cos(a) * radius;
                float z = Mathf.Sin(a) * radius;
                mb.AddVertex(basePos + new Vector3(x, height, z), top);
                mb.AddVertex(basePos + new Vector3(x, 0f, z), color);
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                mb.AddTriangle(topCenter, topStart + next, topStart + i);
                mb.AddTriangle(bottomCenter, bottomStart + i, bottomStart + next);
                mb.AddQuad(bottomStart + i, topStart + i, topStart + next, bottomStart + next);
            }
        }

        private static void AddDisc(MeshBuilder mb, Vector3 center, float radius, int segments, Color inner, Color outer)
        {
            int c = mb.AddVertex(center, inner);
            int ringStart = mb.Vertices.Count;
            for (int i = 0; i < segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2.0f;
                mb.AddVertex(center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius), outer);
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                mb.AddTriangle(c, ringStart + next, ringStart + i);
            }
        }

        private static void AddCrystal(MeshBuilder mb, Vector3 basePos, float scale, Color color)
        {
            int sides = 5;
            float height = 3.0f * scale;
            float radius = 0.45f * scale;
            int apex = mb.AddVertex(basePos + Vector3.up * height, color);
            int ringStart = mb.Vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2.0f;
                mb.AddVertex(basePos + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius), color * 0.8f);
            }
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                mb.AddTriangle(apex, ringStart + next, ringStart + i);
            }
        }

        // ------------------------------------------------------------------
        // Screenshot capture
        // ------------------------------------------------------------------
        private static void CaptureCamera(Vector3 position, Vector3 lookAt, float fov, string path, int width, int height,
            bool aerialFog = false)
        {
            var existing = GameObject.Find("__PerimeterCaptureCamera");
            if (existing != null) Object.DestroyImmediate(existing);

            bool oldFog = RenderSettings.fog;
            FogMode oldFogMode = RenderSettings.fogMode;
            float oldFogDensity = RenderSettings.fogDensity;
            float oldFogStart = RenderSettings.fogStartDistance;
            float oldFogEnd = RenderSettings.fogEndDistance;
            Color oldFogColor = RenderSettings.fogColor;

            if (aerialFog)
            {
                // Aerial screenshot: keep atmospheric depth, but far weaker than the
                // 50-110m gameplay haze so the whole map stays readable.
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogDensity = 0.0004f;
                RenderSettings.fogColor = new Color(0.74f, 0.85f, 0.89f);
            }

            var go = new GameObject("__PerimeterCaptureCamera");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 10000f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.transform.position = position;
            cam.transform.LookAt(lookAt);
            cam.allowHDR = true;
            cam.allowMSAA = true;

            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;

            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);

            AssetDatabase.Refresh();
            Debug.Log("[PerimeterLandscapeBuilder] Screenshot saved: " + path);

            RenderSettings.fog = oldFog;
            RenderSettings.fogMode = oldFogMode;
            RenderSettings.fogDensity = oldFogDensity;
            RenderSettings.fogStartDistance = oldFogStart;
            RenderSettings.fogEndDistance = oldFogEnd;
            RenderSettings.fogColor = oldFogColor;
        }
    }
}
