using System.Collections.Generic;
using System.Linq;
using Perimeter.AI;
using Perimeter.Interaction;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Perimeter.Editor
{
    public static partial class TaigaGameplayKit
    {
        private const string CabinPrefab = Prefabs + "WardenCabin.prefab";
        private const string BedPrefab = Prefabs + "WardenBed.prefab";
        private const string HutPrefab = Prefabs + "TaigaHut.prefab";
        private const string WorkshopPrefab = Prefabs + "TaigaWorkshop.prefab";

        private readonly struct HouseDimensions
        {
            public readonly float HalfWidth, Front, Floor, HalfOpening, Head, Eave;

            public HouseDimensions(float halfWidth, float front, float floor, float halfOpening, float head, float eave)
            {
                HalfWidth = halfWidth;
                Front = front;
                Floor = floor;
                HalfOpening = halfOpening;
                Head = head;
                Eave = eave;
            }
        }

        private static void InstallBuildings(Scene scene, Dictionary<string, MeshRenderer> models, Material stone, Material wood)
        {
            var lodge = new HouseDimensions(4.0f, 2.30f, 0.60f, 0.84f, 2.72f, 3.25f);
            var hutPlan = new HouseDimensions(2.2f, 1.80f, 0.65f, 0.55f, 2.71f, 3.15f);
            var workshopPlan = new HouseDimensions(2.4f, 1.85f, 0.48f, 0.70f, 2.65f, 2.80f);
            UpdatePrefab(CabinPrefab, go => ConfigureHouse(go.transform, models["Lodge"], models["DoorLeaf"], stone, lodge));
            SaveHousePrefab(HutPrefab, "TaigaHut", models["Hut"], models["DoorLeaf"], stone, hutPlan);
            SaveHousePrefab(WorkshopPrefab, "TaigaWorkshop", models["Workshop"], models["DoorLeaf"], stone, workshopPlan);

            UpdatePrefab(BedPrefab, go =>
            {
                SetVisual(Child(go.transform, "Visual"), models["Bed"], true);
                BoxCollider bedCollider = GetOrAdd<BoxCollider>(go);
                bedCollider.center = new Vector3(0f, 0.37f, 0f);
                bedCollider.size = new Vector3(1.17f, 0.74f, 2.05f);
                var obstacle = GetOrAdd<NavMeshObstacle>(go);
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.center = bedCollider.center;
                obstacle.size = bedCollider.size;
                obstacle.carving = true;
                Child(go.transform, "Rest Point").localPosition = new Vector3(-1.24f, 0f, 0.1f);
            });

            Terrain terrain = GetTerrain(scene);
            GameObject[] roots = scene.GetRootGameObjects();
            Transform cabin = roots.First(go => go.name == "WardenCabin").transform;
            Transform bed = roots.First(go => go.name == "WardenBed").transform;
            PlaceHouse(cabin, terrain, new Vector2(cabin.position.x, cabin.position.z), 0.27f);
            Transform hut = SceneHouse(scene, "Foragers Hut", HutPrefab);
            PlaceHouse(hut, terrain, new Vector2(371.2f, 201.8f), 0.31f);
            Transform workshop = SceneHouse(scene, "Taiga Workshop", WorkshopPrefab);
            PlaceHouse(workshop, terrain, new Vector2(388.6f, 201.1f), 0.20f);
            Box(workshop, "Workbench Collision", new Vector3(0f, 0.74f, -1.28f), new Vector3(2.4f, 0.54f, 0.57f));
            SetVisual(Child(cabin, "Visual"), models["Lodge"], true);
            Transform bedVisual = Child(bed, "Visual");
            SetVisual(bedVisual, models["Bed"], true);
            bedVisual.gameObject.SetActive(true);
            bedVisual.GetComponent<MeshRenderer>().enabled = true;
            foreach (Transform child in bed)
                if (child.name == "SM_Bed") child.gameObject.SetActive(false);
            bed.SetPositionAndRotation(cabin.TransformPoint(new Vector3(2.73f, 0.602f, -0.74f)), cabin.rotation);
            Transform restPoint = bed.Find("Rest Point");
            var survivor = roots.Select(go => go.GetComponent<SurvivorNPC>()).FirstOrDefault(npc => npc != null);
            if (survivor != null && restPoint != null)
            {
                var settings = new SerializedObject(survivor);
                settings.FindProperty("restStation").objectReferenceValue = restPoint;
                var station = settings.FindProperty("currentStation");
                if (station.objectReferenceValue == bed) station.objectReferenceValue = restPoint;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            Transform journal = cabin.Find("CabinJournal");
            if (journal != null)
            {
                var table = Step(cabin, "Journal Table", new Vector3(-2.58f, 0.92f, -1.34f),
                    new Vector3(1.14f, 0.64f, 0.54f), wood);
                journal.localPosition = table.localPosition + Vector3.up * 0.34f;
            }
        }

        private static void SaveHousePrefab(string path, string name, MeshRenderer shell, MeshRenderer leaf, Material stone,
            HouseDimensions dimensions)
        {
            var temporary = new GameObject(name);
            try
            {
                ConfigureHouse(temporary.transform, shell, leaf, stone, dimensions);
                PrefabUtility.SaveAsPrefabAsset(temporary, path);
            }
            finally { Object.DestroyImmediate(temporary); }
        }

        private static Transform SceneHouse(Scene scene, string name, string path)
        {
            GameObject house = scene.GetRootGameObjects().FirstOrDefault(go => go.name == name);
            if (house != null) return house.transform;
            house = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(path), scene);
            house.name = name;
            return house.transform;
        }

        private static void ConfigureHouse(Transform root, MeshRenderer shell, MeshRenderer leaf, Material stone,
            HouseDimensions dimensions)
        {
            SetVisual(Child(root, "Visual"), shell, true);
            if (root.TryGetComponent(out BoxCollider obsolete)) Object.DestroyImmediate(obsolete);

            float halfWidth = dimensions.HalfWidth;
            float front = dimensions.Front;
            float floor = dimensions.Floor;
            float halfOpening = dimensions.HalfOpening;
            float head = dimensions.Head;
            float eave = dimensions.Eave;
            float walls = eave - floor;
            float wallY = (eave + floor) * 0.5f;
            var collision = Child(root, "House Collision");
            Box(collision, "Floor", new Vector3(0, floor - 0.14f, 0), new Vector3(halfWidth * 2, 0.28f, front * 2));
            Box(collision, "Back", new Vector3(0, wallY, -front), new Vector3(halfWidth * 2, walls, 0.23f));
            Box(collision, "Left", new Vector3(-halfWidth, wallY, 0), new Vector3(0.23f, walls, front * 2));
            Box(collision, "Right", new Vector3(halfWidth, wallY, 0), new Vector3(0.23f, walls, front * 2));
            for (int side = -1; side <= 1; side += 2)
                Box(collision, "Front " + side, new Vector3(side * (halfWidth + halfOpening) * 0.5f, wallY, front),
                    new Vector3(halfWidth - halfOpening, walls, 0.23f));
            Box(collision, "Lintel", new Vector3(0, (eave + head) * 0.5f, front),
                new Vector3(halfOpening * 2, eave - head, 0.24f));

            // Two low treads meet the floor within the player's step height.
            Step(root, "Entry Landing", new Vector3(0, floor - 0.12f, front + 0.20f),
                new Vector3(halfOpening * 2 + 0.14f, 0.24f, 0.46f), stone);
            Step(root, "Entry Step", new Vector3(0, floor - 0.34f, front + 0.58f),
                new Vector3(halfOpening * 2 + 0.27f, 0.22f, 0.46f), stone);

            var door = Child(root, "Hinged Door");
            float width = halfOpening * 2f - 0.04f;
            float height = head - floor - 0.04f;
            door.localPosition = new Vector3(width * 0.5f, floor + 0.01f, front + 0.13f);
            door.localRotation = Quaternion.identity;
            door.localScale = Vector3.one;
            var panel = Child(door, "Door Panel");
            SetVisual(panel, leaf, true);
            // Imported FBX coordinates are in centimeters and the y/z axes are swapped.
            panel.localScale = Vector3.Scale(panel.localScale, new Vector3(width, 1f, height / 2.10f));
            FitDoorSwing(door, width, height);
        }

        private static void PlaceHouse(Transform house, Terrain terrain, Vector2 site, float foundationDepth)
        {
            house.position = Ground(terrain, site) - Vector3.up * foundationDepth;
            house.rotation = Quaternion.identity;
            house.localScale = Vector3.one;
        }

        private static void InstallCaves(Scene scene, Dictionary<string, MeshRenderer> models)
        {
            Terrain terrain = GetTerrain(scene);
            GameObject oldFacade = GameObject.Find("Landscape/Props/CaveMouth");
            if (oldFacade != null) oldFacade.SetActive(false);
            var root = scene.GetRootGameObjects().FirstOrDefault(go => go.name == "Taiga Underground");
            if (root == null) root = new GameObject("Taiga Underground");

            PlaceCave(root.transform, terrain, "Stone Hollow", models["Cave"], new Vector2(-120f, -438f), 90f);
            PlaceCave(root.transform, terrain, "Old Quarry Mine", models["Mine"], new Vector2(51f, -377f), 0f);
            EditorUtility.SetDirty(terrain.terrainData);
        }

        private static void PlaceCave(Transform root, Terrain terrain, string name, MeshRenderer model, Vector2 entrance, float yaw)
        {
            bool firstPlacement = root.Find(name) == null;
            Transform site = Child(root, name);
            if (firstPlacement)
            {
                site.SetPositionAndRotation(Ground(terrain, entrance) - Vector3.up * 0.22f, Quaternion.Euler(0f, yaw, 0f));
                ShapeCaveGround(terrain, site);
            }

            Transform visual = Child(site, "Cave Rock");
            visual.gameObject.layer = terrain.gameObject.layer;
            SetVisual(visual, model, true);
            var collider = GetOrAdd<MeshCollider>(visual.gameObject);
            collider.sharedMesh = visual.GetComponent<MeshFilter>().sharedMesh;
            collider.convex = false;

            Transform lamp = Child(site, "Interior Light");
            lamp.localPosition = new Vector3(0.45f, 2.25f, -9.4f);
            var light = GetOrAdd<Light>(lamp.gameObject);
            light.type = LightType.Point;
            light.color = name == "Old Quarry Mine" ? new Color(1f, 0.73f, 0.44f) : new Color(0.58f, 0.72f, 0.90f);
            light.range = 12.0f;
            light.intensity = 4.5f;
            light.shadows = LightShadows.None;
        }

        private static void ShapeCaveGround(Terrain terrain, Transform site)
        {
            TerrainData data = terrain.terrainData;
            Vector3 origin = terrain.transform.position;
            Vector3 size = data.size;
            int last = data.heightmapResolution - 1;
            Vector3 center = site.TransformPoint(new Vector3(0f, 0f, -6f)) - origin;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((center.x - 18f) / size.x * last), 0, last);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((center.x + 18f) / size.x * last), 0, last);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((center.z - 18f) / size.z * last), 0, last);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((center.z + 18f) / size.z * last), 0, last);
            float[,] heights = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
            float level = (site.position.y + 0.12f - origin.y) / size.y;
            for (int z = 0; z < heights.GetLength(0); z++)
            for (int x = 0; x < heights.GetLength(1); x++)
            {
                Vector3 world = origin + new Vector3(size.x * (x0 + x) / last, 0f, size.z * (z0 + z) / last);
                Vector3 p = site.InverseTransformPoint(world);
                float lateral = Mathf.Abs(p.x - (p.z < -5f ? -0.35f : 0f));
                float end = Mathf.Max(p.z - 3.3f, -16.0f - p.z, 0f);
                float weight = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 7.4f, lateral)))
                    * (1f - Mathf.SmoothStep(0f, 1f, end / 5.1f));
                heights[z, x] = Mathf.Lerp(heights[z, x], level, weight);
            }
            data.SetHeights(x0, z0, heights);
        }

        private static Terrain GetTerrain(Scene scene) =>
            scene.GetRootGameObjects().Select(go => go.GetComponent<Terrain>()).First(t => t != null);

        private static Vector3 Ground(Terrain terrain, Vector2 point)
        {
            var pos = new Vector3(point.x, 0f, point.y);
            pos.y = terrain.SampleHeight(pos) + terrain.transform.position.y;
            return pos;
        }

        private static void Box(Transform parent, string name, Vector3 center, Vector3 size)
        {
            BoxCollider collider = GetOrAdd<BoxCollider>(Child(parent, name).gameObject);
            collider.center = center;
            collider.size = size;
        }

        private static Transform Step(Transform root, string name, Vector3 center, Vector3 size, Material material)
        {
            Transform step = root.Find(name);
            if (step == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name;
                step = go.transform;
                step.SetParent(root, false);
            }
            step.localPosition = center;
            step.localScale = size;
            step.GetComponent<MeshRenderer>().sharedMaterial = material;
            return step;
        }
    }
}
