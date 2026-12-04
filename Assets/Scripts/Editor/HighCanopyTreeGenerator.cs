using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Perimeter.Environment;

namespace Perimeter.Editor
{
    /// <summary>
    /// Builds tall, bare-trunked pine/spruce meshes so the player can walk up to
    /// a tree without the camera ending up inside a low canopy. Also installs
    /// the new meshes into the baked forest chunks and the choppable prefab.
    /// </summary>
    public static class HighCanopyTreeGenerator
    {
        public sealed class TreeAssets
        {
            public Mesh PineNear;
            public Mesh PineFar;
            public Mesh SpruceNear;
            public Mesh SpruceFar;
            public Material Material;
        }

        private const string PineNearPath = "Assets/Art/Models/Landscape/pine_high_canopy.asset";
        private const string PineFarPath = "Assets/Art/Models/Landscape/pine_high_canopy_far.asset";
        private const string SpruceNearPath = "Assets/Art/Models/Landscape/spruce_high_canopy.asset";
        private const string SpruceFarPath = "Assets/Art/Models/Landscape/spruce_high_canopy_far.asset";
        private const string TreePrefabPath = "Assets/Prefabs/ChoppablePineTree.prefab";

        private class MeshData
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<int> Triangles = new List<int>();

            public int Add(Vector3 v, Color c)
            {
                Vertices.Add(v);
                Colors.Add(c);
                return Vertices.Count - 1;
            }

            public void Tri(int a, int b, int c)
            {
                Triangles.Add(a);
                Triangles.Add(b);
                Triangles.Add(c);
            }
        }

        [MenuItem("Perimeter/World/Upgrade Forest To High Canopy Trees", false, 30)]
        public static void UpgradeWorld()
        {
            TreeAssets assets = EnsureAssets();
            UpgradeChoppablePrefab(assets.PineNear, assets.Material);
            UpgradeSceneForest(assets);

            Debug.Log("[HighCanopyTrees] Forest upgraded to high-canopy trees (safe branch clearance at eye height).");
        }

        public static TreeAssets EnsureAssets()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_LowPolyPine.mat");
            if (material == null)
            {
                Shader shader = Shader.Find("Custom/VertexColorLit");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
                material = new Material(shader) { name = "M_HighCanopyPine" };
                AssetDatabase.CreateAsset(material, "Assets/Art/Materials/M_HighCanopyPine.mat");
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);

            var assets = new TreeAssets
            {
                Material = material,
                PineNear = BuildPine(false),
                PineFar = BuildPine(true),
                SpruceNear = BuildSpruce(false),
                SpruceFar = BuildSpruce(true)
            };

