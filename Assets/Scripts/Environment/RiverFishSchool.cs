using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Perimeter.Environment
{
    /// <summary>
    /// Spawns little schools of low-poly fish along the river at runtime. The fish
    /// are built procedurally (body + animated tail) so the river feels alive
    /// without shipping extra model assets.
    /// </summary>
    public class RiverFishSchool : MonoBehaviour
    {
        [SerializeField] private int schoolCount = 14;
        [SerializeField] private int fishPerSchool = 6;
        [SerializeField] private float minSpawnDepth = 0.9f;
        [SerializeField] private float maxSpawnDepth = 3.6f;
        [SerializeField] private Vector2 riverXRange = new Vector2(-380f, 380f);
        private static readonly float[] Hotspots = { 20f, 255f, -95f, 345f, 95f, -250f };

        private static Mesh bodyMesh;
        private static Mesh tailMesh;
        private static Material fishMaterial;

        private static readonly List<Vector3> SchoolCenters = new List<Vector3>();

        /// <summary>
        /// Nearest visible school centre. Used by the fishing rod so casting near
        /// a school actually improves the bite.
        /// </summary>
        public static bool TryGetNearestSchool(Vector3 worldPos, float maxDistance, out Vector3 center)
        {
            center = Vector3.zero;
            float bestSqr = maxDistance * maxDistance;
            bool found = false;

            for (int i = 0; i < SchoolCenters.Count; i++)
            {
                Vector3 candidate = SchoolCenters[i];
                float sqr = (candidate - worldPos).sqrMagnitude;
                if (sqr > bestSqr) continue;
                bestSqr = sqr;
                center = candidate;
                found = true;
            }

            return found;
        }

        private void Start()
        {
            SchoolCenters.Clear();
            var water = RiverWaterVolume.Instance;
            if (water == null)
            {
                enabled = false;
                return;
            }

            var playerObject = GameObject.FindGameObjectWithTag("Player");
            Transform player = playerObject != null ? playerObject.transform : null;
            fishMaterial = BuildFishMaterial();

            for (int s = 0; s < schoolCount; s++)
            {
                float x = s < Hotspots.Length
                    ? Hotspots[s] + Random.Range(-14f, 14f)
                    : Random.Range(riverXRange.x, riverXRange.y);
                if (!water.GetRiverSpan(x, out float zLow, out float zHigh)) continue;

                float centerZ = (zLow + zHigh) * 0.5f;
                float half = (zHigh - zLow) * 0.5f;
                float z = centerZ + Random.Range(-half * 0.5f, half * 0.5f);
                float depth = Random.Range(minSpawnDepth, maxSpawnDepth);
                Vector3 schoolCenter = new Vector3(x, water.WaterLevel - depth, z);
                SchoolCenters.Add(schoolCenter);

                for (int i = 0; i < fishPerSchool; i++)
                {
                    Vector3 spawn = schoolCenter + new Vector3(
                        Random.Range(-2.5f, 2.5f), Random.Range(-0.5f, 0.5f), Random.Range(-2.5f, 2.5f));
                    CreateFish(spawn, schoolCenter, player, water, Random.Range(1.1f, 1.7f));
                }
            }
        }

        private void CreateFish(Vector3 position, Vector3 schoolCenter, Transform player,
            RiverWaterVolume water, float scale)
        {
            var fish = new GameObject("RiverFish");
            fish.transform.SetParent(transform, true);
            fish.transform.position = position;
            fish.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            fish.transform.localScale = Vector3.one * scale;

            var bodyFilter = fish.AddComponent<MeshFilter>();
            bodyFilter.sharedMesh = GetBodyMesh();
            var bodyRenderer = fish.AddComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = fishMaterial;
            bodyRenderer.shadowCastingMode = ShadowCastingMode.Off;
            bodyRenderer.receiveShadows = false;

            var tail = new GameObject("Tail");
            tail.transform.SetParent(fish.transform, false);
            tail.transform.localPosition = new Vector3(0f, 0f, -0.20f);
            var tailFilter = tail.AddComponent<MeshFilter>();
            tailFilter.sharedMesh = GetTailMesh();
            var tailRenderer = tail.AddComponent<MeshRenderer>();
            tailRenderer.sharedMaterial = fishMaterial;
            tailRenderer.shadowCastingMode = ShadowCastingMode.Off;
            tailRenderer.receiveShadows = false;

            var behaviour = fish.AddComponent<RiverFish>();
            behaviour.Initialize(player, tail.transform, schoolCenter, water.WaterLevel,
                water.WaterLevel - maxSpawnDepth - 1.0f, scale);
        }

        private static Material BuildFishMaterial()
        {
            Shader shader = Shader.Find("Custom/VertexColorLit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(shader) { name = "RuntimeFish" };
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Smoothness", 0.55f);
            mat.SetFloat("_Metallic", 0.05f);
            mat.SetColor("_EmissionColor", new Color(0.04f, 0.09f, 0.09f, 1f));
            return mat;
        }

        private static Mesh GetBodyMesh()
        {
            if (bodyMesh != null) return bodyMesh;

            Color back = new Color(0.18f, 0.35f, 0.40f).linear;
            Color side = new Color(0.50f, 0.70f, 0.72f).linear;
            Color belly = new Color(0.78f, 0.86f, 0.82f).linear;

            var verts = new List<Vector3>
            {
                new Vector3(0f, 0.02f, 0.32f),    // 0 nose
                new Vector3(0f, 0.02f, -0.22f),   // 1 tail base
                new Vector3(0f, 0.14f, 0.02f),    // 2 top
                new Vector3(0f, -0.11f, 0.02f),   // 3 bottom
                new Vector3(-0.075f, 0.01f, 0.02f), // 4 left
                new Vector3(0.075f, 0.01f, 0.02f)   // 5 right
            };
            var colors = new List<Color>
            {
                side, side, back, belly, side, side
            };
            var tris = new List<int>
            {
                0, 5, 2,  0, 2, 4,  0, 4, 3,  0, 3, 5,
                1, 2, 5,  1, 4, 2,  1, 3, 4,  1, 5, 3
            };

            bodyMesh = new Mesh { name = "RiverFishBody" };
            bodyMesh.SetVertices(verts);
            bodyMesh.SetColors(colors);
            bodyMesh.SetTriangles(tris, 0);
            bodyMesh.RecalculateNormals();
            bodyMesh.RecalculateBounds();
            return bodyMesh;
        }

        private static Mesh GetTailMesh()
        {
            if (tailMesh != null) return tailMesh;

            Color fin = new Color(0.38f, 0.55f, 0.54f).linear;
            Color finTip = new Color(0.58f, 0.72f, 0.66f).linear;

            Vector3 root = new Vector3(0f, 0f, 0.02f);
            Vector3 top = new Vector3(0f, 0.19f, -0.22f);
            Vector3 bottom = new Vector3(0f, -0.19f, -0.22f);

            var verts = new List<Vector3>
            {
                root, top, bottom,
                root, bottom, top
            };
            var colors = new List<Color>
            {
                fin, finTip, finTip,
                fin, finTip, finTip
            };
            var tris = new List<int> { 0, 1, 2, 3, 4, 5 };

            tailMesh = new Mesh { name = "RiverFishTail" };
            tailMesh.SetVertices(verts);
            tailMesh.SetColors(colors);
            tailMesh.SetTriangles(tris, 0);
            tailMesh.RecalculateNormals();
            tailMesh.RecalculateBounds();
            return tailMesh;
        }
    }
}
