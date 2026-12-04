using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Perimeter.Core;
using Perimeter.Player;
using Perimeter.Combat;

namespace Perimeter.Editor
{
    /// <summary>
    /// Installs the bow, crossbow and fishing rod into the Player prefab, makes
    /// the arrow/bolt projectiles, and improves the shoulder log visuals.
    /// Run from Perimeter > Setup > Install Bow Crossbow Fishing.
    /// </summary>
    public static class PerimeterEquipmentSetup
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string ArrowPrefabPath = "Assets/Prefabs/Projectiles/ArrowProjectile.prefab";
        private const string BoltPrefabPath = "Assets/Prefabs/Projectiles/BoltProjectile.prefab";
        private const string StringMaterialPath = "Assets/Art/Materials/M_WeaponString.mat";

        [MenuItem("Perimeter/Setup/Install Bow Crossbow Fishing", false, 31)]
        public static void InstallAll()
        {
            EnsureFolders();

            GameObject arrowPrefab = CreateProjectilePrefab(
                ArrowPrefabPath, "SM_Arrow", "ArrowProjectile", ResourceType.Arrow, "Arrow");
            GameObject boltPrefab = CreateProjectilePrefab(
                BoltPrefabPath, "SM_Bolt", "BoltProjectile", ResourceType.Bolt, "Bolt");

            ProceduralWeaponModels.Assets weapons = ProceduralWeaponModels.EnsureAssets();
            InstallPlayerEquipment(arrowPrefab, boltPrefab, weapons);
            FixLogVisuals();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[PerimeterEquipmentSetup] Bow, crossbow, fishing rod and reusable projectiles installed.");
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Projectiles"))
            {
                AssetDatabase.CreateFolder("Assets/Prefabs", "Projectiles");
            }
        }