            AssetDatabase.SaveAssets();
            return assets;
        }

        private static Mesh BuildPine(bool far)
        {
            var md = new MeshData();

            Color barkLow = new Color(0.24f, 0.16f, 0.10f);
            Color barkHigh = new Color(0.38f, 0.27f, 0.16f);
            Color dark = far ? new Color(0.12f, 0.22f, 0.10f) : new Color(0.10f, 0.21f, 0.08f);
            Color mid = new Color(0.16f, 0.30f, 0.11f);
            Color light = new Color(0.27f, 0.43f, 0.17f);

            int sides = far ? 6 : 9;
            AddTrunk(md, 0f, 6.4f, 0.34f, 0.15f, far ? 5 : 8, barkLow, barkHigh);

            // The far mesh mirrors the near silhouette exactly (same trunk
            // height and the same five canopy tiers). The only difference is
            // the facet count, so switching LOD no longer looks like a tree
            // changing into a different model.
            AddCone(md, 5.2f, 2.9f, 2.75f, sides, dark, mid);
            AddCone(md, 7.0f, 2.7f, 2.25f, sides, dark, mid);
            AddCone(md, 8.7f, 2.45f, 1.65f, sides, mid, mid);
            AddCone(md, 10.3f, 2.2f, 1.05f, sides, mid, light);
            AddCone(md, 11.75f, 2.0f, 0.55f, sides, mid, light);

            return SaveMesh(far ? PineFarPath : PineNearPath, far ? "pine_high_canopy_far" : "pine_high_canopy", md);
        }

        private static Mesh BuildSpruce(bool far)
        {
            var md = new MeshData();

            Color barkLow = new Color(0.20f, 0.14f, 0.09f);
            Color barkHigh = new Color(0.32f, 0.23f, 0.14f);
            Color dark = new Color(0.07f, 0.17f, 0.10f);
            Color mid = new Color(0.11f, 0.25f, 0.13f);
            Color light = new Color(0.19f, 0.35f, 0.18f);

            int sides = far ? 6 : 9;
            AddTrunk(md, 0f, 5.6f, 0.30f, 0.12f, far ? 5 : 8, barkLow, barkHigh);

            AddCone(md, 4.5f, 3.0f, 2.55f, sides, dark, mid);
            AddCone(md, 6.3f, 2.8f, 2.15f, sides, dark, mid);
            AddCone(md, 8.0f, 2.6f, 1.7f, sides, mid, mid);
            AddCone(md, 9.5f, 2.4f, 1.15f, sides, mid, light);
            AddCone(md, 10.9f, 2.2f, 0.58f, sides, mid, light);

            return SaveMesh(far ? SpruceFarPath : SpruceNearPath, far ? "spruce_high_canopy_far" : "spruce_high_canopy", md);
        }

        private static Mesh SaveMesh(string path, string name, MeshData md)
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }

            mesh.Clear();
            mesh.name = name;
            mesh.SetVertices(md.Vertices);
            mesh.SetColors(md.Colors);
            mesh.SetTriangles(md.Triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void AddTrunk(MeshData md, float baseY, float height, float bottomRadius, float topRadius,
            int sides, Color bottomColor, Color topColor)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = (float)i / sides * Mathf.PI * 2f;
                float a1 = (float)(i + 1) / sides * Mathf.PI * 2f;

                Vector3 b0 = new Vector3(Mathf.Cos(a0) * bottomRadius, baseY, Mathf.Sin(a0) * bottomRadius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * bottomRadius, baseY, Mathf.Sin(a1) * bottomRadius);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * topRadius, baseY + height, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * topRadius, baseY + height, Mathf.Sin(a1) * topRadius);

                int i0 = md.Add(b0, bottomColor);
                int i1 = md.Add(t0, topColor);
                int i2 = md.Add(t1, topColor);
                md.Tri(i0, i1, i2);

                i0 = md.Add(b0, bottomColor);
                i1 = md.Add(t1, topColor);
                i2 = md.Add(b1, bottomColor);
                md.Tri(i0, i1, i2);
            }

            AddDisc(md, new Vector3(0f, baseY, 0f), bottomRadius, sides, bottomColor * 0.7f, true);
        }

        private static void AddCone(MeshData md, float baseY, float height, float radius, int sides,
            Color bottomColor, Color topColor)
        {
            Vector3 apex = new Vector3(0f, baseY + height, 0f);

            // Use two rings: a slightly darker, wider skirt and the main cone.
            for (int i = 0; i < sides; i++)
            {
                float a0 = (float)i / sides * Mathf.PI * 2f;
                float a1 = (float)(i + 1) / sides * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, baseY, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, baseY, Mathf.Sin(a1) * radius);

                int i0 = md.Add(apex, topColor);
                int i1 = md.Add(p1, bottomColor);
                int i2 = md.Add(p0, bottomColor);
                md.Tri(i0, i1, i2);
            }

            // Close every tier from underneath with a shallow recessed funnel.
            // An open cone shows only its outer shell; from below the back
            // faces are culled and the canopy reads as transparent. A flat
            // lid fixes the hole but gives the trees a stack-of-plates look,
            // so the underside is recessed inside the rim instead.
            float funnelDepth = Mathf.Max(0.18f, height * 0.20f);
            int funnelCenter = md.Add(new Vector3(0f, baseY + funnelDepth, 0f), bottomColor * 0.70f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = (float)i / sides * Mathf.PI * 2f;
                float a1 = (float)(i + 1) / sides * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, baseY, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, baseY, Mathf.Sin(a1) * radius);
                int f0 = md.Add(p0, bottomColor * 0.85f);
                int f1 = md.Add(p1, bottomColor * 0.85f);
                md.Tri(funnelCenter, f0, f1);
            }
        }

        private static void AddDisc(MeshData md, Vector3 center, float radius, int sides, Color color, bool faceDown)
        {
            int c = md.Add(center, color);
            int first = md.Vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2f;
                md.Add(center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius), color * 0.9f);
            }

            for (int i = 0; i < sides; i++)
            {
                int a = first + i;
                int b = first + ((i + 1) % sides);
                // (c, a, b) winds clockwise seen from above, so its normal
                // points down and it is visible from underneath. The old
                // order was inverted, which left the cap facing up and
                // therefore invisible from below.
                if (faceDown) md.Tri(c, a, b);
                else md.Tri(c, b, a);
            }
        }

        private static void UpgradeChoppablePrefab(Mesh pineMesh, Material material)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(TreePrefabPath);
            if (root == null) return;

            Transform visual = root.transform.Find("LowPolyVisual");
            if (visual == null)
            {
                GameObject go = new GameObject("LowPolyVisual");
                go.transform.SetParent(root.transform, false);
                visual = go.transform;
            }

            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one;

            MeshFilter filter = visual.GetComponent<MeshFilter>();
            if (filter == null) filter = visual.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = pineMesh;

            MeshRenderer renderer = visual.GetComponent<MeshRenderer>();
            if (renderer == null) renderer = visual.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;

            // Remove every old visual child (the previous POLYGON pine card
            // meshes and their scene overrides). Only LowPolyVisual should remain.
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = root.transform.GetChild(i);
                if (child == visual) continue;
                Object.DestroyImmediate(child.gameObject);
            }
            for (int i = visual.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(visual.GetChild(i).gameObject);
            }

            CapsuleCollider capsule = root.GetComponent<CapsuleCollider>();
            if (capsule == null) capsule = root.AddComponent<CapsuleCollider>();
            capsule.isTrigger = false;
            capsule.radius = 0.45f;
            capsule.height = 13.6f;
            capsule.center = new Vector3(0f, 6.8f, 0f);

            ChoppableTree choppable = root.GetComponent<ChoppableTree>();
            if (choppable != null)
            {
                SerializedObject so = new SerializedObject(choppable);
                SerializedProperty treeHeight = so.FindProperty("treeHeight");
                if (treeHeight != null) treeHeight.floatValue = 13.5f;
                SerializedProperty logYield = so.FindProperty("logYield");
                if (logYield != null) logYield.intValue = 3;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, TreePrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void UpgradeSceneForest(TreeAssets assets)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            bool changed = false;

            foreach (MultiMeshForestChunk chunk in Object.FindObjectsByType<MultiMeshForestChunk>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (chunk == null) continue;
                if (chunk.name.IndexOf("spore", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                SerializedObject so = new SerializedObject(chunk);
                SerializedProperty nearPine = so.FindProperty("lodConfig.nearPineMesh");
                SerializedProperty nearPineMat = so.FindProperty("lodConfig.nearPineMaterial");
                if (nearPine == null || nearPineMat == null) continue;

                nearPine.objectReferenceValue = assets.PineNear;
                nearPineMat.objectReferenceValue = assets.Material;

                SerializedProperty nearSpruce = so.FindProperty("lodConfig.nearSpruceMesh");
                SerializedProperty nearSpruceMat = so.FindProperty("lodConfig.nearSpruceMaterial");
                if (nearSpruce != null) nearSpruce.objectReferenceValue = assets.SpruceNear;
                if (nearSpruceMat != null) nearSpruceMat.objectReferenceValue = assets.Material;

                SerializedProperty farPine = so.FindProperty("lodConfig.farPineMesh");
                SerializedProperty farPineMat = so.FindProperty("lodConfig.farPineMaterial");
                if (farPine != null) farPine.objectReferenceValue = assets.PineFar;
                if (farPineMat != null) farPineMat.objectReferenceValue = assets.Material;

                SerializedProperty farSpruce = so.FindProperty("lodConfig.farSpruceMesh");
                SerializedProperty farSpruceMat = so.FindProperty("lodConfig.farSpruceMaterial");
                if (farSpruce != null) farSpruce.objectReferenceValue = assets.SpruceFar;
                if (farSpruceMat != null) farSpruceMat.objectReferenceValue = assets.Material;

                SetFloat(so, "lodConfig.nearPineScale", 1.0f);
                SetFloat(so, "lodConfig.farPineScale", 1.0f);
                SetFloat(so, "lodConfig.nearSpruceScale", 1.0f);
                SetFloat(so, "lodConfig.farSpruceScale", 1.0f);
                SetFloat(so, "lodConfig.nearDistance", 120.0f);
                SetFloat(so, "lodConfig.nearHysteresis", 10.0f);

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(chunk);
                changed = true;
            }

            // Scene instances of the choppable tree can carry stale overrides
            // (additional SM_PineTall nested meshes) from earlier builder runs.
            // Clean those too, otherwise the old low canopy still renders on
            // top of the new high-canopy mesh.
            foreach (ChoppableTree tree in Object.FindObjectsByType<ChoppableTree>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tree == null) continue;

                // Scene instances may also have extra nested prefab roots
                // (SM_PineTall) added directly under the tree. Drop everything
                // except our own LowPolyVisual child.
                for (int i = tree.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = tree.transform.GetChild(i);
                    if (child.name == "LowPolyVisual") continue;
                    Object.DestroyImmediate(child.gameObject);
                }

                Transform visual = tree.transform.Find("LowPolyVisual");
                if (visual == null)
                {
                    GameObject go = new GameObject("LowPolyVisual");
                    go.transform.SetParent(tree.transform, false);
                    visual = go.transform;
                }

                for (int i = visual.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(visual.GetChild(i).gameObject);
                }

                visual.localPosition = Vector3.zero;
                visual.localRotation = Quaternion.identity;
                visual.localScale = Vector3.one;

                MeshFilter filter = visual.GetComponent<MeshFilter>();
                if (filter == null) filter = visual.gameObject.AddComponent<MeshFilter>();
                filter.sharedMesh = assets.PineNear;

                MeshRenderer renderer = visual.GetComponent<MeshRenderer>();
                if (renderer == null) renderer = visual.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = assets.Material;
                renderer.enabled = true;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;

                CapsuleCollider capsule = tree.GetComponent<CapsuleCollider>();
                if (capsule != null)
                {
                    capsule.radius = 0.45f;
                    capsule.height = 13.6f;
                    capsule.center = new Vector3(0f, 6.8f, 0f);
                }

                SerializedObject treeSo = new SerializedObject(tree);
                SerializedProperty treeHeight = treeSo.FindProperty("treeHeight");
                if (treeHeight != null) treeHeight.floatValue = 13.5f;
                treeSo.ApplyModifiedPropertiesWithoutUndo();

                EditorUtility.SetDirty(tree);
                changed = true;
            }

            MultiMeshForestManager manager = Object.FindFirstObjectByType<MultiMeshForestManager>();
            if (manager != null)
            {
                SerializedObject so = new SerializedObject(manager);
                SerializedProperty mesh = so.FindProperty("treeMesh");
                SerializedProperty mat = so.FindProperty("treeMaterial");
                if (mesh != null) mesh.objectReferenceValue = assets.PineNear;
                if (mat != null) mat.objectReferenceValue = assets.Material;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(manager);
                changed = true;
            }

            if (changed && scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        private static void SetFloat(SerializedObject so, string path, float value)
        {
            SerializedProperty prop = so.FindProperty(path);
            if (prop != null) prop.floatValue = value;
        }
    }
}
