using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Perimeter.Editor
{
    /// <summary>
    /// Low-poly first-person bow, crossbow and fishing rod built from known
    /// geometry. The strings are deliberately NOT baked into these meshes:
    /// the runtime LineRenderers draw them, so the tips always match and the
    /// draw/reload animation stays clean.
    /// </summary>
    public static class ProceduralWeaponModels
    {
        public sealed class Assets
        {
            public Mesh Bow;
            public Mesh Crossbow;
            public Mesh FishingRod;
            public Material Material;
        }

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

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
            {
                int i0 = Add(a, color);
                int i1 = Add(b, color);
                int i2 = Add(c, color);
                int i3 = Add(d, color);
                Tri(i0, i1, i2);
                Tri(i0, i2, i3);

                // Double sided, but with its own vertices: sharing vertices
                // between opposite windings makes RecalculateNormals average
                // them to zero and the viewmodel renders black.
                int j0 = Add(a, color);
                int j1 = Add(b, color);
                int j2 = Add(c, color);
                int j3 = Add(d, color);
                Tri(j0, j2, j1);
                Tri(j0, j3, j2);
            }
        }

        private static readonly Color Wood = new Color(0.40f, 0.26f, 0.14f);
        private static readonly Color WoodDark = new Color(0.24f, 0.14f, 0.07f);
        private static readonly Color WoodLight = new Color(0.53f, 0.35f, 0.18f);
        private static readonly Color Metal = new Color(0.30f, 0.32f, 0.35f);
        private static readonly Color MetalDark = new Color(0.17f, 0.18f, 0.20f);
        private static readonly Color Cork = new Color(0.30f, 0.20f, 0.12f);

        private const string BowPath = "Assets/Art/Models/Props/proc_bow.asset";
        private const string CrossbowPath = "Assets/Art/Models/Props/proc_crossbow.asset";
        private const string FishingRodPath = "Assets/Art/Models/Props/proc_fishing_rod.asset";
        private const string MaterialPath = "Assets/Art/Materials/M_ProceduralWeapon.mat";

        public static Assets EnsureAssets()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                Shader shader = Shader.Find("Custom/VertexColorLit");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
                material = new Material(shader) { name = "M_ProceduralWeapon" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.SetColor("_Color", Color.white);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.16f);
            material.SetFloat("_Metallic", 0.05f);
            EditorUtility.SetDirty(material);

            var assets = new Assets
            {
                Material = material,
                Bow = BuildBow(),
                Crossbow = BuildCrossbow(),
                FishingRod = BuildFishingRod()
            };

            AssetDatabase.SaveAssets();
            return assets;
        }

        private static Mesh BuildBow()
        {
            var md = new MeshData();

            // Riser / grip. The grip sits forward of the string (toward the
            // target), so the string is on the archer's side when held.
            AddBox(md, new Vector3(0f, 0f, -0.01f), new Vector3(0.045f, 0.22f, 0.065f), WoodDark);
            AddBox(md, new Vector3(0f, 0f, -0.03f), new Vector3(0.05f, 0.10f, 0.05f), Wood);

            // Upper and lower limbs, curving back toward the string at the tips.
            Vector3[] upper =
            {
                new Vector3(0f, 0.08f, 0.00f),
                new Vector3(0f, 0.17f, -0.01f),
                new Vector3(0f, 0.28f, -0.035f),
                new Vector3(0f, 0.39f, -0.075f),
                new Vector3(0f, 0.48f, -0.125f),
                new Vector3(0f, 0.55f, -0.17f),
                new Vector3(0f, 0.57f, -0.19f)
            };
            float[] widths = { 0.055f, 0.050f, 0.044f, 0.037f, 0.029f, 0.021f, 0.012f };
            float[] thickness = { 0.042f, 0.039f, 0.035f, 0.030f, 0.024f, 0.017f, 0.010f };
            AddTube(md, upper, widths, thickness, Vector3.right, Wood, WoodLight);

            Vector3[] lower = new Vector3[upper.Length];
            for (int i = 0; i < upper.Length; i++)
            {
                lower[i] = new Vector3(upper[i].x, -upper[i].y, upper[i].z);
            }
            AddTube(md, lower, widths, thickness, Vector3.right, Wood, WoodLight);

            // Tip nocks and an arrow rest.
            AddBox(md, new Vector3(0f, 0.575f, -0.195f), new Vector3(0.025f, 0.03f, 0.025f), Metal);
            AddBox(md, new Vector3(0f, -0.575f, -0.195f), new Vector3(0.025f, 0.03f, 0.025f), Metal);
            AddBox(md, new Vector3(0.035f, 0.035f, -0.02f), new Vector3(0.045f, 0.018f, 0.035f), MetalDark);

            return SaveMesh(BowPath, "proc_bow", md);
        }

        private static Mesh BuildCrossbow()
        {
            var md = new MeshData();

            // Stock, butt, grip and top rail.
            AddBox(md, new Vector3(0f, -0.005f, 0.01f), new Vector3(0.078f, 0.085f, 0.82f), Wood);
            AddBox(md, new Vector3(0f, -0.025f, -0.41f), new Vector3(0.095f, 0.125f, 0.14f), WoodDark);
            AddBox(md, new Vector3(0f, -0.105f, 0.015f), new Vector3(0.065f, 0.18f, 0.085f), WoodDark);
            AddBox(md, new Vector3(0f, 0.055f, 0.00f), new Vector3(0.040f, 0.025f, 0.78f), MetalDark);
            AddBox(md, new Vector3(0f, 0.085f, 0.30f), new Vector3(0.055f, 0.03f, 0.16f), Metal);
            AddBox(md, new Vector3(0f, 0.078f, 0.41f), new Vector3(0.115f, 0.045f, 0.08f), WoodDark);

            // Limb assembly at the front.
            Vector3[] rightLimb =
            {
                new Vector3(0.03f, 0.025f, 0.39f),
                new Vector3(0.16f, 0.025f, 0.40f),
                new Vector3(0.29f, 0.025f, 0.42f),
                new Vector3(0.40f, 0.025f, 0.45f),
                new Vector3(0.48f, 0.025f, 0.475f)
            };
            float[] limbWidths = { 0.055f, 0.048f, 0.039f, 0.028f, 0.016f };
            float[] limbThickness = { 0.040f, 0.035f, 0.028f, 0.020f, 0.011f };
            AddTube(md, rightLimb, limbWidths, limbThickness, Vector3.up, Wood, WoodLight);

            Vector3[] leftLimb = new Vector3[rightLimb.Length];
            for (int i = 0; i < rightLimb.Length; i++)
            {
                leftLimb[i] = new Vector3(-rightLimb[i].x, rightLimb[i].y, rightLimb[i].z);
            }
            AddTube(md, leftLimb, limbWidths, limbThickness, Vector3.up, Wood, WoodLight);

            AddBox(md, new Vector3(0f, 0.025f, 0.405f), new Vector3(0.16f, 0.075f, 0.095f), WoodDark);
            AddBox(md, new Vector3(0.485f, 0.025f, 0.48f), new Vector3(0.03f, 0.03f, 0.03f), Metal);
            AddBox(md, new Vector3(-0.485f, 0.025f, 0.48f), new Vector3(0.03f, 0.03f, 0.03f), Metal);

            // Trigger guard.
            AddBox(md, new Vector3(0f, -0.055f, 0.07f), new Vector3(0.05f, 0.035f, 0.11f), MetalDark);

            return SaveMesh(CrossbowPath, "proc_crossbow", md);
        }

        private static Mesh BuildFishingRod()
        {
            var md = new MeshData();

            // Cork grip and reel.
            Vector3[] grip =
            {
                new Vector3(0f, 0.0f, -0.02f),
                new Vector3(0f, 0.0f, 0.04f),
                new Vector3(0f, 0.0f, 0.10f),
                new Vector3(0f, 0.0f, 0.18f),
                new Vector3(0f, 0.01f, 0.28f)
            };
            float[] gripWidths = { 0.060f, 0.060f, 0.056f, 0.052f, 0.045f };
            float[] gripThickness = { 0.060f, 0.060f, 0.056f, 0.052f, 0.045f };
            AddTube(md, grip, gripWidths, gripThickness, Vector3.right, Cork, Cork);

            AddBox(md, new Vector3(0.065f, -0.025f, 0.16f), new Vector3(0.05f, 0.105f, 0.11f), MetalDark);
            AddBox(md, new Vector3(0.095f, -0.01f, 0.16f), new Vector3(0.02f, 0.055f, 0.06f), Metal);

            // Tapered rod blank, curving very slightly upward.
            Vector3[] blank =
            {
                new Vector3(0f, 0.01f, 0.28f),
                new Vector3(0f, 0.02f, 0.55f),
                new Vector3(0f, 0.035f, 0.85f),
                new Vector3(0f, 0.055f, 1.15f),
                new Vector3(0f, 0.075f, 1.45f),
                new Vector3(0f, 0.095f, 1.75f),
                new Vector3(0f, 0.11f, 2.00f),
                new Vector3(0f, 0.12f, 2.10f)
            };
            float[] blankWidths = { 0.022f, 0.019f, 0.016f, 0.013f, 0.010f, 0.007f, 0.0045f, 0.002f };
            float[] blankThickness = { 0.022f, 0.019f, 0.016f, 0.013f, 0.010f, 0.007f, 0.0045f, 0.002f };
            AddTube(md, blank, blankWidths, blankThickness, Vector3.right, WoodLight, Wood);

            AddBox(md, new Vector3(0f, 0.12f, 2.105f), new Vector3(0.012f, 0.012f, 0.02f), Metal);

            return SaveMesh(FishingRodPath, "proc_fishing_rod", md);
        }

        private static void AddBox(MeshData md, Vector3 center, Vector3 size, Color color)
        {
            Vector3 h = size * 0.5f;
            Vector3 p000 = center + new Vector3(-h.x, -h.y, -h.z);
            Vector3 p100 = center + new Vector3(h.x, -h.y, -h.z);
            Vector3 p110 = center + new Vector3(h.x, h.y, -h.z);
            Vector3 p010 = center + new Vector3(-h.x, h.y, -h.z);
            Vector3 p001 = center + new Vector3(-h.x, -h.y, h.z);
            Vector3 p101 = center + new Vector3(h.x, -h.y, h.z);
            Vector3 p111 = center + new Vector3(h.x, h.y, h.z);
            Vector3 p011 = center + new Vector3(-h.x, h.y, h.z);

            md.Quad(p000, p100, p110, p010, color);
            md.Quad(p001, p011, p111, p101, color);
            md.Quad(p000, p001, p101, p100, color);
            md.Quad(p010, p110, p111, p011, color);
            md.Quad(p000, p010, p011, p001, color);
            md.Quad(p100, p101, p111, p110, color);
        }

        private static void AddTube(MeshData md, Vector3[] points, float[] widths, float[] thicknesses,
            Vector3 sideHint, Color startColor, Color endColor)
        {
            if (points == null || points.Length < 2) return;
            int rings = points.Length;
            int start = md.Vertices.Count;

            for (int i = 0; i < rings; i++)
            {
                Vector3 tangent;
                if (i == 0) tangent = (points[1] - points[0]).normalized;
                else if (i == rings - 1) tangent = (points[rings - 1] - points[rings - 2]).normalized;
                else tangent = (points[i + 1] - points[i - 1]).normalized;

                Vector3 side = sideHint - tangent * Vector3.Dot(sideHint, tangent);
                if (side.sqrMagnitude < 0.0001f)
                {
                    side = Vector3.Cross(tangent, Vector3.up);
                    if (side.sqrMagnitude < 0.0001f) side = Vector3.Cross(tangent, Vector3.right);
                }
                side.Normalize();
                Vector3 normal = Vector3.Cross(tangent, side).normalized;

                float w = widths[Mathf.Min(i, widths.Length - 1)] * 0.5f;
                float t = thicknesses[Mathf.Min(i, thicknesses.Length - 1)] * 0.5f;
                Vector3 p = points[i];
                Color c = Color.Lerp(startColor, endColor, (float)i / (rings - 1));

                md.Add(p + side * w + normal * t, c);
                md.Add(p - side * w + normal * t, c);
                md.Add(p - side * w - normal * t, c);
                md.Add(p + side * w - normal * t, c);
            }

            for (int i = 0; i < rings - 1; i++)
            {
                int a = start + i * 4;
                int b = start + (i + 1) * 4;
                AddQuad(md, a, a + 1, b + 1, b);
                AddQuad(md, a + 1, a + 2, b + 2, b + 1);
                AddQuad(md, a + 2, a + 3, b + 3, b + 2);
                AddQuad(md, a + 3, a, b, b + 3);
            }

            // Caps.
            AddQuad(md, start, start + 3, start + 2, start + 1);
            int e = start + (rings - 1) * 4;
            AddQuad(md, e, e + 1, e + 2, e + 3);
        }

        private static void AddQuad(MeshData md, int a, int b, int c, int d)
        {
            Color color = md.Colors[a];
            Vector3 pa = md.Vertices[a];
            Vector3 pb = md.Vertices[b];
            Vector3 pc = md.Vertices[c];
            Vector3 pd = md.Vertices[d];
            md.Quad(pa, pb, pc, pd, color);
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
    }
}
