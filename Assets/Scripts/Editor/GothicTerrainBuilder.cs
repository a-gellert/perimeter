using System;
using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Perimeter.Building;
using Perimeter.Environment;
using Perimeter.Player;
using Object = UnityEngine.Object;

namespace Perimeter.Editor
{
    /// <summary>
    /// Converts Perimeter into the Gothic 3 / Cedar Valley visual style using:
    ///  1. Native multi-level Unity Terrain (513x513 heightmap, terraces, descents, switchbacks, cliffs)
    ///  2. 4 mobile-compressed 512x512 TerrainLayers + distance-culled grass details
    ///  3. 3 compact 512x512 atlases + SRP-Batcher Vertex-AO shaders (CedarAtlasLit / CedarFoliageCutout)
    ///  4. Refined Blender FBX prefabs (Cabin, Palisade, Gate, Watchtower, Pines, Axe, Cliff Rocks)
    ///  5. Gothic 3 daylight haze & mobile URP settings
    /// </summary>
    public static class GothicTerrainBuilder
    {
        private const string CedarRoot = "Assets/Art/CedarValley";
        private const string TexRoot = CedarRoot + "/Textures";
        private const string ModelRoot = CedarRoot + "/Models";
        private const string MatRoot = CedarRoot + "/Materials";
        private const string LayerRoot = CedarRoot + "/TerrainLayers";
        private const string TerrainDataPath = CedarRoot + "/GothicTerrainData.asset";

        private const float WorldSize = 1000f;
        private const float WorldHalf = 500f;
        private const float TerrainBaseY = -5f;
        private const float MaxTerrainHeight = 180f;
        private const int HeightRes = 513;
        private const int AlphaRes = 512;
        private const int DetailRes = 256;

        // Key gameplay anchors (preserved from PerimeterLandscapeBuilder)
        private static readonly Vector2 BaseCenter = new Vector2(380f, 204f);
        private static readonly Vector2 SporeCenter = new Vector2(175f, -55f);
        private static readonly Vector2 TownCenter = new Vector2(-355f, -65f);
        private static readonly Vector2 QuarryCenter = new Vector2(40f, -385f);
        private static readonly Vector2 BridgePoint = new Vector2(255f, 355f);

        private struct RoadSegment
        {
            public Vector2 A;
            public Vector2 B;
            public float HalfWidth;
        }

        private static readonly List<RoadSegment> RoadSegments = new List<RoadSegment>();

        [MenuItem("Perimeter/Landscape/Build Gothic 3 Terrain & Visuals", false, 1)]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Perimeter", "Exit Play Mode before rebuilding.", "OK");
                return;
            }

