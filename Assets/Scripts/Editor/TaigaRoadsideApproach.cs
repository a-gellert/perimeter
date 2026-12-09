using System;
using System.Collections.Generic;
using System.Linq;
using Perimeter.Environment;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Random = System.Random;

namespace Perimeter.Editor
{
    public static partial class TaigaRoadsideArt
    {
        private const string CanopyAsset = Art + "TaigaApproachCanopies.asset";
        private const float CanopyCellSize = 20f;
        private static readonly Vector2 GatePoint = new Vector2(380f, 219.8f);
        private static readonly Vector2 ArrivalPoint = new Vector2(380f, 238f);
        private static readonly Vector2 GateViewStart = new Vector2(365f, 246f);

        // The opening lies between the inner stands. The outer stands continue
        // over the ridge so the visible forest does not stop at the road edge.
        private static readonly (Vector2 Center, Vector2 Radii, float Crest, int Pines, int Ground)[] Groves =
        {
            (new Vector2(350, 240), new Vector2(11, 12), 29.4f, 14, 125),
            (new Vector2(350, 267), new Vector2(11, 8), 31.5f, 13, 100),
            (new Vector2(337, 277), new Vector2(14, 11), 32.5f, 10, 82),
            (new Vector2(365, 260), new Vector2(10, 10), 33.0f, 10, 106),
            (new Vector2(389, 249), new Vector2(12, 10), 30.7f, 12, 104),
            (new Vector2(399, 235), new Vector2(10, 11), 29.3f, 11, 82),
            (new Vector2(359, 230), new Vector2(8, 7), 27.4f, 6, 70),
            (new Vector2(377, 259), new Vector2(9, 8), 32.5f, 8, 87)
        };

        private static float GroveCover(Vector2 point)
        {
            float cover = 0;
            foreach (var grove in Groves)
            {
                float radius = EllipseDistanceSquared(point, grove.Center, grove.Radii);
                cover = Mathf.Max(cover, 1f - Mathf.SmoothStep(0.15f, 1f, Mathf.InverseLerp(0f, 1.5f, radius)));
            }
            return cover;
        }

        private static float EllipseDistanceSquared(Vector2 point, Vector2 center, Vector2 radii)
        {
            Vector2 delta = point - center;
            return new Vector2(delta.x / radii.x, delta.y / radii.y).sqrMagnitude;
        }

        private static Vector2 InsideGrove(Random random, Vector2 center, Vector2 radii)
        {
            float angle = Range(random, 0, Mathf.PI * 2f);
            float radius = Mathf.Sqrt(Range(random, 0, 1));
            return center + new Vector2(Mathf.Cos(angle) * radii.x, Mathf.Sin(angle) * radii.y) * radius;
        }

        private static float GateViewDistance(Vector2 point)
        {
            Vector2 ray = GateViewStart - GatePoint;
            float along = Mathf.Clamp01(Vector2.Dot(point - GatePoint, ray) / ray.sqrMagnitude);
            return Vector2.Distance(point, GatePoint + ray * along);
        }

        private static void ShapeApproachBanks(Terrain terrain)
        {
            TerrainData data = terrain.terrainData;
            Vector3 origin = terrain.transform.position;
            Vector3 size = data.size;
            int resolution = data.heightmapResolution - 1;
            int xMin = Mathf.FloorToInt((317 - origin.x) / size.x * resolution);
            int zMin = Mathf.FloorToInt((220 - origin.z) / size.z * resolution);
            int xMax = Mathf.CeilToInt((415 - origin.x) / size.x * resolution);
            int zMax = Mathf.CeilToInt((291 - origin.z) / size.z * resolution);
            float[,] heights = data.GetHeights(xMin, zMin, xMax - xMin + 1, zMax - zMin + 1);
            bool changed = false;

            for (int z = 0; z < heights.GetLength(0); z++)
            for (int x = 0; x < heights.GetLength(1); x++)
            {
                var point = new Vector2(origin.x + (x + xMin) * size.x / resolution,
                    origin.z + (z + zMin) * size.z / resolution);
                if (point.y < 231f || Vector2.Distance(point, ArrivalPoint) < 7f
                    || Vector2.Distance(point, ShelterPoint) < 5f || Vector2.Distance(point, GatePoint) < 15f)
                    continue;

                float setback = Mathf.Min(DistanceToRoad(point), GateViewDistance(point));
                if (setback < 5.25f)
                    continue;

                float current = origin.y + heights[z, x] * size.y;
                float raised = current;
                float falloff = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.25f, 11f, setback))) * 8f;
                foreach (var grove in Groves)
                {
                    float radius = EllipseDistanceSquared(point, grove.Center, grove.Radii);
                    if (radius < 1f)
                        raised = Mathf.Max(raised, grove.Crest - radius * 8f - falloff);
                }

