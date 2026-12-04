using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Perimeter.Editor
{
    /// <summary>
    /// Small Scene View painting tool for overland trails.
    ///
    /// Click points on the ground in the Scene View, press "Finish Trail", and the
    /// tool generates a lightweight ribbon that follows the terrain mesh and uses
    /// the same vertex-coloured material as the main roads. Definitions are stored
    /// in a JSON file next to this script, so trails survive editor restarts and
    /// can be rebuilt at any time without touching the generated landscape.
    /// </summary>
    public class PerimeterTrailPainter : EditorWindow
    {
        private const string TrailFile = "Assets/Scripts/Editor/PerimeterTrails.json";
        private const string TrailMeshFolder = "Assets/Art/Models/Landscape/Trails";
        private const string RoadMaterialPath = "Assets/Art/Materials/M_LandscapeRoads.mat";

        [Serializable]
        private class TrailDefinition
        {
            public string name = "Trail";
            public float width = 2.2f;
            public List<Vector3> points = new List<Vector3>();
        }

        [Serializable]
        private class TrailSet
        {
            public List<TrailDefinition> trails = new List<TrailDefinition>();
        }

        private TrailSet trailSet = new TrailSet();
        private readonly List<Vector3> currentPoints = new List<Vector3>();
        private string trailName = "Trail";
        private float trailWidth = 2.2f;
        private bool drawing;
        private Vector2 scroll;

        [MenuItem("Perimeter/Trails/Trail Painter", false, 20)]
        public static void Open()
        {
            PerimeterTrailPainter window = GetWindow<PerimeterTrailPainter>("Trail Painter");
            window.minSize = new Vector2(330f, 320f);
            window.Show();
        }

        private void OnEnable()
        {
            Load();
            SceneView.duringSceneGui += OnSceneGUI;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Trail Painter", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Turn on Draw, then left-click the ground in the Scene View. Esc stops drawing.",
                MessageType.Info);

            trailName = EditorGUILayout.TextField("Trail name", trailName);
            trailWidth = EditorGUILayout.Slider("Width (m)", trailWidth, 0.8f, 8.0f);

            bool newDrawing = GUILayout.Toggle(drawing, drawing ? "Drawing (click to stop)" : "Draw on terrain",
                "Button", GUILayout.Height(26f));
            if (newDrawing != drawing)
            {
                drawing = newDrawing;
                SceneView.RepaintAll();
            }

            EditorGUILayout.LabelField("Current points", currentPoints.Count.ToString());

            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.enabled = currentPoints.Count > 0;
                if (GUILayout.Button("Undo point"))
                {
                    currentPoints.RemoveAt(currentPoints.Count - 1);
                    SceneView.RepaintAll();
                }

                GUI.enabled = currentPoints.Count >= 2;
                if (GUILayout.Button("Finish trail"))
                {
                    FinishCurrentTrail();
                }

                GUI.enabled = true;
                if (GUILayout.Button("Clear current"))
                {
                    currentPoints.Clear();
                    SceneView.RepaintAll();
                }
            }

            GUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Rebuild all trails"))
                {
                    RebuildAllTrails();
                }

                if (GUILayout.Button("Delete saved trails"))
                {
                    if (EditorUtility.DisplayDialog("Delete trails",
                            "Remove all saved trail definitions and generated meshes?", "Delete", "Cancel"))
                    {
                        for (int i = 0; i < trailSet.trails.Count; i++)
                        {
                            DeleteTrailMesh(trailSet.trails[i].name);
                        }

                        trailSet.trails.Clear();
                        Save();
                        RebuildAllTrails();
                    }
                }
            }

            GUILayout.Space(8f);
            EditorGUILayout.LabelField("Saved trails", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int i = 0; i < trailSet.trails.Count; i++)
            {
                TrailDefinition trail = trailSet.trails[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(trail.name + "   (" + trail.points.Count + " pts, " + trail.width.ToString("0.0") + " m)");
                    if (GUILayout.Button("Select", GUILayout.Width(60f)))
                    {
                        SelectTrail(trail.name);
                    }

                    if (GUILayout.Button("X", GUILayout.Width(24f)))
                    {
                        DeleteTrailMesh(trail.name);
                        trailSet.trails.RemoveAt(i);
                        Save();
                        RebuildAllTrails();
                        break;
                    }
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (drawing)
            {
                // While painting, keep Scene View clicks from selecting objects.
                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));

                Event e = Event.current;
                if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
                {
                    if (TryGetGroundPoint(e.mousePosition, out Vector3 point))
                    {
                        currentPoints.Add(point);
                        e.Use();
                        Repaint();
                        SceneView.RepaintAll();
                    }
                }
                else if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
                {
                    drawing = false;
                    e.Use();
                    Repaint();
                    SceneView.RepaintAll();
                }
            }

            DrawPreview();
        }

        private void DrawPreview()
        {
            if (currentPoints.Count == 0) return;

            Handles.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            for (int i = 0; i < currentPoints.Count; i++)
            {
                Handles.SphereHandleCap(0, currentPoints[i] + Vector3.up * 0.15f,
                    Quaternion.identity, 0.45f, EventType.Repaint);
                if (i > 0) Handles.DrawLine(currentPoints[i - 1] + Vector3.up * 0.15f,
                    currentPoints[i] + Vector3.up * 0.15f);
            }
        }

        private void FinishCurrentTrail()
        {
            if (currentPoints.Count < 2) return;

            TrailDefinition trail = new TrailDefinition
            {
                name = MakeUniqueName(trailName),
                width = Mathf.Max(0.8f, trailWidth),
                points = new List<Vector3>(currentPoints)
            };

            trailSet.trails.Add(trail);
            currentPoints.Clear();
            Save();
            BuildTrail(trail);
            MarkSceneDirty();

            trailName = "Trail " + (trailSet.trails.Count + 1);
            SceneView.RepaintAll();
            Repaint();
        }

        private void RebuildAllTrails()
        {
            Transform trailsRoot = GetOrCreateTrailsRoot();
            for (int i = trailsRoot.childCount - 1; i >= 0; i--)
            {
                DestroyImmediate(trailsRoot.GetChild(i).gameObject);
            }

            for (int i = 0; i < trailSet.trails.Count; i++)
            {
                BuildTrail(trailSet.trails[i]);
            }

            MarkSceneDirty();
        }

        private void BuildTrail(TrailDefinition trail)
        {
            if (trail == null || trail.points.Count < 2) return;

            List<Vector3> curve = BuildCurve(trail.points, 2.2f);
            if (curve.Count < 2) return;

            // Re-sample the terrain at every curve point so the ribbon follows
            // hills and dips instead of cutting through them.
            for (int i = 0; i < curve.Count; i++)
            {
                Vector3 point = curve[i];
                SampleGroundHeight(ref point);
                curve[i] = point;
            }

            SmoothHeights(curve);
            Mesh mesh = BuildRibbonMesh(trail, curve);
            string assetPath = TrailMeshFolder + "/" + Sanitize(trail.name) + ".asset";

            EnsureFolder(TrailMeshFolder);
            if (AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }

            AssetDatabase.CreateAsset(mesh, assetPath);

            Transform root = GetOrCreateTrailsRoot();
            Transform existing = root.Find(trail.name);
            if (existing != null) DestroyImmediate(existing.gameObject);

            GameObject go = new GameObject(trail.name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(RoadMaterialPath);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;

            Undo.RegisterCreatedObjectUndo(go, "Build Trail");
            AssetDatabase.SaveAssets();
        }

        private Mesh BuildRibbonMesh(TrailDefinition trail, List<Vector3> curve)
        {
            float halfWidth = Mathf.Max(0.4f, trail.width * 0.5f);
            Color edge = new Color(0.40f, 0.34f, 0.24f);
            Color center = new Color(0.62f, 0.53f, 0.38f);
            Color side = new Color(0.31f, 0.27f, 0.20f);

            List<Vector3> vertices = new List<Vector3>(curve.Count * 6);
            List<Color> colors = new List<Color>(curve.Count * 6);
            List<int> triangles = new List<int>((curve.Count - 1) * 18);

            int previousRow = -1;
            for (int i = 0; i < curve.Count; i++)
            {
                Vector3 point = curve[i];
                Vector3 forward = i == 0
                    ? curve[1] - curve[0]
                    : i == curve.Count - 1
                        ? curve[i] - curve[i - 1]
                        : curve[i + 1] - curve[i - 1];
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
                forward.Normalize();

                Vector3 right = new Vector3(-forward.z, 0f, forward.x);
                float y = point.y + 0.06f;
                float skirtY = y - 0.55f;

                int row = vertices.Count;
                AddVertex(vertices, colors, point + right * -halfWidth, y, edge);
                AddVertex(vertices, colors, point + right * (-halfWidth * 0.62f), y, center);
                AddVertex(vertices, colors, point + right * (halfWidth * 0.62f), y, center);
                AddVertex(vertices, colors, point + right * halfWidth, y, edge);
                AddVertex(vertices, colors, point + right * -halfWidth, skirtY, side);
                AddVertex(vertices, colors, point + right * halfWidth, skirtY, side);

                if (previousRow >= 0)
                {
                    AddQuad(triangles, previousRow + 0, previousRow + 1, row + 1, row + 0);
                    AddQuad(triangles, previousRow + 1, previousRow + 2, row + 2, row + 1);
                    AddQuad(triangles, previousRow + 2, previousRow + 3, row + 3, row + 2);
                    AddQuad(triangles, previousRow + 0, previousRow + 4, row + 4, row + 0);
                    AddQuad(triangles, previousRow + 3, row + 3, row + 5, previousRow + 5);
                }

                previousRow = row;
            }

            Mesh mesh = new Mesh { name = Sanitize(trail.name) + "_trail" };
            if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);

            Color32[] packed = new Color32[colors.Count];
            for (int i = 0; i < colors.Count; i++) packed[i] = colors[i].linear;
            mesh.SetColors(packed);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddVertex(List<Vector3> vertices, List<Color> colors, Vector3 position, float y, Color color)
        {
            vertices.Add(new Vector3(position.x, y, position.z));
            colors.Add(color);
        }

        private static void AddQuad(List<int> triangles, int a, int b, int c, int d)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(d);
        }

        private static List<Vector3> BuildCurve(List<Vector3> control, float spacing)
        {
            List<Vector3> result = new List<Vector3>();
            if (control == null || control.Count == 0) return result;
            if (control.Count == 1)
            {
                result.Add(control[0]);
                return result;
            }

            for (int i = 0; i < control.Count - 1; i++)
            {
                Vector3 p0 = i == 0 ? control[0] : control[i - 1];
                Vector3 p1 = control[i];
                Vector3 p2 = control[i + 1];
                Vector3 p3 = i + 2 < control.Count ? control[i + 2] : control[control.Count - 1];

                float distance = Vector3.Distance(p1, p2);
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

        private static Vector3 CatmullRomPoint(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                2f * p1 +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private static void SmoothHeights(List<Vector3> curve)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 1; i < curve.Count - 1; i++)
                {
                    Vector3 p = curve[i];
                    p.y = (curve[i - 1].y + p.y * 2f + curve[i + 1].y) * 0.25f;
                    curve[i] = p;
                }
            }
        }

        private static bool TryGetGroundPoint(Vector2 screenPosition, out Vector3 point)
        {
            point = Vector3.zero;
            Ray ray = HandleUtility.GUIPointToWorldRay(screenPosition);
            int mask = LayerMask.GetMask("Ground");
            if (mask == 0) mask = Physics.DefaultRaycastLayers;

            if (Physics.Raycast(ray, out RaycastHit hit, 2000f, mask, QueryTriggerInteraction.Ignore))
            {
                point = hit.point;
                return true;
            }

            return false;
        }

        private static void SampleGroundHeight(ref Vector3 point)
        {
            int mask = LayerMask.GetMask("Ground");
            if (mask == 0) mask = Physics.DefaultRaycastLayers;

            Ray ray = new Ray(new Vector3(point.x, 400f, point.z), Vector3.down);
            if (Physics.Raycast(ray, out RaycastHit hit, 800f, mask, QueryTriggerInteraction.Ignore))
            {
                point.y = hit.point.y;
            }
        }

        private Transform GetOrCreateTrailsRoot()
        {
            GameObject landscape = GameObject.Find("Landscape");
            if (landscape == null) landscape = new GameObject("Landscape");
            Transform root = landscape.transform.Find("Trails");
            if (root == null)
            {
                GameObject go = new GameObject("Trails");
                go.transform.SetParent(landscape.transform, false);
                root = go.transform;
            }

            return root;
        }

        private void SelectTrail(string trailNameToSelect)
        {
            GameObject landscape = GameObject.Find("Landscape");
            if (landscape == null) return;
            Transform root = landscape.transform.Find("Trails");
            if (root == null) return;
            Transform trail = root.Find(trailNameToSelect);
            if (trail == null) return;

            Selection.activeGameObject = trail.gameObject;
            SceneView.lastActiveSceneView?.FrameSelected();
        }

        private void DeleteTrailMesh(string trailNameToDelete)
        {
            string path = TrailMeshFolder + "/" + Sanitize(trailNameToDelete) + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        }

        private string MakeUniqueName(string requested)
        {
            string baseName = string.IsNullOrEmpty(requested) ? "Trail" : requested.Trim();
            string candidate = baseName;
            int suffix = 2;
            while (trailSet.trails.Exists(t => t.name == candidate))
            {
                candidate = baseName + " " + suffix;
                suffix++;
            }

            return candidate;
        }

        private static string Sanitize(string value)
        {
            if (string.IsNullOrEmpty(value)) return "Trail";
            char[] invalid = Path.GetInvalidFileNameChars();
            for (int i = 0; i < invalid.Length; i++) value = value.Replace(invalid[i], '_');
            return value.Replace(' ', '_');
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;

            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            string name = Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private void Load()
        {
            trailSet = new TrailSet();
            if (!File.Exists(TrailFile)) return;

            try
            {
                string json = File.ReadAllText(TrailFile);
                if (!string.IsNullOrEmpty(json)) trailSet = JsonUtility.FromJson<TrailSet>(json) ?? new TrailSet();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[TrailPainter] Could not load trails: " + e.Message);
            }
        }

        private void Save()
        {
            try
            {
                File.WriteAllText(TrailFile, JsonUtility.ToJson(trailSet, true));
                AssetDatabase.ImportAsset(TrailFile);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[TrailPainter] Could not save trails: " + e.Message);
            }
        }

        private static void MarkSceneDirty()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}