            try
            {
                EditorUtility.DisplayProgressBar("Gothic 3 Overhaul", "Configuring mobile textures & materials...", 0.08f);
                EnsureFolders();
                ConfigureTexturesForMobile();
                var mats = CreateCedarMaterials();

                EditorUtility.DisplayProgressBar("Gothic 3 Overhaul", "Sculpting multi-level Unity Terrain...", 0.25f);
                BuildRoadNetwork();
                Terrain terrain = BuildGothicUnityTerrain(mats);

                EditorUtility.DisplayProgressBar("Gothic 3 Overhaul", "Upgrading prefabs & weapon visual...", 0.55f);
                UpgradePrefabs(mats);

                EditorUtility.DisplayProgressBar("Gothic 3 Overhaul", "Snapping scene, scattering rocks & forest...", 0.72f);
                SnapSceneAndPlaceLandmarks(terrain, mats);
                RebuildChoppableForest(terrain, mats);

                EditorUtility.DisplayProgressBar("Gothic 3 Overhaul", "Applying Gothic 3 lighting & mobile URP...", 0.88f);
                ApplyGothic3LightingAndMobileSettings();
                RebuildNavMesh(terrain);

                var scene = EditorSceneManager.GetActiveScene();
                if (!string.IsNullOrEmpty(scene.path))
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                CapturePreviewScreenshots(terrain);
                Debug.Log("[GothicTerrainBuilder] Gothic 3 terrain, models, lighting, and mobile pipeline applied.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("Perimeter/Landscape/Apply Mobile Quality & Texture Settings", false, 2)]
        public static void ApplyMobileOnly()
        {
            EnsureFolders();
            ConfigureTexturesForMobile();
            ApplyMobileRPSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[GothicTerrainBuilder] Mobile texture ASTC & URP settings applied.");
        }

        private static void EnsureFolders()
        {
            EnsureFolder("Assets/Art");
            EnsureFolder(CedarRoot);
            EnsureFolder(TexRoot);
            EnsureFolder(ModelRoot);
            EnsureFolder(MatRoot);
            EnsureFolder(LayerRoot);
            EnsureFolder("Assets/Screenshots");
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        // ------------------------------------------------------------------
        // 1. Mobile Texture & Material Setup
        // ------------------------------------------------------------------
        private static void ConfigureTexturesForMobile()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { TexRoot });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;

                string file = Path.GetFileNameWithoutExtension(path);
                bool isTerrainTile = file.StartsWith("T_Terr_");
                bool isFoliage = file == "T_Foliage_Cutout";

                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.alphaIsTransparency = isFoliage;
                imp.mipmapEnabled = true;
                imp.filterMode = FilterMode.Bilinear;
                imp.anisoLevel = 2;
                imp.wrapMode = isTerrainTile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                imp.maxTextureSize = 512;

                var android = imp.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.maxTextureSize = 512;
                android.format = isFoliage ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(android);

                imp.SaveAndReimport();
            }

            // Ensure FBX models preserve readable vertex colors & clean scale
            string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { ModelRoot });
            foreach (string guid in modelGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mImp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mImp == null) continue;
                mImp.globalScale = 1f;
                mImp.isReadable = true;
                mImp.materialImportMode = ModelImporterMaterialImportMode.None;
                mImp.SaveAndReimport();
            }
        }

        private sealed class CedarMaterialSet
        {
            public Material WoodTrim;
            public Material FoliageCutout;
            public Material PropsMetalStone;
            public Material WindowEmissive;
            public Material CliffRock;
            public Material PineInstanced;
        }

        private static CedarMaterialSet CreateCedarMaterials()
        {
            var set = new CedarMaterialSet();
            Texture2D texWood = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/T_Wood_Trim.png");
            Texture2D texFol = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/T_Foliage_Cutout.png");
            Texture2D texProps = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/T_Props_Metal_Stone.png");
            Texture2D texTerr = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/T_Terrain_Layers.png");

            set.WoodTrim = CreateOrUpdateMat(MatRoot + "/M_Cedar_WoodTrim.mat", "Custom/CedarAtlasLit", m =>
            {
                m.SetTexture("_BaseMap", texWood);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_VertexColorStrength", 1f);
                m.SetFloat("_Smoothness", 0.14f);
                m.SetFloat("_Metallic", 0f);
                m.enableInstancing = true;
            });

            set.FoliageCutout = CreateOrUpdateMat(MatRoot + "/M_Cedar_FoliageCutout.mat", "Custom/CedarFoliageCutout", m =>
            {
                m.SetTexture("_BaseMap", texFol);
                m.SetColor("_BaseColor", new Color(1.06f, 1.08f, 0.96f, 1f));
                m.SetFloat("_Cutoff", 0.42f);
                m.SetFloat("_VertexColorStrength", 1f);
                m.SetFloat("_WindSpeed", 1.5f);
                m.SetFloat("_WindStrength", 0.04f);
                m.enableInstancing = true;
            });

            set.PropsMetalStone = CreateOrUpdateMat(MatRoot + "/M_Cedar_PropsMetalStone.mat", "Custom/CedarAtlasLit", m =>
            {
                m.SetTexture("_BaseMap", texProps);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_VertexColorStrength", 1f);
                m.SetFloat("_Smoothness", 0.28f);
                m.SetFloat("_Metallic", 0.14f);
                m.enableInstancing = true;
            });

            set.WindowEmissive = CreateOrUpdateMat(MatRoot + "/M_Cedar_WindowEmissive.mat", "Custom/CedarAtlasLit", m =>
            {
                m.SetTexture("_BaseMap", texProps);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_VertexColorStrength", 0.5f);
                m.SetFloat("_Smoothness", 0.35f);
                m.SetColor("_EmissionColor", new Color(1.0f, 0.56f, 0.14f, 1f) * 2.6f);
                m.SetFloat("_EmissionFromBase", 1f);
                m.enableInstancing = true;
            });

            set.CliffRock = CreateOrUpdateMat(MatRoot + "/M_Cedar_CliffRock.mat", "Custom/CedarAtlasLit", m =>
            {
                m.SetTexture("_BaseMap", texTerr);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_VertexColorStrength", 1f);
                m.SetFloat("_Smoothness", 0.08f);
                m.SetFloat("_Metallic", 0f);
                m.enableInstancing = true;
            });

            set.PineInstanced = set.WoodTrim;
            return set;
        }

        private static Material CreateOrUpdateMat(string path, string shaderName, Action<Material> setup)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            setup?.Invoke(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------
        // 2. Multi-Level Gothic 3 Terrain Math & Unity TerrainData
        // ------------------------------------------------------------------
        private static void BuildRoadNetwork()
        {
            RoadSegments.Clear();

            // Main switchback road from Warden Outpost Plateau (380,204) down to Bridge (255,355)
            AddPolyline(new[]
            {
                new Vector2(380f, 224f),
                new Vector2(362f, 248f),
                new Vector2(325f, 258f),
                new Vector2(342f, 295f),
                new Vector2(292f, 326f),
                new Vector2(255f, 345f)
            }, 4.5f);

            // Valley highway: Bridge -> Central Valley -> Abandoned Gas Station / Town
            AddPolyline(new[]
            {
                new Vector2(255f, 345f),
                new Vector2(180f, 240f),
                new Vector2(85f, 155f),
                new Vector2(-45f, 95f),
                new Vector2(-185f, 25f),
                new Vector2(-320f, -40f),
                new Vector2(-355f, -65f)
            }, 4.8f);

            // Switchback mountain climb from Central Valley up to Northern Quarry Shelf (40,-385)
            AddPolyline(new[]
            {
                new Vector2(85f, 155f),
                new Vector2(90f, 35f),
                new Vector2(55f, -95f),
                new Vector2(-35f, -210f),
                new Vector2(68f, -285f),
                new Vector2(-15f, -345f),
                new Vector2(40f, -385f)
            }, 4.2f);
        }

        private static void AddPolyline(Vector2[] pts, float halfWidth)
        {
            for (int i = 0; i < pts.Length - 1; i++)
            {
                RoadSegments.Add(new RoadSegment { A = pts[i], B = pts[i + 1], HalfWidth = halfWidth });
            }
        }

        private static float DistanceToRoads(float x, float z, out float roadWidth)
        {
            Vector2 p = new Vector2(x, z);
            float best = float.MaxValue;
            roadWidth = 4.5f;
            for (int i = 0; i < RoadSegments.Count; i++)
            {
                var seg = RoadSegments[i];
                Vector2 ab = seg.B - seg.A;
                float len2 = Vector2.Dot(ab, ab);
                float t = len2 > 1e-4f ? Mathf.Clamp01(Vector2.Dot(p - seg.A, ab) / len2) : 0f;
                Vector2 proj = seg.A + ab * t;
                float d = Vector2.Distance(p, proj);
                if (d < best)
                {
                    best = d;
                    roadWidth = seg.HalfWidth;
                }
            }
            return best;
        }

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float Fbm(float x, float z, int octaves)
        {
            float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Mathf.PerlinNoise(x * freq + 137.5f, z * freq + 291.3f) * amp;
                norm += amp;
                freq *= 2.04f;
                amp *= 0.5f;
            }
            return sum / Mathf.Max(0.0001f, norm);
        }

        private static float TerraceStep(float h, float stepSize, float sharpness)
        {
            float q = h / stepSize;
            float f = Mathf.Floor(q);
            float frac = q - f;
            float warped = Mathf.Lerp(frac, Smooth01(frac), sharpness);
            return (f + warped) * stepSize;
        }

        private static float RiverZ(float x)
        {
            return 355f + 36f * Mathf.Sin((x + 70f) / 165f) + 11f * Mathf.Sin(x / 48f + 1.1f);
        }

        private static float EvaluateGothicHeight(float x, float z)
        {
            // Base undulating valley floor (14m .. 26m)
            float h = 15.5f;
            h += (Fbm(x * 0.0045f, z * 0.0045f, 4) - 0.5f) * 14f;
            h += (Fbm(x * 0.016f + 11f, z * 0.016f - 7f, 3) - 0.5f) * 4.5f;

            // Gothic 3 multi-level plateau terraces (stepped rocky strata shelves)
            float plateauField = Fbm(x * 0.0032f + 41f, z * 0.0032f + 19f, 3);
            if (plateauField > 0.48f)
            {
                float lift = Smooth01((plateauField - 0.48f) / 0.25f) * 24f;
                h += TerraceStep(lift, 7.5f, 0.78f);
            }

            // Dramatic Northern Mountain Massif (Quarries, steep descents, jagged peaks)
            float northFactor = Smooth01(Mathf.InverseLerp(-120f, -440f, z));
            float ridgeNoise = 1f - Mathf.Abs(Fbm(x * 0.0048f + 5f, z * 0.0048f - 3f, 4) * 2f - 1f);
            float mountainH = northFactor * (55f + 98f * ridgeNoise * ridgeNoise);
            h += TerraceStep(mountainH, 14f, 0.55f);

            // Western & Eastern valley rim cliffs (contain the world naturally like Gothic 3)
            float rimW = Smooth01(Mathf.InverseLerp(-360f, -495f, x));
            float rimE = Smooth01(Mathf.InverseLerp(395f, 495f, x));
            float rimS = Smooth01(Mathf.InverseLerp(435f, 495f, z));
            h += (rimW + rimE) * (24f + 26f * Fbm(x * 0.007f, z * 0.007f, 3));
            h += rimS * 22f;

            // Southern River Canyon & Waterfall gorge (world Y = -3.5m below WaterLevel=1.35m)
            float rz = RiverZ(x);
            float dz = Mathf.Abs(z - rz);
            float flood = 1f - Smooth01((dz - 26f) / 60f);
            h = Mathf.Lerp(h, 5.0f, flood * 0.65f);
            float channel = 1f - Smooth01((dz - 14f) / 22f);
            h = Mathf.Lerp(h, -3.5f, channel);

            // Warden Outpost Plateau (380, 204): raised cliff-rimmed plateau at Y = 26.5m!
            float dBase = Vector2.Distance(new Vector2(x, z), BaseCenter);
            float baseMask = 1f - Smooth01((dBase - 38f) / 24f);
            h = Mathf.Lerp(h, 26.5f, baseMask);

            // Town / Gas Station terrace pad
            float dTown = Vector2.Distance(new Vector2(x, z), TownCenter);
            h = Mathf.Lerp(h, 14.5f, (1f - Smooth01((dTown - 46f) / 36f)) * 0.90f);

            // Quarry shelf
            float dQuarry = Vector2.Distance(new Vector2(x, z), QuarryCenter);
            h = Mathf.Lerp(h, 96f, 1f - Smooth01((dQuarry - 20f) / 26f));

            // Spore hollow depression
            float dSpore = Vector2.Distance(new Vector2(x, z), SporeCenter);
            h -= (1f - Smooth01((dSpore - 16f) / 48f)) * 5.0f;

            // Carve walkable switchback roads smoothly between elevation levels!
            float roadDist = DistanceToRoads(x, z, out float roadHW);
            if (roadDist < roadHW + 9f)
            {
                float blend = 1f - Smooth01((roadDist - roadHW) / 9f);
                float hAvg = 0.25f * (h + BaseHeightAtAnchor(x + 12f, z) + BaseHeightAtAnchor(x - 12f, z) + BaseHeightAtAnchor(x, z + 12f));
                float targetRoadY = Mathf.Lerp(h, hAvg, 0.65f);
                h = Mathf.Lerp(h, targetRoadY, blend * 0.75f);
            }

            // Convert world height to terrain-local [0..MaxTerrainHeight]
            return Mathf.Clamp(h - TerrainBaseY, 0.2f, MaxTerrainHeight - 2f);
        }

        private static float BaseHeightAtAnchor(float x, float z)
        {
            float dBase = Vector2.Distance(new Vector2(x, z), BaseCenter);
            if (dBase < 60f) return 26.5f;
            float dQuarry = Vector2.Distance(new Vector2(x, z), QuarryCenter);
            if (dQuarry < 45f) return 96f;
            float dTown = Vector2.Distance(new Vector2(x, z), TownCenter);
            if (dTown < 65f) return 14.5f;
            float northFactor = Smooth01(Mathf.InverseLerp(-120f, -440f, z));
            return 16f + northFactor * 80f;
        }

        private static TerrainLayer CreateTerrainLayer(string name, Texture2D tex, float tileSize)
        {
            string path = LayerRoot + "/" + name + ".terrainlayer";
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }
            layer.diffuseTexture = tex;
            layer.tileSize = new Vector2(tileSize, tileSize);
            layer.metallic = 0f;
            layer.smoothness = 0.08f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static Terrain BuildGothicUnityTerrain(CedarMaterialSet mats)
        {
            // Remove legacy flat-shaded terrain meshes while preserving Landscape/Water & Bridge
            foreach (string legacyName in new[] { "Terrain_Sculpt", "TerrainBorderSkirt", "WorldGroundPlane", "Landscape/Roads", "Landscape/Terrain" })
            {
                GameObject old = GameObject.Find(legacyName);
                if (old != null) Object.DestroyImmediate(old);
            }

            TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            if (data == null)
            {
                data = new TerrainData();
                AssetDatabase.CreateAsset(data, TerrainDataPath);
            }

            data.heightmapResolution = HeightRes;
            data.size = new Vector3(WorldSize, MaxTerrainHeight, WorldSize);
            data.alphamapResolution = AlphaRes;
            data.baseMapResolution = 256;
            data.SetDetailResolution(DetailRes, 16);

            // 1. Paint Heightmap (note: Unity Terrain heights[zIdx, xIdx]!)
            float[,] heights = new float[HeightRes, HeightRes];
            for (int z = 0; z < HeightRes; z++)
            {
                float wz = -WorldHalf + (z / (float)(HeightRes - 1)) * WorldSize;
                for (int x = 0; x < HeightRes; x++)
                {
                    float wx = -WorldHalf + (x / (float)(HeightRes - 1)) * WorldSize;
                    heights[z, x] = EvaluateGothicHeight(wx, wz) / MaxTerrainHeight;
                }
            }
            data.SetHeights(0, 0, heights);

            // 2. Create 4 512x512 TerrainLayers
            var texGrass = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/T_Terr_GrassMoss.png");
            var texDirt = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/T_Terr_DirtTrail.png");
            var texForest = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/T_Terr_ForestFloor.png");
            var texRock = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/T_Terr_CliffRock.png");

            data.terrainLayers = new[]
            {
                CreateTerrainLayer("TL_GrassMoss", texGrass, 10f),
                CreateTerrainLayer("TL_DirtTrail", texDirt, 8f),
                CreateTerrainLayer("TL_ForestFloor", texForest, 12f),
                CreateTerrainLayer("TL_CliffRock", texRock, 16f)
            };

            // 3. Paint Splatmap (Grass, Dirt, Forest Floor, Cliff Rock)
            float[,,] splat = new float[AlphaRes, AlphaRes, 4];
            for (int z = 0; z < AlphaRes; z++)
            {
                float v = z / (float)(AlphaRes - 1);
                float wz = -WorldHalf + v * WorldSize;
                for (int x = 0; x < AlphaRes; x++)
                {
                    float u = x / (float)(AlphaRes - 1);
                    float wx = -WorldHalf + u * WorldSize;

                    float steep = data.GetSteepness(u, v);
                    float wy = data.GetInterpolatedHeight(u, v) + TerrainBaseY;
                    float roadDist = DistanceToRoads(wx, wz, out float roadHW);

                    float wRock = Smooth01((steep - 22f) / 14f);
                    if (wy > 78f) wRock = Mathf.Max(wRock, Smooth01((wy - 78f) / 28f) * 0.75f);

                    float wRoad = 1f - Smooth01((roadDist - roadHW * 0.7f) / 4.2f);
                    float dBase = Vector2.Distance(new Vector2(wx, wz), BaseCenter);
                    if (dBase < 16f) wRoad = Mathf.Max(wRoad, 0.72f);

                    float forestNoise = Fbm(wx * 0.015f + 77f, wz * 0.015f - 33f, 2);
                    float wForest = Smooth01((wy - 22f) / 16f) * 0.55f + Smooth01((forestNoise - 0.50f) / 0.22f) * 0.65f;
                    wForest *= (1f - wRoad) * (1f - wRock);

                    float wGrass = Mathf.Max(0.05f, 1f - wRock - wRoad - wForest);
                    float sum = wGrass + wRoad + wForest + wRock;
                    splat[z, x, 0] = wGrass / sum;
                    splat[z, x, 1] = wRoad / sum;
                    splat[z, x, 2] = wForest / sum;
                    splat[z, x, 3] = wRock / sum;
                }
            }
            data.SetAlphamaps(0, 0, splat);

            // 4. Mobile-budgeted Detail Grass using PF_DetailGrass prefab with CedarFoliageCutout
            Mesh grassMesh = LoadFirstMesh(ModelRoot + "/FOL_Grass_01.fbx");
            if (grassMesh != null)
            {
                Mesh detailGrassMesh = Object.Instantiate(grassMesh);
                detailGrassMesh.name = "FOL_Grass_TerrainDetail";
                Vector3[] verts = detailGrassMesh.vertices;
                for (int vi = 0; vi < verts.Length; vi++) verts[vi].y -= 0.08f;
                detailGrassMesh.vertices = verts;
                detailGrassMesh.RecalculateBounds();
                string detailGrassMeshPath = CedarRoot + "/FOL_Grass_TerrainDetail.asset";
                AssetDatabase.DeleteAsset(detailGrassMeshPath);
                AssetDatabase.CreateAsset(detailGrassMesh, detailGrassMeshPath);

                string grassPrefabPath = CedarRoot + "/PF_DetailGrass.prefab";
                GameObject tmp = new GameObject("PF_DetailGrass", typeof(MeshFilter), typeof(MeshRenderer));
                tmp.GetComponent<MeshFilter>().sharedMesh = detailGrassMesh;
                tmp.GetComponent<MeshRenderer>().sharedMaterial = mats.FoliageCutout;
                GameObject grassPrefab = PrefabUtility.SaveAsPrefabAsset(tmp, grassPrefabPath);
                Object.DestroyImmediate(tmp);

                var proto = new DetailPrototype
                {
                    prototype = grassPrefab,
                    usePrototypeMesh = true,
                    renderMode = DetailRenderMode.VertexLit,
                    useInstancing = true,
                    minWidth = 0.75f,
                    maxWidth = 1.25f,
                    minHeight = 0.65f,
                    maxHeight = 1.15f,
                    healthyColor = new Color(0.92f, 0.98f, 0.84f),
                    dryColor = new Color(0.76f, 0.70f, 0.44f)
                };
                data.detailPrototypes = new[] { proto };

                int[,] detailMap = new int[DetailRes, DetailRes];
                for (int z = 0; z < DetailRes; z++)
                {
                    float v = z / (float)(DetailRes - 1);
                    float wz = -WorldHalf + v * WorldSize;
                    for (int x = 0; x < DetailRes; x++)
                    {
                        float u = x / (float)(DetailRes - 1);
                        float wx = -WorldHalf + u * WorldSize;
                        float steep = data.GetSteepness(u, v);
                        float roadDist = DistanceToRoads(wx, wz, out float rHW);
                        float wy = data.GetInterpolatedHeight(u, v) + TerrainBaseY;
                        if (steep < 20f && roadDist > rHW + 1.5f && wy > 3f && wy < 65f)
                        {
                            float clump = Fbm(wx * 0.08f, wz * 0.08f, 2);
                            detailMap[z, x] = clump > 0.46f ? 2 : 0;
                        }
                    }
                }
                data.SetDetailLayer(0, 0, 0, detailMap);
            }

            EditorUtility.SetDirty(data);

            // 5. Create Terrain GameObject named "Terrain_Sculpt" on Ground layer
            GameObject terrainGo = Terrain.CreateTerrainGameObject(data);
            terrainGo.name = "Terrain_Sculpt";
            int groundLayer = LayerMask.NameToLayer("Ground");
            terrainGo.layer = groundLayer >= 0 ? groundLayer : 6;
            terrainGo.transform.position = new Vector3(-WorldHalf, TerrainBaseY, -WorldHalf);

            Terrain terrain = terrainGo.GetComponent<Terrain>();
            terrain.heightmapPixelError = 16f; // mobile friendly LOD
            terrain.basemapDistance = 120f;
            terrain.detailObjectDistance = 22f;
            terrain.detailObjectDensity = 0.45f;
            terrain.shadowCastingMode = ShadowCastingMode.Off;

            Material terrMat = CreateOrUpdateMat(MatRoot + "/M_GothicTerrain.mat", "Universal Render Pipeline/Terrain/Lit", m =>
            {
                m.SetFloat("_Smoothness", 0.05f);
            });
            terrain.materialTemplate = terrMat;

            var tc = terrainGo.GetComponent<TerrainCollider>();
            if (tc != null) tc.terrainData = data;
            Physics.SyncTransforms();

            var nav = terrainGo.GetComponent<NavMeshSurface>();
            if (nav == null) nav = terrainGo.AddComponent<NavMeshSurface>();
            nav.collectObjects = CollectObjects.All;
            nav.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;

            return terrain;
        }

        // ------------------------------------------------------------------
        // 3. Upgrade Prefabs with Refined Gothic 3 Blender Models
        // ------------------------------------------------------------------
        private static Mesh LoadFirstMesh(string fbxPath, string nameContains = null)
        {
            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (obj is Mesh m)
                {
                    if (string.IsNullOrEmpty(nameContains) || m.name.Contains(nameContains))
                        return m;
                }
            }
            return null;
        }

        private static void UpgradePrefabs(CedarMaterialSet mats)
        {
            // Cabin
            UpgradeSimpleVisualPrefab("Assets/Prefabs/WardenCabin.prefab", ModelRoot + "/BLD_RangerCabin.fbx",
                new[] { mats.WoodTrim, mats.PropsMetalStone, mats.WindowEmissive }, Vector3.one);

            // Palisade (Ghost + Completed)
            UpgradeGhostCompletedPrefab("Assets/Prefabs/PalisadeWall.prefab", ModelRoot + "/BLD_Palisade_3m.fbx",
                new[] { mats.WoodTrim });

            // Watchtower (Ghost + Completed)
            UpgradeGhostCompletedPrefab("Assets/Prefabs/Watchtower.prefab", ModelRoot + "/BLD_Watchtower.fbx",
                new[] { mats.WoodTrim });

            // Pine Tree
            UpgradeSimpleVisualPrefab("Assets/Prefabs/ChoppablePineTree.prefab", ModelRoot + "/TREE_Pine_01.fbx",
                new[] { mats.WoodTrim, mats.FoliageCutout }, Vector3.one);

            // Log Item
            UpgradeSimpleVisualPrefab("Assets/Prefabs/LogItem.prefab", ModelRoot + "/PROP_Log_220cm.fbx",
                new[] { mats.WoodTrim }, new Vector3(0.85f, 0.85f, 0.85f));

            // Player Prefab: WPN_Axe visual + Gothic procedural fist gloves
            UpgradePlayerPrefab(mats);
        }

        private static void UpgradeSimpleVisualPrefab(string prefabPath, string fbxPath, Material[] matSlots, Vector3 scale)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return;
            try
            {
                Mesh mesh = LoadFirstMesh(fbxPath);
                if (mesh == null) return;
                Transform vis = root.transform.Find("Visual") ?? root.transform.Find("LowPolyVisual");
                if (vis != null)
                {
                    vis.localPosition = Vector3.zero;
                    vis.localRotation = Quaternion.identity;
                    vis.localScale = scale;
                    var mf = vis.GetComponent<MeshFilter>();
                    var mr = vis.GetComponent<MeshRenderer>();
                    if (mf != null) mf.sharedMesh = mesh;
                    if (mr != null)
                    {
                        int n = Mathf.Max(1, mesh.subMeshCount);
                        var assigned = new Material[n];
                        for (int i = 0; i < n; i++) assigned[i] = matSlots[Mathf.Min(i, matSlots.Length - 1)];
                        mr.sharedMaterials = assigned;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void UpgradeGhostCompletedPrefab(string prefabPath, string fbxPath, Material[] matSlots)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return;
            try
            {
                Mesh mesh = LoadFirstMesh(fbxPath);
                if (mesh == null) return;

                foreach (string childName in new[] { "GhostVisual", "CompletedVisual" })
                {
                    Transform t = root.transform.Find(childName);
                    if (t == null) continue;
                    t.localPosition = Vector3.zero;
                    t.localRotation = Quaternion.identity;
                    t.localScale = Vector3.one;
                    var mf = t.GetComponent<MeshFilter>();
                    var mr = t.GetComponent<MeshRenderer>();
                    if (mf != null) mf.sharedMesh = mesh;
                    if (mr != null && childName == "CompletedVisual")
                    {
                        int n = Mathf.Max(1, mesh.subMeshCount);
                        var assigned = new Material[n];
                        for (int i = 0; i < n; i++) assigned[i] = matSlots[Mathf.Min(i, matSlots.Length - 1)];
                        mr.sharedMaterials = assigned;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void UpgradePlayerPrefab(CedarMaterialSet mats)
        {
            string playerPath = "Assets/Prefabs/Player.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(playerPath);
            if (root == null) return;
            try
            {
                Transform axeTr = root.transform.Find("Head/HandSlot/AxeWeapon");
                if (axeTr != null)
                {
                    axeTr.localPosition = new Vector3(0.22f, -0.11f, 0.22f);
                    axeTr.localRotation = Quaternion.Euler(14f, 110f, -12f);
                }

                Mesh axeMesh = LoadFirstMesh(ModelRoot + "/WPN_Axe.fbx");
                Transform axeVisual = root.transform.Find("Head/HandSlot/AxeWeapon/Visual");
                if (axeMesh != null && axeVisual != null)
                {
                    var mf = axeVisual.GetComponent<MeshFilter>();
                    var mr = axeVisual.GetComponent<MeshRenderer>();
                    if (mf != null) mf.sharedMesh = axeMesh;
                    if (mr != null)
                    {
                        int n = Mathf.Max(1, axeMesh.subMeshCount);
                        var arr = new Material[n];
                        arr[0] = mats.WoodTrim;
                        if (n > 1) arr[1] = mats.PropsMetalStone;
                        mr.sharedMaterials = arr;
                    }
                    axeVisual.localPosition = new Vector3(0f, -0.22f, 0f);
                    axeVisual.localRotation = Quaternion.Euler(0f, 0f, 0f);
                    axeVisual.localScale = Vector3.one * 0.92f;
                }

                // Enable the improved fingerless-gloved procedural fist & refreshed axe grip
                Transform handsTr = root.transform.Find("Head/HandsRig");
                if (handsTr != null)
                {
                    var hands = handsTr.GetComponent<FirstPersonHands>();
                    if (hands != null)
                    {
                        var so = new SerializedObject(hands);
                        so.FindProperty("useProceduralFist").boolValue = true;
                        so.FindProperty("poseRollVersion").intValue = 6; // triggers migration to v7 on next Initialize
                        so.ApplyModifiedPropertiesWithoutUndo();
                        hands.InitializeDefaultPoses();
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, playerPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ------------------------------------------------------------------
        // 4. Snap Scene Objects, Scatter Gothic Cliff Rocks, Rebuild Forest
        // ------------------------------------------------------------------
        private static float SampleWorldY(Terrain terrain, Vector3 worldPos)
        {
            float u = Mathf.Clamp01((worldPos.x - terrain.transform.position.x) / WorldSize);
            float v = Mathf.Clamp01((worldPos.z - terrain.transform.position.z) / WorldSize);
            return terrain.terrainData.GetInterpolatedHeight(u, v) + terrain.transform.position.y;
        }

        private static void SnapSceneAndPlaceLandmarks(Terrain terrain, CedarMaterialSet mats)
        {
            // Remove stale distant forest silhouette & old heightmap floating landscape sub-groups (including Vegetation bushes)
            foreach (string staleName in new[]
            {
                "DistantForest", "Landscape/Props", "Landscape/Rocks", "Landscape/Vegetation",
                "Landscape/Meadows", "Landscape/Quarry", "Landscape/SporeZone", "Landscape/CaveMouth",
                "Landscape/Grove", "Landscape/Water/RiverbedRocks", "Landscape/Water/RiverKelp"
            })
            {
                var stale = GameObject.Find(staleName);
                if (stale != null) Object.DestroyImmediate(stale);
            }

            // Snap Player, WardenCabin, NPCs, Campfire, Walls, Trees onto new Terrain height
            foreach (string goName in new[] { "Player", "WardenCabin", "WardenBed", "Campfire", "SporeCanningStation", "SurvivorNPC", "Landscape/Town", "Landscape/Bridge" })
            {
                var go = GameObject.Find(goName);
                if (go == null) continue;
                Vector3 p = go.transform.position;
                p.y = SampleWorldY(terrain, p) + (goName == "Player" ? 0.15f : 0f);
                go.transform.position = p;
            }

            foreach (var wall in Object.FindObjectsByType<GhostWall>())
            {
                Vector3 p = wall.transform.position;
                p.y = SampleWorldY(terrain, p);
                wall.transform.position = p;
            }
            foreach (var tree in Object.FindObjectsByType<ChoppableTree>())
            {
                Vector3 p = tree.transform.position;
                p.y = SampleWorldY(terrain, p) - 0.30f;
                tree.transform.position = p;
            }

            // Place Gothic 3 Cliff Rocks along road edges, outpost rim, and steep descents
            GameObject rocksRoot = GameObject.Find("GothicCliffRocks");
            if (rocksRoot != null) Object.DestroyImmediate(rocksRoot);
            rocksRoot = new GameObject("GothicCliffRocks");
            int groundLayer = LayerMask.NameToLayer("Ground");
            rocksRoot.layer = groundLayer >= 0 ? groundLayer : 6;

            Mesh rock1 = LoadFirstMesh(ModelRoot + "/ENV_CliffRock_01.fbx");
            Mesh rock2 = LoadFirstMesh(ModelRoot + "/ENV_CliffRock_02.fbx");
            if (rock1 != null && rock2 != null)
            {
                var rng = new System.Random(107);
                for (int i = 0; i < 160; i++)
                {
                    float rx = -440f + (float)rng.NextDouble() * 880f;
                    float rz = -440f + (float)rng.NextDouble() * 880f;
                    float rd = DistanceToRoads(rx, rz, out float rHW);
                    if (rd < rHW + 1.2f) continue;

                    float u = (rx + WorldHalf) / WorldSize;
                    float v = (rz + WorldHalf) / WorldSize;
                    float steep = terrain.terrainData.GetSteepness(u, v);
                    float dBase = Vector2.Distance(new Vector2(rx, rz), BaseCenter);
                    if (dBase < 19f) continue;

                    // Prefer cliff rims, steep slopes, and roadside accents
                    if (steep < 16f && rd > rHW + 14f && rng.NextDouble() > 0.25) continue;

                    float ry = SampleWorldY(terrain, new Vector3(rx, 0f, rz)) - 0.55f;
                    var go = new GameObject($"CliffRock_{i}");
                    go.layer = rocksRoot.layer;
                    go.transform.SetParent(rocksRoot.transform, false);
                    go.transform.position = new Vector3(rx, ry, rz);
                    go.transform.rotation = Quaternion.Euler(
                        (float)(rng.NextDouble() * 14f - 7f),
                        (float)(rng.NextDouble() * 360f),
                        (float)(rng.NextDouble() * 14f - 7f));
                    float sc = 1.1f + (float)rng.NextDouble() * 2.4f;
                    go.transform.localScale = new Vector3(sc, sc * (0.85f + (float)rng.NextDouble() * 0.45f), sc);

                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = (i % 2 == 0) ? rock1 : rock2;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mats.CliffRock;
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            }

            // Scatter grounded Gothic 3 ferns/bushes along forest edges & roadsides
            GameObject bushesRoot = GameObject.Find("GothicBushes");
            if (bushesRoot != null) Object.DestroyImmediate(bushesRoot);
            bushesRoot = new GameObject("GothicBushes");

            Mesh fernMesh = LoadFirstMesh(ModelRoot + "/FOL_Fern_01.fbx");
            if (fernMesh != null && mats.FoliageCutout != null)
            {
                var rngB = new System.Random(211);
                for (int i = 0; i < 180; i++)
                {
                    float bx = -220f + (float)rngB.NextDouble() * 440f;
                    float bz = -220f + (float)rngB.NextDouble() * 440f;
                    float rd = DistanceToRoads(bx, bz, out float rHW);
                    if (rd < rHW + 0.8f) continue;

                    float dBase = Vector2.Distance(new Vector2(bx, bz), BaseCenter);
                    if (dBase < 16f) continue;

                    float u = Mathf.Clamp01((bx + WorldHalf) / WorldSize);
                    float v = Mathf.Clamp01((bz + WorldHalf) / WorldSize);
                    if (terrain.terrainData.GetSteepness(u, v) > 25f) continue;

                    float by = SampleWorldY(terrain, new Vector3(bx, 0f, bz));
                    if (by < 3f || by > 65f) continue;

                    var bGo = new GameObject($"BushFern_{i}");
                    bGo.transform.SetParent(bushesRoot.transform, false);
                    bGo.transform.position = new Vector3(bx, by - 0.14f, bz);
                    bGo.transform.rotation = Quaternion.Euler(0f, (float)(rngB.NextDouble() * 360f), 0f);
                    float sc = 1.0f + (float)rngB.NextDouble() * 0.9f;
                    bGo.transform.localScale = Vector3.one * sc;

                    var mf = bGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = fernMesh;
                    var mr = bGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mats.FoliageCutout;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        private static void RebuildChoppableForest(Terrain terrain, CedarMaterialSet mats)
        {
            var manager = Object.FindAnyObjectByType<MultiMeshForestManager>();
            if (manager == null) return;

            var tc = terrain.GetComponent<Collider>();
            Mesh pineMesh1 = LoadFirstMesh(ModelRoot + "/TREE_Pine_01.fbx");
            Mesh pineMesh2 = LoadFirstMesh(ModelRoot + "/TREE_Pine_02.fbx");
            Mesh pineMeshFar = LoadFirstMesh(ModelRoot + "/TREE_Pine_Far.fbx");
            var t = typeof(MultiMeshForestManager);
            t.GetField("terrainCollider", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(manager, tc);
            if (pineMesh1 != null)
            {
                t.GetField("treeMesh", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(manager, pineMesh1);
                t.GetField("secondaryTreeMesh", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(manager, pineMesh2 != null ? pineMesh2 : pineMesh1);
                t.GetField("farTreeMesh", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(manager, pineMeshFar != null ? pineMeshFar : pineMesh1);
                t.GetField("treeMaterial", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(manager, mats.WoodTrim);
                t.GetField("treeFoliageMaterial", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(manager, mats.FoliageCutout);
            }

            manager.GenerateForest();
            EditorUtility.SetDirty(manager);
        }

        // ------------------------------------------------------------------
        // 5. Gothic 3 Lighting, Fog, Post-Processing & Mobile RP Settings
        // ------------------------------------------------------------------
        private static void ApplyGothic3LightingAndMobileSettings()
        {
            // Main Directional Sun: warm sunlit Gothic 3 afternoon
            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                foreach (var l in Object.FindObjectsByType<Light>())
                {
                    if (l.type == LightType.Directional) { sun = l; break; }
                }
            }
            if (sun != null)
            {
                sun.color = new Color(1.0f, 0.91f, 0.74f);
                sun.intensity = 1.45f;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(36f, -42f, 0f);
                RenderSettings.sun = sun;
            }

            // Trilight ambient matching Gothic 3 screenshots
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.56f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.48f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.10f);

            // Atmospheric valley haze
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.56f, 0.65f, 0.70f);
            RenderSettings.fogStartDistance = 72f;
            RenderSettings.fogEndDistance = 250f;

            // Volume Profile (ACES + crisp contrast + light bloom)
            string profilePath = "Assets/Settings/PerimeterLandscapeProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }
            profile.components.Clear();

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.26f);
            bloom.scatter.Override(0.62f);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.15f);
            colorAdj.contrast.Override(14f);
            colorAdj.saturation.Override(12f);

            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.48f, 0.49f, 0.51f));
            split.highlights.Override(new Color(0.62f, 0.54f, 0.36f));
            split.balance.Override(-5f);

            EditorUtility.SetDirty(profile);

            var volGo = GameObject.Find("GlobalVolume");
            if (volGo == null) volGo = new GameObject("GlobalVolume");
            var vol = volGo.GetComponent<Volume>() ?? volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            ApplyMobileRPSettings();
        }

        private static void ApplyMobileRPSettings()
        {
            var mobileRp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            if (mobileRp != null)
            {
                mobileRp.renderScale = 0.85f;
                mobileRp.shadowDistance = 45f;
                mobileRp.shadowCascadeCount = 1;
                mobileRp.useSRPBatcher = true;
                EditorUtility.SetDirty(mobileRp);
            }
        }

        private static void RebuildNavMesh(Terrain terrain)
        {
            var nav = terrain.GetComponent<NavMeshSurface>();
            if (nav == null) return;
            try
            {
                nav.BuildNavMesh();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GothicTerrainBuilder] NavMesh build warning: " + ex.Message);
            }
        }

        private static void CapturePreviewScreenshots(Terrain terrain)
        {
            Vector3 p = new Vector3(380f, SampleWorldY(terrain, new Vector3(380f, 0f, 236f)) + 2.2f, 236f);
            Vector3 look = new Vector3(380f, SampleWorldY(terrain, new Vector3(380f, 0f, 204f)) + 2.2f, 204f);
            CaptureCamera(p, look, 68f, "Assets/Screenshots/gothic_ground.png", 1280, 720);

            float oldFogEnd = RenderSettings.fogEndDistance;
            float oldFogStart = RenderSettings.fogStartDistance;
            RenderSettings.fogStartDistance = 280f;
            RenderSettings.fogEndDistance = 850f;
            CaptureCamera(new Vector3(220f, 165f, 410f), new Vector3(60f, 18f, 40f), 50f, "Assets/Screenshots/gothic_overview.png", 1280, 720);
            RenderSettings.fogStartDistance = oldFogStart;
            RenderSettings.fogEndDistance = oldFogEnd;
        }

        private static void CaptureCamera(Vector3 pos, Vector3 lookAt, float fov, string path, int w, int h)
        {
            var go = new GameObject("__GothicPreviewCam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 2000f;
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt);
            var uac = cam.GetUniversalAdditionalCameraData();
            if (uac != null) uac.renderPostProcessing = true;

            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
        }
    }
}