                if (raised > current + 0.015f)
                {
                    heights[z, x] = (raised - origin.y) / size.y;
                    changed = true;
                }
            }

            if (!changed)
                return;
            data.SetHeights(xMin, zMin, heights);
            terrain.Flush();
            EditorUtility.SetDirty(data);
        }

        private static void PlantApproachGroundCover(Terrain terrain, Dictionary<Vector2Int, List<CombineInstance>[]> chunks,
            GameObject rocks, GameObject fern, GameObject sedge, Random random)
        {
            foreach (var grove in Groves)
            for (int i = 0; i < grove.Ground * 2; i++)
            {
                // Bias the first half into the canopy and allow softer clusters
                // to spill out onto ledges. The lane itself stays open.
                float reach = i < grove.Ground ? 0.75f : 1.15f;
                Vector2 point = InsideGrove(random, grove.Center, grove.Radii * reach);
                if (DistanceToRoad(point) < 2.7f || Vector2.Distance(point, GatePoint) < 10f)
                    continue;

                float patch = Mathf.PerlinNoise(point.x * 0.21f + 11, point.y * 0.21f);
                if (patch < 0.33f || random.NextDouble() > Mathf.Lerp(0.22f, 0.88f, patch))
                    continue;

                float variety = Range(random, 0, 1);
                if (variety < 0.17f)
                    AddGroundModel(terrain, chunks, rocks, 0, point, Range(random, 0.19f, 0.88f), random);
                else if (patch > 0.53f && variety < 0.34f)
                    AddGroundModel(terrain, chunks, fern, 1, point, Range(random, 0.9f, 1.94f), random);
                else
                    AddGroundModel(terrain, chunks, sedge, 1, point, Range(random, 0.68f, 1.85f), random);
            }

            var pockets = new[]
            {
                new Vector2(360.2f, 241.5f), new Vector2(371.2f, 245.6f), new Vector2(386.5f, 231.0f),
                new Vector2(343.4f, 249.0f), new Vector2(350.6f, 258.9f), new Vector2(377.8f, 246.2f)
            };
            foreach (Vector2 pocket in pockets)
            for (int i = 0; i < 25; i++)
            {
                Vector2 point = InsideGrove(random, pocket, new Vector2(2.8f, 2f));
                if (DistanceToRoad(point) < 3.15f || Vector2.Distance(point, ArrivalPoint) < 3.6f)
                    continue;
                bool broad = i % 6 == 0;
                AddGroundModel(terrain, chunks, broad ? fern : sedge, 1, point,
                    broad ? Range(random, 1.15f, 1.8f) : Range(random, 0.9f, 1.68f), random);
            }
        }

        private static void SoftenApron(float[,,] colors, int z, int x, int dirt, int forest, int moss,
            Vector2 point, float distance, float breakup)
        {
            float apron = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(221f, 231f, point.y))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(264f, 284f, point.y)));
            float shoulder = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 6f, distance))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(19f, 30f, distance)));
            float excess = Mathf.Max(0f, colors[z, x, dirt] - Mathf.Lerp(1f, 0.22f, apron * shoulder));
            float humus = Mathf.Lerp(0.28f, 0.77f, breakup);
            colors[z, x, dirt] -= excess;
            colors[z, x, forest] += humus * excess;
            colors[z, x, moss] += (1f - humus) * excess;
        }

        private static int PlantApproachCanopies(Terrain terrain, Transform root)
        {
            const string cedar = "Assets/Art/CedarValley/";
            var near = new[]
            {
                Load<GameObject>(cedar + "Models/TREE_Pine_01.fbx").GetComponentInChildren<MeshFilter>().sharedMesh,
                Load<GameObject>(cedar + "Models/TREE_Pine_02.fbx").GetComponentInChildren<MeshFilter>().sharedMesh
            };
            Mesh far = Load<GameObject>(cedar + "Models/TREE_Pine_Far.fbx").GetComponentInChildren<MeshFilter>().sharedMesh;
            var materials = new[]
            {
                Load<Material>(cedar + "Materials/M_Cedar_WoodTrim.mat"),
                Load<Material>(cedar + "Materials/M_Cedar_FoliageCutout.mat")
            };

            var stands = new GameObject("Approach Canopies");
            stands.transform.SetParent(root, false);
            var random = new Random(51657);
            var pines = new List<(Vector2 Point, float Scale, float Yaw, int Variant)>();
            var occupied = terrain.gameObject.scene.GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name == "ChoppablePineTree" || t.name == "IslandPine"
                    || t.name.StartsWith("Pine_Cedar_", StringComparison.Ordinal))
                .Select(t => new Vector2(t.position.x, t.position.z)).ToList();

            foreach (var grove in Groves)
            {
                int planted = 0;
                for (int attempt = 0; planted < grove.Pines && attempt < grove.Pines * 16; attempt++)
                {
                    Vector2 point = InsideGrove(random, grove.Center, grove.Radii);
                    if (DistanceToRoad(point) < 4.8f || GateViewDistance(point) < 4.65f
                        || Vector2.Distance(point, ShelterPoint) < 4.8f || Vector2.Distance(point, ArrivalPoint) < 6f
                        || Vector2.Distance(point, GatePoint) < 13f
                        || occupied.Any(other => (point - other).sqrMagnitude < 3.2f * 3.2f))
                        continue;

                    Vector3 local = OnGround(terrain, point) - terrain.transform.position;
                    Vector3 size = terrain.terrainData.size;
                    if (terrain.terrainData.GetSteepness(local.x / size.x, local.z / size.z) > 32f)
                        continue;

                    float scale = planted % 5 == 0 ? Range(random, 0.56f, 0.83f) : Range(random, 0.91f, 1.48f);
                    pines.Add((point, scale, Range(random, 0, 360), random.Next(near.Length)));
                    occupied.Add(point);
                    planted++;
                }
            }

            var stored = AssetDatabase.LoadAllAssetsAtPath(CanopyAsset).OfType<Mesh>().ToDictionary(mesh => mesh.name);
            foreach (var group in pines.GroupBy(tree => new Vector2Int(Mathf.FloorToInt(tree.Point.x / CanopyCellSize),
                         Mathf.FloorToInt(tree.Point.y / CanopyCellSize))))
            {
                var cell = new GameObject($"Canopy_{group.Key.x}_{group.Key.y}");
                cell.transform.SetParent(stands.transform, false);
                cell.transform.position = new Vector3(group.Key.x * CanopyCellSize, 0, group.Key.y * CanopyCellSize);
                var batches = new[] { new List<CombineInstance>(), new List<CombineInstance>(),
                    new List<CombineInstance>(), new List<CombineInstance>() };
                foreach (var tree in group)
                {
                    Vector3 position = OnGround(terrain, tree.Point) - cell.transform.position;
                    Quaternion rotation = Quaternion.Euler(0, tree.Yaw, 0);
                    Mesh full = near[tree.Variant];
                    Vector3 simpleScale = Vector3.one * tree.Scale;
                    simpleScale.y *= full.bounds.size.y / far.bounds.size.y;
                    Matrix4x4 fullTransform = Matrix4x4.TRS(position, rotation, Vector3.one * tree.Scale);
                    Matrix4x4 simpleTransform = Matrix4x4.TRS(position, rotation, simpleScale);
                    for (int slot = 0; slot < 2; slot++)
                    {
                        batches[slot].Add(new CombineInstance { mesh = full, subMeshIndex = slot, transform = fullTransform });
                        batches[slot + 2].Add(new CombineInstance { mesh = far, subMeshIndex = slot, transform = simpleTransform });
                    }

                    var trunk = new GameObject("Trunk Collider");
                    trunk.transform.SetParent(cell.transform, false);
                    trunk.transform.localPosition = position;
                    var capsule = trunk.AddComponent<CapsuleCollider>();
                    capsule.center = Vector3.up * 1.15f * tree.Scale;
                    capsule.height = 2.3f * tree.Scale;
                    capsule.radius = 0.17f * tree.Scale;
                }

                var visuals = new Renderer[4];
                for (int slot = 0; slot < batches.Length; slot++)
                {
                    string label = slot < 2 ? (slot == 0 ? "Near Bark" : "Near Needles")
                        : (slot == 2 ? "Far Bark" : "Far Needles");
                    Mesh mesh = BakeMesh(CanopyAsset, $"{cell.name}_{label}", batches[slot], stored);
                    visuals[slot] = CreateBakedVisual(cell.transform, label, mesh, materials[slot % 2]);
                }

                // Keep the deeper canopy cheap. Only the closest two banks
                // receive moving sun shadows from the detailed meshes.
                if (group.Key == new Vector2Int(17, 11) || group.Key == new Vector2Int(19, 12))
                {
                    visuals[0].shadowCastingMode = ShadowCastingMode.On;
                    visuals[1].shadowCastingMode = ShadowCastingMode.On;
                }

                var lod = cell.AddComponent<LODGroup>();
                lod.SetLODs(new[]
                {
                    new LOD(0.34f, new[] { visuals[0], visuals[1] }),
                    new LOD(0.044f, new[] { visuals[2], visuals[3] })
                });
                lod.RecalculateBounds();
            }

            return pines.Count;
        }

        private static void FinishApproachAtmosphere(Scene scene)
        {
            TaigaLighting lights = scene.GetRootGameObjects()
                .Select(go => go.GetComponent<TaigaLighting>()).FirstOrDefault(lighting => lighting != null);
            if (lights == null)
                return;
            var settings = new SerializedObject(lights);
            var distanceTint = new Color(0.53f, 0.60f, 0.64f);
            settings.FindProperty("dayFogColor").colorValue = distanceTint;
            settings.FindProperty("hazeStart").floatValue = 29f;
            settings.FindProperty("hazeEnd").floatValue = 240f;
            settings.ApplyModifiedPropertiesWithoutUndo();

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = distanceTint;
            RenderSettings.fogStartDistance = 29f;
            RenderSettings.fogEndDistance = 240f;
        }

        private static void RebuildApproachNavigation(Terrain terrain)
        {
            NavMeshSurface surface = terrain.GetComponent<NavMeshSurface>();
            if (surface == null)
                throw new InvalidOperationException("Terrain_Sculpt has no navigation surface.");
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            if (surface.navMeshData == null)
                throw new InvalidOperationException("Unity did not bake the new approach navigation.");
            EditorUtility.SetDirty(surface);
        }
    }
}

