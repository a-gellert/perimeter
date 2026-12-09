using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Perimeter.Editor
{
    public static partial class TaigaRoadsideArt
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string Art = "Assets/Art/Gothic3/";
        private const string ChunkAsset = Art + "TaigaRoadsideMeshes.asset";
        private const string RootName = "Taiga_Roadside";
        private const float ChunkSize = 28f;
        private static readonly Vector2 ShelterPoint = new Vector2(361.7f, 239.4f);

        // These follow the authored terrain roads between the existing gameplay landmarks.
        private static readonly Vector2[] Approach =
        {
            new Vector2(380, 218), new Vector2(380, 224), new Vector2(362, 248),
            new Vector2(325, 258), new Vector2(342, 295), new Vector2(292, 326),
            new Vector2(255, 345)
        };

        private static readonly Vector2[] ForestTrail =
        {
            new Vector2(255, 345), new Vector2(180, 240), new Vector2(85, 155),
            new Vector2(90, 35), new Vector2(55, -95)
        };

        private static readonly Vector2[] QuarryTrail =
        {
            new Vector2(68, -285), new Vector2(-15, -345), new Vector2(40, -385)
        };

        [MenuItem("Perimeter/Landscape/Apply Taiga Roadside Art", false, 3)]
        public static void Apply()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved Main scene in Edit Mode before applying the roadside art.");

            Terrain terrain = scene.GetRootGameObjects()
                .Select(go => go.GetComponent<Terrain>()).FirstOrDefault(t => t != null);
            if (terrain == null)
                throw new InvalidOperationException("Main must have its existing Terrain_Sculpt terrain.");

            Material timber = Load<Material>(Art + "Materials/M_G3_Wood_Planks.mat");
            Material roof = Load<Material>(Art + "Materials/M_G3_Roof_Shingles.mat");
            Material stone = Load<Material>(Art + "Materials/M_G3_Stone_Mossy.mat");
            Material foliage = GetFoliageMaterial();
            Texture2D forestSoil = Load<Texture2D>(Art + "Textures/forest_ground_04_diff.jpg");

            var imported = new Dictionary<string, Material>
            {
                { "Timber", timber }, { "Shingles", roof }, { "Mossy stone", stone }, { "Fern", foliage }
            };
            GameObject shelter = ImportModel("Taiga_TrailShelter", imported);
            GameObject rail = ImportModel("Taiga_SplitRail", imported);
            GameObject rocks = ImportModel("Taiga_MossRocks", imported);
            GameObject fern = ImportModel("Taiga_Fern", imported);
            GameObject sedge = ImportModel("Taiga_Sedge", imported);
            var meadow = LoadMeadowModels();
            var shrubs = LoadShrubModels();

            GameObject previous = scene.GetRootGameObjects().FirstOrDefault(go => go.name == RootName);
            var root = new GameObject(RootName);
            try
            {
                ShapeApproachBanks(terrain);
                PlaceShelter(terrain, root.transform, shelter);
                var placements = new Dictionary<Vector2Int, List<CombineInstance>[]>();
                var random = new Random(30961);
                PlantApproachGroundCover(terrain, placements, rocks, fern, sedge, random);
                Scatter(terrain, placements, ForestTrail, rocks, fern, sedge, random, 6.3f, 5.0f);
                Scatter(terrain, placements, QuarryTrail, rocks, fern, sedge, random, 6.0f, 4.0f);
                int grassClumps = PlantApproachMeadow(terrain, root.transform, meadow);
                AddSplitRails(terrain, root.transform, rail);
                int pines = PlantApproachCanopies(terrain, root.transform);
                int shrubCount = PlantApproachShrubs(terrain, root.transform, shrubs);
                int triangles = BakeChunks(root.transform, placements, new[] { stone, foliage });

                FinishTerrain(terrain, forestSoil);
                FinishExistingLandmarks(scene, terrain);
                FinishApproachAtmosphere(scene);
                if (previous != null)
                    Object.DestroyImmediate(previous);
                RebuildApproachNavigation(terrain);
                EditorSceneManager.MarkSceneDirty(scene);
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene))
                    throw new IOException("Unity could not save Main.unity.");
                Debug.Log($"[Taiga roadside] Saved Main with {pines} approach pines, {shrubCount} shrubs, {grassClumps} meadow grass clumps, "
                    + $"{placements.Count} ground chunks and {triangles:N0} ground triangles across all chunks.");
            }
            catch
            {
                Object.DestroyImmediate(root);
                throw;
            }
        }

        private static Material GetFoliageMaterial()
        {
            const string path = Art + "Materials/M_Taiga_RoadsideFoliage.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Custom/CedarFoliageCutout");
                if (shader == null)
                    throw new InvalidOperationException("The Cedar foliage shader is missing.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", new Color(0.57f, 0.66f, 0.44f));
            material.SetFloat("_VertexColorStrength", 1f);
            material.SetFloat("_WindStrength", 0.025f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject ImportModel(string name, Dictionary<string, Material> materials)
        {
            string path = Art + "Models/" + name + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
                throw new FileNotFoundException("Export this model through Blender first.", path);

            bool reimport = !importer.bakeAxisConversion || importer.importCameras || importer.importLights;
            importer.bakeAxisConversion = true;
            importer.importCameras = false;
            importer.importLights = false;
            var remaps = importer.GetExternalObjectMap();
            var renderers = Load<GameObject>(path).GetComponentsInChildren<MeshRenderer>();
            foreach (Material source in renderers.SelectMany(renderer => renderer.sharedMaterials).Distinct())
            {
                if (source == null || !materials.TryGetValue(source.name, out Material material))
                    continue;
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), source.name);
                if (!remaps.TryGetValue(id, out Object existing) || existing != material)
                {
                    importer.AddRemap(id, material);
                    reimport = true;
                }
            }
            if (reimport)
                importer.SaveAndReimport();

            GameObject model = Load<GameObject>(path);
            if (model.GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials)
                .Any(m => m == null || !materials.ContainsValue(m)))
                throw new InvalidOperationException($"Unmapped material in {name}.");
            return model;
        }

        private static void PlaceShelter(Terrain terrain, Transform parent, GameObject model)
        {
            // Set back from the walkable approach, by the foot of the old hillside.
            Vector3 position = OnGround(terrain, ShelterPoint);
            const float yaw = 225f;
            var shelter = new GameObject("Trail Shelter");
            shelter.transform.SetParent(parent, false);
            shelter.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            PlacePrefab(model, shelter.transform, position, yaw);
            foreach (Vector3 side in new[] { new Vector3(-1.47f, 0.24f, 0), new Vector3(1.47f, 0.24f, 0) })
                AddBox(shelter, side + Vector3.up * 0.13f, new Vector3(0.33f, 0.82f, 1.65f));
            AddBox(shelter, new Vector3(0, 1.04f, 0.91f), new Vector3(2.8f, 2.15f, 0.38f));
            AddBox(shelter, new Vector3(0, 0.25f, 0.54f), new Vector3(2.68f, 0.48f, 0.47f));
        }

        private static void AddSplitRails(Terrain terrain, Transform root, GameObject model)
        {
            PlacePrefab(model, root, OnGround(terrain, new Vector2(368.8f, 244.5f)), -52f);
            PlacePrefab(model, root, OnGround(terrain, new Vector2(367.1f, 245.8f)), -54f);
            PlacePrefab(model, root, OnGround(terrain, new Vector2(355.4f, 251.3f)), -14f);
            PlacePrefab(model, root, OnGround(terrain, new Vector2(353.3f, 251.8f)), -16f);
        }

        private static void AddBox(GameObject target, Vector3 center, Vector3 size)
        {
            BoxCollider box = target.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        private static GameObject PlacePrefab(GameObject model, Transform root, Vector3 position, float yaw)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0) * model.transform.rotation);
            GameObjectUtility.SetStaticEditorFlags(instance, StaticEditorFlags.OccludeeStatic);
            foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>())
                renderer.shadowCastingMode = model.name == "Taiga_TrailShelter"
                    ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return instance;
        }

        private static void Scatter(Terrain terrain, Dictionary<Vector2Int, List<CombineInstance>[]> chunks,
            Vector2[] road, GameObject rocks, GameObject fern, GameObject sedge, Random random,
            float roadClearance, float spacing)
        {
            for (int i = 1; i < road.Length; i++)
            {
                Vector2 start = road[i - 1];
                Vector2 delta = road[i] - start;
                Vector2 direction = delta.normalized;
                Vector2 shoulder = new Vector2(-direction.y, direction.x);

                for (float distance = spacing * 0.5f; distance < delta.magnitude; distance += spacing)
                {
                    Vector2 center = start + direction * distance;
                    if (Vector2.Distance(center, new Vector2(380, 219.8f)) < 13f)
                        continue;

                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 bank = center + shoulder * (side * roadClearance);
                        for (int j = 0; j < 3; j++)
                        {
                            Vector2 position = bank + direction * Range(random, -1.5f, 1.5f)
                                + shoulder * side * Range(random, 0.2f, 3.7f);
                            AddGroundModel(terrain, chunks, sedge, 1, position, Range(random, 0.8f, 1.5f), random);
                        }
                        if (random.NextDouble() < 0.47)
                            AddGroundModel(terrain, chunks, fern, 1, bank + shoulder * side * Range(random, 1.5f, 4.0f),
                                Range(random, 0.75f, 1.6f), random);
                        if (random.NextDouble() < 0.28)
                            AddGroundModel(terrain, chunks, rocks, 0, bank + shoulder * side * Range(random, 1.3f, 4.8f),
                                Range(random, 0.22f, 0.95f), random);
                    }
                }
            }
        }

        private static bool AddGroundModel(Terrain terrain, Dictionary<Vector2Int, List<CombineInstance>[]> chunks,
            GameObject model, int material, Vector2 point, float scale, Random random)
        {
            if (!TryGetGroundModelPosition(terrain, point, out Vector3 position))
                return false;

            Vector2Int cell = GroundCell(point);
            if (!chunks.TryGetValue(cell, out List<CombineInstance>[] groups))
            {
                groups = new[] { new List<CombineInstance>(), new List<CombineInstance>() };
                chunks.Add(cell, groups);
            }

            var placement = Matrix4x4.TRS(position - CellOrigin(cell), Quaternion.Euler(0, Range(random, 0, 360), 0),
                Vector3.one * scale);
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>())
            {
                groups[material].Add(new CombineInstance
                {
                    mesh = filter.sharedMesh,
                    transform = placement * filter.transform.localToWorldMatrix
                });
            }
            return true;
        }

        private static Vector2Int GroundCell(Vector2 point) =>
            new Vector2Int(Mathf.FloorToInt(point.x / ChunkSize), Mathf.FloorToInt(point.y / ChunkSize));

        private static bool TryGetGroundModelPosition(Terrain terrain, Vector2 point, out Vector3 position)
        {
            position = OnGround(terrain, point);
            Vector3 local = position - terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            // Keep the reserved footprint around the shelter clear.
            return Vector2.Distance(point, ShelterPoint) >= 2.65f
                && terrain.terrainData.GetSteepness(local.x / size.x, local.z / size.z) <= 34f;
        }

        private static int BakeChunks(Transform root, Dictionary<Vector2Int, List<CombineInstance>[]> chunks,
            Material[] materials)
        {
            var stored = AssetDatabase.LoadAllAssetsAtPath(ChunkAsset).OfType<Mesh>().ToDictionary(mesh => mesh.name);
            int triangles = 0;
            foreach (var cell in chunks)
            {
                var chunk = new GameObject($"Roadside_{cell.Key.x}_{cell.Key.y}");
                chunk.transform.SetParent(root, false);
                chunk.transform.localPosition = CellOrigin(cell.Key);
                var renderers = new List<Renderer>(2);

                for (int i = 0; i < cell.Value.Length; i++)
                {
                    if (cell.Value[i].Count == 0)
                        continue;

                    Mesh combined = BakeMesh(ChunkAsset, $"{chunk.name}_{materials[i].name}", cell.Value[i], stored);
                    triangles += (int)combined.GetIndexCount(0) / 3;
                    renderers.Add(CreateBakedVisual(chunk.transform, i == 0 ? "Stones" : "Understory", combined, materials[i]));
                }

                var lod = chunk.AddComponent<LODGroup>();
                Vector3 center = chunk.transform.position + new Vector3(ChunkSize * 0.5f, 0, ChunkSize * 0.5f);
                bool approach = Vector2.Distance(new Vector2(center.x, center.z), new Vector2(370, 252)) < 85f;
                lod.SetLODs(new[] { new LOD(approach ? 0.33f : 0.16f, renderers.ToArray()) });
                lod.RecalculateBounds();
            }
            return triangles;
        }

        private static Mesh BakeMesh(string path, string name, List<CombineInstance> sources, Dictionary<string, Mesh> stored)
        {
            var combined = new Mesh { name = name };
            if (sources.Sum(source => source.mesh.vertexCount) > ushort.MaxValue)
                combined.indexFormat = IndexFormat.UInt32;
            combined.CombineMeshes(sources.ToArray(), true, true);
            if (stored.TryGetValue(name, out Mesh existing))
            {
                EditorUtility.CopySerialized(combined, existing);
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(combined);
                return existing;
            }
            if (AssetDatabase.LoadMainAssetAtPath(path) == null)
                AssetDatabase.CreateAsset(combined, path);
            else
                AssetDatabase.AddObjectToAsset(combined, path);
            return combined;
        }

        private static MeshRenderer CreateBakedVisual(Transform parent, string name, Mesh mesh, Material material)
        {
            var visual = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            visual.transform.SetParent(parent, false);
            visual.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = visual.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        private static void FinishTerrain(Terrain terrain, Texture2D forestSoil)
        {
            TerrainLayer[] layers = terrain.terrainData.terrainLayers;
            TerrainLayer forest = layers.First(layer => layer.name == "TL_ForestFloor");
            TerrainLayer moss = layers.First(layer => layer.name == "TL_GrassMoss");
            TerrainLayer dirt = layers.First(layer => layer.name == "TL_DirtTrail");
            forest.diffuseTexture = forestSoil;
            forest.tileSize = Vector2.one * 5.5f;
            moss.tileSize = Vector2.one * 6.5f;
            dirt.diffuseTexture = Load<Texture2D>(Art + "Textures/T_TaigaPackedTrail.png");
            dirt.tileSize = Vector2.one * 3.75f;
            EditorUtility.SetDirty(forest);
            EditorUtility.SetDirty(moss);
            EditorUtility.SetDirty(dirt);
            PaintApproach(terrain, Array.IndexOf(layers, dirt), Array.IndexOf(layers, forest), Array.IndexOf(layers, moss));

            GameObject oldApproach = GameObject.Find("Gothic3_Outpost/DirtApproach");
            if (oldApproach != null)
                oldApproach.SetActive(false);
        }

        private static void PaintApproach(Terrain terrain, int dirt, int forest, int moss)
        {
            TerrainData data = terrain.terrainData;
            Vector3 origin = terrain.transform.position;
            int width = data.alphamapWidth;
            int height = data.alphamapHeight;
            int minX = Mathf.FloorToInt((245 - origin.x) / data.size.x * width);
            int minZ = Mathf.FloorToInt((208 - origin.z) / data.size.z * height);
            int maxX = Mathf.CeilToInt((423 - origin.x) / data.size.x * width);
            int maxZ = Mathf.CeilToInt((356 - origin.z) / data.size.z * height);
            float[,,] colors = data.GetAlphamaps(minX, minZ, maxX - minX, maxZ - minZ);

            for (int z = 0; z < colors.GetLength(0); z++)
            for (int x = 0; x < colors.GetLength(1); x++)
            {
                float wx = origin.x + ((x + minX) + 0.5f) * data.size.x / width;
                float wz = origin.z + ((z + minZ) + 0.5f) * data.size.z / height;
                float distance = DistanceToRoad(new Vector2(wx, wz));
                float breakup = Mathf.PerlinNoise(wx * 0.26f + 8, wz * 0.26f);
                float path = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.35f, 4.5f + breakup, distance));
                float shoulder = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 5f, distance))
                    * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 10f, distance)));
                if (shoulder > 0.05f)
                {
                    float excessDirt = Mathf.Max(0, colors[z, x, dirt] - Mathf.Lerp(1f, 0.21f, shoulder));
                    colors[z, x, dirt] -= excessDirt;
                    colors[z, x, moss] += excessDirt * 0.46f;
                    colors[z, x, forest] += excessDirt * 0.54f;
                    RaiseLayer(colors, z, x, forest, shoulder * Mathf.Lerp(0.21f, 0.57f, breakup));
                }
                if (path > 0.05f)
                    RaiseLayer(colors, z, x, dirt, path * 0.96f);
                SoftenApron(colors, z, x, dirt, forest, moss, new Vector2(wx, wz), distance, breakup);
                float forestCover = GroveCover(new Vector2(wx, wz)) * (1f - path);
                if (forestCover > 0.05f)
                    RaiseLayer(colors, z, x, forest, forestCover * Mathf.Lerp(0.63f, 0.92f, breakup));
            }

            data.SetAlphamaps(minX, minZ, colors);
            EditorUtility.SetDirty(data);
        }

        private static void RaiseLayer(float[,,] colors, int z, int x, int layer, float weight)
        {
            float initial = colors[z, x, layer];
            if (weight <= initial)
                return;
            float scale = (1f - weight) / (1f - initial);
            for (int other = 0; other < colors.GetLength(2); other++)
                colors[z, x, other] *= scale;
            colors[z, x, layer] = weight;
        }

        private static float DistanceToRoad(Vector2 point)
        {
            float result = float.MaxValue;
            for (int i = 1; i < Approach.Length; i++)
            {
                Vector2 start = Approach[i - 1];
                Vector2 delta = Approach[i] - start;
                float t = Mathf.Clamp01(Vector2.Dot(point - start, delta) / delta.sqrMagnitude);
                result = Mathf.Min(result, Vector2.Distance(point, start + delta * t));
            }
            return result;
        }

        private static void FinishExistingLandmarks(Scene scene, Terrain terrain)
        {
            var bark = Load<Material>("Assets/Art/CedarValley/Materials/M_Cedar_WoodTrim.mat");
            var needles = Load<Material>("Assets/Art/CedarValley/Materials/M_Cedar_FoliageCutout.mat");
            foreach (MeshRenderer renderer in scene.GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if (renderer.transform.parent == null || renderer.transform.parent.name != "Gothic3_Nature")
                    continue;
                if (renderer.name.StartsWith("Pine_Cedar_", StringComparison.Ordinal)
                    && renderer.sharedMaterials.Length == 2)
                {
                    renderer.sharedMaterials = new[] { bark, needles };
                    Vector3 pine = renderer.transform.position;
                    Vector2 point = renderer.name == "Pine_Cedar_L"
                        ? new Vector2(350.6f, 229.0f) : new Vector2(pine.x, pine.z);
                    renderer.transform.position = OnGround(terrain, point);
                }
                else if (renderer.name == "FallenLog_Gothic" && renderer.sharedMaterials.Length == 2)
                {
                    renderer.sharedMaterials = new[] { bark, needles };
                    renderer.transform.SetPositionAndRotation(
                        OnGround(terrain, new Vector2(390.5f, 241.3f)) + Vector3.up * 0.52f,
                        Quaternion.FromToRotation(Vector3.up, new Vector3(0.83f, 0.035f, 0.56f)));
                }
                else if (renderer.name == "Rock_Gothic_4")
                {
                    renderer.transform.position = OnGround(terrain, new Vector2(355.9f, 235.6f)) - Vector3.up * 0.13f;
                }
                else if (renderer.name == "Rock_Gothic_2")
                {
                    renderer.transform.position = OnGround(terrain, new Vector2(374.5f, 245.9f)) - Vector3.up * 0.13f;
                }
                else if (renderer.name == "Stump_Gothic")
                {
                    renderer.transform.position = OnGround(terrain, new Vector2(354.2f, 239.8f)) - Vector3.up * 0.08f;
                }
            }
        }

        private static Vector3 OnGround(Terrain terrain, Vector2 point)
        {
            var position = new Vector3(point.x, 0, point.y);
            position.y = terrain.SampleHeight(position) + terrain.transform.position.y;
            return position;
        }

        private static Vector3 CellOrigin(Vector2Int cell) => new Vector3(cell.x * ChunkSize, 0, cell.y * ChunkSize);

        private static float Range(Random random, float min, float max) =>
            Mathf.Lerp(min, max, (float)random.NextDouble());

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("Missing roadside art asset.", path);
    }
}