        private static GameObject CreateProjectilePrefab(string path, string sourcePrefab,
            string prefabName, ResourceType resource, string visualName)
        {
            GameObject root = new GameObject(prefabName);
            root.name = prefabName;
            root.layer = 2; // Ignore Raycast, so projectiles never block camera rays.

            float length = sourcePrefab == "SM_Bolt" ? 0.36f : 0.79f;
            Mesh mesh;
            Material material;
            Vector3 center;
            GetLod0Visual("Assets/Prefabs/Props/" + sourcePrefab + ".prefab", out mesh, out material, out center);

            GameObject visual = new GameObject(visualName);
            visual.transform.SetParent(root.transform, false);
            visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            visual.transform.localPosition = new Vector3(0f, 0f, -length * 0.5f);
            visual.transform.localScale = Vector3.one;
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            BoxCollider collider = root.GetComponent<BoxCollider>();
            if (collider == null) collider = root.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(0.09f, 0.09f, length + 0.12f);
            collider.center = Vector3.zero;

            StickProjectile projectile = root.GetComponent<StickProjectile>();
            if (projectile == null) projectile = root.AddComponent<StickProjectile>();

            SerializedObject so = new SerializedObject(projectile);
            Set(so, "resourceType", (int)resource);
            Set(so, "visualRoot", visual.transform);
            Set(so, "embedDepth", length * 0.46f);
            Set(so, "radius", 0.025f);
            Set(so, "airDrag", 0.015f);
            so.ApplyModifiedPropertiesWithoutUndo();

            if (PlayerSettings.colorSpace == ColorSpace.Linear)
            {
                // Keep the selected material as-is; the atlas is already authored
                // for the project's color space.
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void InstallPlayerEquipment(GameObject arrowPrefab, GameObject boltPrefab,
            ProceduralWeaponModels.Assets weapons)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (root == null)
            {
                Debug.LogError("[PerimeterEquipmentSetup] Player.prefab not found.");
                return;
            }

            Transform handSlot = FindDeep(root.transform, "HandSlot");
            if (handSlot == null)
            {
                Debug.LogError("[PerimeterEquipmentSetup] HandSlot not found in Player.prefab.");
                PrefabUtility.UnloadPrefabContents(root);
                return;
            }

            Material stringMaterial = EnsureStringMaterial();

            InstallAxeVisual(handSlot);
            PlayerBow bow = InstallBow(handSlot, arrowPrefab, stringMaterial, weapons.Bow, weapons.Material);
            PlayerCrossbow crossbow = InstallCrossbow(handSlot, boltPrefab, stringMaterial, weapons.Crossbow, weapons.Material);
            PlayerFishingRod rod = InstallFishingRod(handSlot, stringMaterial, weapons.FishingRod, weapons.Material);

            PlayerWeaponManager manager = root.GetComponent<PlayerWeaponManager>();
            if (manager == null) manager = root.GetComponentInChildren<PlayerWeaponManager>(true);
            if (manager != null)
            {
                SerializedObject so = new SerializedObject(manager);
                Set(so, "bow", bow);
                Set(so, "crossbow", crossbow);
                Set(so, "fishingRod", rod);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            ImproveShoulderLogs(root.transform);

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void InstallAxeVisual(Transform handSlot)
        {
            Transform axe = FindDeep(handSlot, "AxeWeapon");
            if (axe == null) return;

            axe.localPosition = new Vector3(0.18f, -0.1f, 0.12f);
            ClearChildren(axe);

            Transform visual = CreatePropVisual(axe,
                "Assets/Prefabs/Props/SM_Axe.prefab", "Visual", 0.5f, false);
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.Euler(-20f, 0f, -12f);

            PlayerAxe axeComponent = axe.GetComponent<PlayerAxe>();
            if (axeComponent != null)
            {
                SerializedObject so = new SerializedObject(axeComponent);
                Set(so, "weaponModel", axe);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            axe.gameObject.SetActive(true);
        }

        private static PlayerBow InstallBow(Transform handSlot, GameObject arrowPrefab, Material stringMaterial,
            Mesh bowMesh, Material weaponMaterial)
        {
            GameObject root = GetOrCreateChild(handSlot, "BowWeapon");
            root.transform.localPosition = new Vector3(0.14f, 0.22f, 0.16f);
            root.transform.localRotation = Quaternion.Euler(-2f, -20f, 7f);
            root.transform.localScale = Vector3.one;

            PlayerBow bow = root.GetComponent<PlayerBow>();
            if (bow == null) bow = root.AddComponent<PlayerBow>();

            ClearChildren(root.transform);
            Transform visual = CreateMeshVisual(root.transform, bowMesh, weaponMaterial, "Visual");
            visual.localScale = Vector3.one * 0.6f;

            LineRenderer line = CreateString(root.transform, stringMaterial, "BowString", 0.005f);

            GameObject nocked = CreatePropVisual(root.transform,
                "Assets/Prefabs/Props/SM_Arrow.prefab", "NockedArrow", 0.60f, false).gameObject;
            nocked.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            nocked.transform.localPosition = new Vector3(0f, 0f, -0.09f);
            nocked.SetActive(false);

            SerializedObject so = new SerializedObject(bow);
            Set(so, "weaponModel", root.transform);
            Set(so, "arrowVisual", nocked.transform);
            Set(so, "bowString", line);
            Set(so, "arrowPrefab", arrowPrefab);
            Set(so, "restLocalPosition", new Vector3(0.14f, 0.22f, 0.16f));
            Set(so, "restLocalEuler", new Vector3(-2f, -20f, 7f));
            Set(so, "drawLocalPosition", new Vector3(0.06f, 0.24f, 0.10f));
            Set(so, "drawLocalEuler", new Vector3(-1f, -8f, 3f));
            Set(so, "bowHalfHeight", 0.342f);
            Set(so, "stringTipZ", -0.114f);
            Set(so, "stringPull", 0.144f);
            so.ApplyModifiedPropertiesWithoutUndo();

            root.SetActive(false);
            return bow;
        }

        private static PlayerCrossbow InstallCrossbow(Transform handSlot, GameObject boltPrefab, Material stringMaterial,
            Mesh crossbowMesh, Material weaponMaterial)
        {
            GameObject root = GetOrCreateChild(handSlot, "CrossbowWeapon");
            root.transform.localPosition = new Vector3(0.10f, -0.05f, 0.22f);
            root.transform.localRotation = Quaternion.Euler(-4f, 0f, 0f);
            root.transform.localScale = Vector3.one;

            PlayerCrossbow crossbow = root.GetComponent<PlayerCrossbow>();
            if (crossbow == null) crossbow = root.AddComponent<PlayerCrossbow>();

            ClearChildren(root.transform);
            CreateMeshVisual(root.transform, crossbowMesh, weaponMaterial, "Visual");

            LineRenderer line = CreateString(root.transform, stringMaterial, "BowString", 0.007f);

            GameObject nocked = CreatePropVisual(root.transform,
                "Assets/Prefabs/Props/SM_Bolt.prefab", "NockedBolt", 0.7f, false).gameObject;
            nocked.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            nocked.transform.localPosition = new Vector3(0f, 0.10f, 0.02f);

            SerializedObject so = new SerializedObject(crossbow);
            Set(so, "weaponModel", root.transform);
            Set(so, "boltVisual", nocked.transform);
            Set(so, "bowString", line);
            Set(so, "boltPrefab", boltPrefab);
            Set(so, "restLocalPosition", new Vector3(0.10f, -0.05f, 0.22f));
            Set(so, "restLocalEuler", new Vector3(-4f, 0f, 0f));
            Set(so, "reloadLocalPosition", new Vector3(0.12f, -0.18f, 0.12f));
            Set(so, "reloadLocalEuler", new Vector3(-35f, -15f, 12f));
            Set(so, "limbHalfSpan", 0.485f);
            Set(so, "stringFrontZ", 0.48f);
            Set(so, "stringLoadedZ", 0.01f);
            so.ApplyModifiedPropertiesWithoutUndo();

            root.SetActive(false);
            return crossbow;
        }

        private static PlayerFishingRod InstallFishingRod(Transform handSlot, Material stringMaterial,
            Mesh rodMesh, Material weaponMaterial)
        {
            GameObject root = GetOrCreateChild(handSlot, "FishingRodWeapon");
            root.transform.localPosition = new Vector3(0.22f, 0.02f, 0.15f);
            root.transform.localRotation = Quaternion.Euler(16f, 0f, 0f);
            root.transform.localScale = Vector3.one;

            PlayerFishingRod rod = root.GetComponent<PlayerFishingRod>();
            if (rod == null) rod = root.AddComponent<PlayerFishingRod>();

            ClearChildren(root.transform);
            CreateMeshVisual(root.transform, rodMesh, weaponMaterial, "Visual");

            GameObject tip = new GameObject("RodTip");
            tip.transform.SetParent(root.transform, false);
            tip.transform.localPosition = new Vector3(0f, 0.12f, 2.105f);

            LineRenderer line = CreateString(root.transform, stringMaterial, "FishingLine", 0.006f);
            line.positionCount = 16;

            SerializedObject so = new SerializedObject(rod);
            Set(so, "weaponModel", root.transform);
            Set(so, "rodTip", tip.transform);
            Set(so, "fishingLine", line);
            Set(so, "restLocalPosition", new Vector3(0.22f, 0.02f, 0.15f));
            Set(so, "restLocalEuler", new Vector3(16f, 0f, 0f));
            Set(so, "biteWindow", 2.4f);
            so.ApplyModifiedPropertiesWithoutUndo();

            root.SetActive(false);
            return rod;
        }

        private static void ImproveShoulderLogs(Transform playerRoot)
        {
            Transform shoulder = FindDeep(playerRoot, "ShoulderSlot");
            if (shoulder == null) return;
            shoulder.localPosition = new Vector3(-0.48f, 1.35f, 0.72f);
            shoulder.localRotation = Quaternion.identity;

            Mesh logMesh;
            Material logMaterial;
            Vector3 logCenter;
            GetLod0Visual("Assets/Prefabs/Props/SM_Log.prefab", out logMesh, out logMaterial, out logCenter);

            for (int i = 1; i <= 3; i++)
            {
                Transform slot = FindDeep(shoulder, "LogSlot_" + i);
                if (slot == null) continue;

                slot.localPosition = new Vector3(0f, -(i - 1) * 0.13f, 0f);
                slot.localRotation = Quaternion.Euler(0f, 90f, 0f);
                slot.localScale = Vector3.one;

                Transform visual = slot.Find("Visual");
                if (visual == null)
                {
                    GameObject go = new GameObject("Visual");
                    go.transform.SetParent(slot, false);
                    visual = go.transform;
                }

                visual.localScale = Vector3.one * 0.60f;
                visual.localPosition = Vector3.zero;
                visual.localRotation = Quaternion.identity;

                MeshFilter filter = visual.GetComponent<MeshFilter>();
                if (filter == null) filter = visual.gameObject.AddComponent<MeshFilter>();
                filter.sharedMesh = logMesh;

                MeshRenderer renderer = visual.GetComponent<MeshRenderer>();
                if (renderer == null) renderer = visual.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = logMaterial;
                renderer.enabled = true;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
        }

        private static void FixLogVisuals()
        {
            Mesh logMesh;
            Material logMaterial;
            Vector3 logCenter;
            GetLod0Visual("Assets/Prefabs/Props/SM_Log.prefab", out logMesh, out logMaterial, out logCenter);

            const string logItemPath = "Assets/Prefabs/LogItem.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(logItemPath);
            if (root == null) return;

            Transform visual = root.transform.Find("Visual");
            if (visual == null)
            {
                GameObject go = new GameObject("Visual");
                go.transform.SetParent(root.transform, false);
                visual = go.transform;
            }

            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.Euler(0f, 90f, 0f);
            visual.localScale = Vector3.one * 0.9f;

            MeshFilter filter = visual.GetComponent<MeshFilter>();
            if (filter == null) filter = visual.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = logMesh;

            MeshRenderer renderer = visual.GetComponent<MeshRenderer>();
            if (renderer == null) renderer = visual.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = logMaterial;
            renderer.enabled = true;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;

            BoxCollider box = root.GetComponent<BoxCollider>();
            if (box != null)
            {
                box.size = new Vector3(0.42f, 0.42f, 1.12f);
                box.center = new Vector3(0f, 0.2f, 0f);
            }

            Rigidbody body = root.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            }

            PrefabUtility.SaveAsPrefabAsset(root, logItemPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static Transform CreatePropVisual(Transform parent, string prefabPath, string name,
            float scale, bool centerVisual)
        {
            Mesh mesh;
            Material material;
            Vector3 center;
            GetLod0Visual(prefabPath, out mesh, out material, out center);

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            if (centerVisual) go.transform.localPosition = -center * scale;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            return go.transform;
        }

        private static Transform CreateMeshVisual(Transform parent, Mesh mesh, Material material, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        private static LineRenderer CreateString(Transform parent, Material material, string name, float width)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 3;
            line.startWidth = width;
            line.endWidth = width;
            line.numCapVertices = 2;
            line.sharedMaterial = material;
            line.startColor = new Color(0.88f, 0.82f, 0.66f, 0.95f);
            line.endColor = new Color(0.88f, 0.82f, 0.66f, 0.95f);
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private static Material EnsureStringMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(StringMaterialPath);
            if (mat != null) return mat;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            mat = new Material(shader) { name = "M_WeaponString" };
            mat.color = new Color(0.88f, 0.82f, 0.66f, 1f);
            AssetDatabase.CreateAsset(mat, StringMaterialPath);
            return mat;
        }

        private static void GetLod0Visual(string prefabPath, out Mesh mesh, out Material material, out Vector3 center)
        {
            mesh = null;
            material = null;
            center = Vector3.zero;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return;

            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.name != "LOD0") continue;
                mesh = filter.sharedMesh;
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    material = renderer.sharedMaterial;
                    center = renderer.bounds.center;
                }
                break;
            }

            if (mesh == null)
            {
                foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    mesh = filter.sharedMesh;
                    MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                    if (renderer != null)
                    {
                        material = renderer.sharedMaterial;
                        center = renderer.bounds.center;
                    }
                    break;
                }
            }
        }

        private static GameObject GetOrCreateChild(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return existing.gameObject;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(parent.GetChild(i).gameObject);
            }
        }

        private static void Set(SerializedObject so, string field, Object value)
        {
            SerializedProperty prop = so.FindProperty(field);
            if (prop != null) prop.objectReferenceValue = value;
        }

        private static void Set(SerializedObject so, string field, int value)
        {
            SerializedProperty prop = so.FindProperty(field);
            if (prop != null) prop.intValue = value;
        }

        private static void Set(SerializedObject so, string field, float value)
        {
            SerializedProperty prop = so.FindProperty(field);
            if (prop != null) prop.floatValue = value;
        }

        private static void Set(SerializedObject so, string field, Vector3 value)
        {
            SerializedProperty prop = so.FindProperty(field);
            if (prop != null) prop.vector3Value = value;
        }
    }
}
