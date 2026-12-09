using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Perimeter.Editor
{
    public static partial class TaigaRoadsideArt
    {
        private const string ShrubAsset = Art + "TaigaApproachShrubs.asset";
        private const string MeadowAsset = Art + "TaigaApproachMeadow.asset";
        private const string MeadowRoot = "Approach Meadow";
        private const string ShrubRoot = "Approach Shrubs";

        private static readonly Vector2[] MeadowBanks =
        {
            new Vector2(367.1f, 231.8f), new Vector2(386.9f, 227.8f), new Vector2(386.0f, 239.1f),
            new Vector2(375.1f, 243.0f), new Vector2(368.7f, 249.3f), new Vector2(358.0f, 244.6f),
            new Vector2(359.0f, 253.5f), new Vector2(350.0f, 248.9f), new Vector2(350.3f, 257.3f),
            new Vector2(342.0f, 260.9f), new Vector2(336.8f, 251.5f), new Vector2(340.7f, 266.7f),
            new Vector2(327.1f, 264.1f), new Vector2(393.1f, 242.6f), new Vector2(355.6f, 264.1f),
            new Vector2(366.0f, 257.5f),
            new Vector2(371.4f, 241.3f), new Vector2(376.4f, 234.3f), new Vector2(367.4f, 236.6f),
            new Vector2(347.5f, 254.8f), new Vector2(350.6f, 244.8f), new Vector2(355.5f, 252.9f)
        };

        private static readonly Vector2[] ShrubPocketCenters =
        {
            new Vector2(360.2f, 234.1f), new Vector2(367.0f, 231.9f), new Vector2(373.9f, 242.7f),
            new Vector2(389.0f, 232.0f), new Vector2(387.1f, 239.8f), new Vector2(357.5f, 248.3f),
            new Vector2(352.5f, 246.3f), new Vector2(349.8f, 259.4f), new Vector2(339.1f, 252.1f),
            new Vector2(339.8f, 266.3f), new Vector2(331.0f, 262.9f)
        };

        [MenuItem("Perimeter/Landscape/Replace Approach Grass and Shrubs", false, 4)]
        public static void ReplaceApproachVegetation()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open Main in Edit Mode before replacing the approach vegetation.");

            GameObject[] roots = scene.GetRootGameObjects();
            Terrain terrain = roots.Select(go => go.GetComponent<Terrain>()).FirstOrDefault(t => t != null);
            Transform roadside = roots.FirstOrDefault(go => go.name == RootName)?.transform;
            if (terrain == null || roadside == null || roadside.Find("Approach Canopies") == null)
                throw new InvalidOperationException("Main must have its existing terrain and roadside canopies.");

            var meadow = LoadMeadowModels();
            var shrubs = LoadShrubModels();
            Transform previousMeadow = roadside.Find(MeadowRoot);
            Transform previousShrubs = roadside.Find(ShrubRoot);

            // The original grass shared its baked mesh with the ferns and sedges.
            if (previousMeadow == null)
                RestoreGroundCoverUnderMeadow(terrain, roadside);

            int grassCount = PlantApproachMeadow(terrain, roadside, meadow);
            int shrubCount = PlantApproachShrubs(terrain, roadside, shrubs);
            if (previousMeadow != null)
                Object.DestroyImmediate(previousMeadow.gameObject);
            if (previousShrubs != null)
                Object.DestroyImmediate(previousShrubs.gameObject);

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("Unity could not save Main.unity.");
            Debug.Log($"[Taiga roadside] Replaced approach vegetation with {grassCount} catalog grass clumps and {shrubCount} catalog shrubs.");
        }

        private static (MeshFilter Green, MeshFilter Dry, Material Material) LoadMeadowModels()
        {
            Material grass = LoadCatalogCutout("G3_Grass", 0.24f, Color.white, 1f, 0.037f);
            var materials = new Dictionary<string, Material>
            {
                { "G3_ENV_Grass", grass }, { "G3_ENV_Grass_Dry", grass }
            };
            return (ImportModel("G3_Plant_Grass_01", materials).GetComponentInChildren<MeshFilter>(),
                ImportModel("G3_Plant_Grass_Dry_01", materials).GetComponentInChildren<MeshFilter>(), grass);
        }

        private static (MeshFilter[] Models, Material Bark, Material Leaves) LoadShrubModels()
        {
            Material bark = Load<Material>(Art + "Materials/M_G3_Bark.mat");
            Material leaves = LoadCatalogCutout("G3_Leaf_Bush", 0.41f, new Color(0.81f, 0.90f, 0.73f), 0f, 0.012f);
            var materials = new Dictionary<string, Material> { { "G3_Bark", bark }, { "G3_ENV_Leaf_Bush", leaves } };
            MeshFilter[] models = { ImportModel("G3_Bush_Forest_01", materials).GetComponentInChildren<MeshFilter>(),
                ImportModel("G3_Bush_Forest_02", materials).GetComponentInChildren<MeshFilter>() };
            return (models, bark, leaves);
        }

        private static Material LoadCatalogCutout(string textureName, float cutoff, Color tint, float vertexColor, float wind)
        {
            string texturePath = Art + "Textures/" + textureName + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            if (importer.alphaSource != TextureImporterAlphaSource.FromInput || !importer.alphaIsTransparency
                || !importer.mipmapEnabled || !importer.mipMapsPreserveCoverage
                || !Mathf.Approximately(importer.alphaTestReferenceValue, cutoff)
                || importer.wrapMode != TextureWrapMode.Clamp || importer.maxTextureSize != 512)
            {
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = cutoff;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 512;
                importer.SaveAndReimport();
            }

            string path = Art + "Materials/M_" + textureName + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Custom/CedarFoliageCutout"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", Load<Texture2D>(texturePath));
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Cutoff", cutoff);
            material.SetFloat("_VertexColorStrength", vertexColor);
            material.SetFloat("_WindStrength", wind);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void RestoreGroundCoverUnderMeadow(Terrain terrain, Transform roadside)
        {
            var cover = new Dictionary<Vector2Int, List<CombineInstance>[]>();
            var random = new Random(30961);
            GameObject rocks = Load<GameObject>(Art + "Models/Taiga_MossRocks.fbx");
            GameObject fern = Load<GameObject>(Art + "Models/Taiga_Fern.fbx");
            GameObject sedge = Load<GameObject>(Art + "Models/Taiga_Sedge.fbx");
            PlantApproachGroundCover(terrain, cover, rocks, fern, sedge, random);
            Scatter(terrain, cover, ForestTrail, rocks, fern, sedge, random, 6.3f, 5.0f);
            Scatter(terrain, cover, QuarryTrail, rocks, fern, sedge, random, 6.0f, 4.0f);

            var stored = AssetDatabase.LoadAllAssetsAtPath(ChunkAsset).OfType<Mesh>().ToDictionary(mesh => mesh.name);
            foreach (Vector2Int key in SampleMeadow(terrain).Select(sample => GroundCell(sample.Point)).Distinct())
            {
                Transform chunk = roadside.Find($"Roadside_{key.x}_{key.y}");
                MeshFilter filter = chunk?.Find("Understory")?.GetComponent<MeshFilter>();
                if (filter == null)
                    continue;

                var lod = chunk.GetComponent<LODGroup>();
                if (cover.TryGetValue(key, out var groups) && groups[1].Count != 0)
                {
                    filter.sharedMesh = BakeMesh(ChunkAsset, filter.sharedMesh.name, groups[1], stored);
                }
                else
                {
                    Object.DestroyImmediate(filter.gameObject);
                    lod.SetLODs(new[] { new LOD(lod.GetLODs()[0].screenRelativeTransitionHeight,
                        chunk.GetComponentsInChildren<Renderer>()) });
                }
                lod.RecalculateBounds();
            }
        }

        private static List<(Vector2 Point, Vector3 Position, float Scale, float Yaw)> SampleMeadow(Terrain terrain)
        {
            var random = new Random(30531);
            var planted = new List<(Vector2 Point, Vector3 Position, float Scale, float Yaw)>(650);
            foreach (Vector2 bank in MeadowBanks)
            {
                int density = random.Next(43, 68);
                Vector2 radii = new Vector2(Range(random, 3.8f, 5.6f), Range(random, 2.5f, 4.5f));
                for (int i = 0; i < density; i++)
                {
                    Vector2 point = InsideGrove(random, bank, radii);
                    if (DistanceToRoad(point) < 2.15f || Vector2.Distance(point, GatePoint) < 6.6f
                        || Vector2.Distance(point, ArrivalPoint) < 1.65f)
                        continue;

                    // Small gaps expose the soil and break up overlapping blades.
                    float densityNoise = Mathf.PerlinNoise(point.x * 0.51f + 10f, point.y * 0.51f);
                    if (densityNoise < 0.28f || planted.Any(p => (p.Point - point).sqrMagnitude < 0.46f * 0.46f))
                        continue;

                    float scale = Range(random, 0.76f, 1.32f);
                    if (TryGetGroundModelPosition(terrain, point, out Vector3 position))
                        planted.Add((point, position, scale, Range(random, 0, 360)));
                }
            }

            return planted;
        }

        private static int PlantApproachMeadow(Terrain terrain, Transform root,
            (MeshFilter Green, MeshFilter Dry, Material Material) models)
        {
            var meadow = new GameObject(MeadowRoot);
            meadow.transform.SetParent(root, false);
            var stored = AssetDatabase.LoadAllAssetsAtPath(MeadowAsset).OfType<Mesh>().ToDictionary(mesh => mesh.name);
            var samples = SampleMeadow(terrain);
            Mesh green = TintGrass(models.Green, new Color(0.89f, 1f, 0.86f));
            Mesh dry = TintGrass(models.Dry, new Color(1f, 0.72f, 0.39f));
            float greenScale = 0.46f / models.Green.GetComponent<MeshRenderer>().bounds.size.y;
            float dryScale = 0.46f / models.Dry.GetComponent<MeshRenderer>().bounds.size.y;
            try
            {
                foreach (var group in samples.GroupBy(sample => GroundCell(sample.Point)))
                {
                    var cell = new GameObject($"Meadow_{group.Key.x}_{group.Key.y}");
                    cell.transform.SetParent(meadow.transform, false);
                    cell.transform.localPosition = CellOrigin(group.Key);

                    var sources = new List<CombineInstance>();
                    foreach (var sample in group)
                    {
                        bool dryPatch = Mathf.PerlinNoise(sample.Point.x * 0.36f + 29f, sample.Point.y * 0.36f) > 0.57f;
                        MeshFilter model = dryPatch ? models.Dry : models.Green;
                        float scale = sample.Scale * (dryPatch ? dryScale : greenScale);
                        sources.Add(new CombineInstance
                        {
                            mesh = dryPatch ? dry : green,
                            transform = Matrix4x4.TRS(sample.Position - cell.transform.position,
                                Quaternion.Euler(0, sample.Yaw, 0), Vector3.one * scale)
                                * model.transform.localToWorldMatrix
                        });
                    }

                    Mesh mesh = BakeMesh(MeadowAsset, cell.name, sources, stored);
                    Renderer visual = CreateBakedVisual(cell.transform, "Grass", mesh, models.Material);
                    var lod = cell.AddComponent<LODGroup>();
                    lod.SetLODs(new[] { new LOD(0.25f, new[] { visual }) });
                    lod.RecalculateBounds();
                    lod.SetLODs(new[] { new LOD(ScreenHeightAtDistance(lod, 48f), new[] { visual }) });
                }
            }
            finally
            {
                Object.DestroyImmediate(green);
                Object.DestroyImmediate(dry);
            }
            return samples.Count;
        }

        private static Mesh TintGrass(MeshFilter model, Color tipColor)
        {
            Mesh mesh = Object.Instantiate(model.sharedMesh);
            Vector3[] vertices = mesh.vertices;
            var colors = new Color32[vertices.Length];
            Bounds bounds = model.GetComponent<MeshRenderer>().bounds;
            for (int i = 0; i < vertices.Length; i++)
            {
                float height = model.transform.TransformPoint(vertices[i]).y;
                float tip = Mathf.InverseLerp(bounds.min.y, bounds.max.y, height);
                Color color = tipColor * Mathf.Lerp(0.32f, 1f, tip);
                color.a = 1f;
                colors[i] = color;
            }
            mesh.colors32 = colors;
            return mesh;
        }

        private static float ScreenHeightAtDistance(LODGroup lod, float distance) =>
            Mathf.Clamp(lod.size / (2f * Mathf.Tan(30f * Mathf.Deg2Rad) * distance), 0.004f, 0.9f);

        private static int PlantApproachShrubs(Terrain terrain, Transform root,
            (MeshFilter[] Models, Material Bark, Material Leaves) palette)
        {
            var random = new Random(89546);
            var samples = new List<(Vector2 Point, Vector3 Scale, float Yaw)>(40);
            Vector2[] trunks = root.Find("Approach Canopies").GetComponentsInChildren<CapsuleCollider>()
                .Select(c => new Vector2(c.transform.position.x, c.transform.position.z)).ToArray();
            var centers = ShrubPocketCenters.Concat(Groves.Select(grove => grove.Center));
            foreach (Vector2 center in centers)
            {
                int count = random.Next(1, 4);
                int attempts = count * 7;
                for (int i = 0; i < attempts && count > 0; i++)
                {
                    Vector2 point = InsideGrove(random, center, new Vector2(4.2f, 3.45f));
                    if (DistanceToRoad(point) < 3.85f || GateViewDistance(point) < 3.25f
                        || Vector2.Distance(point, GatePoint) < 10f || Vector2.Distance(point, ArrivalPoint) < 5f
                        || Vector2.Distance(point, ShelterPoint) < 4.1f
                        || trunks.Any(p => (p - point).sqrMagnitude < 1.25f * 1.25f)
                        || samples.Any(s => (s.Point - point).sqrMagnitude < 2.2f * 2.2f))
                        continue;

                    Vector3 ground = OnGround(terrain, point) - terrain.transform.position;
                    Vector3 size = terrain.terrainData.size;
                    if (terrain.terrainData.GetSteepness(ground.x / size.x, ground.z / size.z) > 32f)
                        continue;

                    float width = Range(random, 0.77f, 1.27f);
                    var scale = new Vector3(width, Range(random, 0.74f, 1.32f), width * Range(random, 0.8f, 1.16f));
                    samples.Add((point, scale, Range(random, 0, 360)));
                    count--;
                }
            }

            var stands = new GameObject(ShrubRoot);
            stands.transform.SetParent(root, false);
            var models = palette.Models.Select((model, index) =>
            {
                var renderer = model.GetComponent<MeshRenderer>();
                int leafIndex = Array.IndexOf(renderer.sharedMaterials, palette.Leaves);
                int barkIndex = Array.IndexOf(renderer.sharedMaterials, palette.Bark);
                if (leafIndex < 0 || barkIndex < 0 || model.sharedMesh.subMeshCount != 2)
                    throw new InvalidOperationException($"Expected bark and leaf submeshes in {model.name}.");
                float scale = (index == 0 ? 1.02f : 0.77f) / renderer.bounds.size.y;
                return (model, leafIndex, barkIndex, scale);
            }).ToArray();
            var stored = AssetDatabase.LoadAllAssetsAtPath(ShrubAsset).OfType<Mesh>().ToDictionary(mesh => mesh.name);

            foreach (var group in samples.GroupBy(shrub => new Vector2Int(Mathf.FloorToInt(shrub.Point.x / CanopyCellSize),
                         Mathf.FloorToInt(shrub.Point.y / CanopyCellSize))))
            {
                var cell = new GameObject($"Shrubs_{group.Key.x}_{group.Key.y}");
                cell.transform.SetParent(stands.transform, false);
                cell.transform.position = new Vector3(group.Key.x * CanopyCellSize, 0, group.Key.y * CanopyCellSize);

                var leaves = new List<CombineInstance>();
                var bark = new List<CombineInstance>();
                foreach (var sample in group)
                {
                    var source = models[Mathf.PerlinNoise(sample.Point.x * 0.51f, sample.Point.y * 0.51f) > 0.5f ? 0 : 1];
                    Vector3 offset = OnGround(terrain, sample.Point) - cell.transform.position;
                    Quaternion yaw = Quaternion.Euler(0, sample.Yaw, 0);
                    var instance = new CombineInstance
                    {
                        mesh = source.model.sharedMesh,
                        subMeshIndex = source.leafIndex,
                        transform = Matrix4x4.TRS(offset, yaw, sample.Scale * source.scale)
                            * source.model.transform.localToWorldMatrix
                    };
                    leaves.Add(instance);
                    instance.subMeshIndex = source.barkIndex;
                    bark.Add(instance);
                }

                Mesh leafMesh = BakeMesh(ShrubAsset, $"{cell.name}_CatalogLeaves", leaves, stored);
                Mesh barkMesh = BakeMesh(ShrubAsset, $"{cell.name}_CatalogBark", bark, stored);
                Renderer leafVisual = CreateBakedVisual(cell.transform, "Leaves", leafMesh, palette.Leaves);
                Renderer barkVisual = CreateBakedVisual(cell.transform, "Branches", barkMesh, palette.Bark);
                var lods = new[]
                {
                    new LOD(0.30f, new[] { leafVisual, barkVisual }),
                    new LOD(0.088f, new[] { leafVisual })
                };
                var lod = cell.AddComponent<LODGroup>();
                lod.SetLODs(lods);
                lod.RecalculateBounds();

                // Use the group's actual size so solitary shrubs stay visible
                // as far as the shrubs in a wide cluster at the same distance.
                lods[0].screenRelativeTransitionHeight = ScreenHeightAtDistance(lod, 32f);
                lods[1].screenRelativeTransitionHeight = ScreenHeightAtDistance(lod, 90f);
                lod.SetLODs(lods);
            }

            return samples.Count;
        }
    }
}

