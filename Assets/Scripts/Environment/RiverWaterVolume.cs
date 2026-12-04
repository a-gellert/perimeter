using System.Collections.Generic;
using UnityEngine;

namespace Perimeter.Environment
{
    /// <summary>
    /// Runtime query helper for the generated river. The water surface is flat
    /// (WaterLevel) and the generated ribbon follows the curved channel, so the
    /// component bakes a per-X span of the mesh at Awake. Gameplay systems use it
    /// to detect swimming, dive depth, fish bounds and the underwater camera.
    /// </summary>
    public class RiverWaterVolume : MonoBehaviour
    {
        [SerializeField] private float waterLevel = 1.35f;
        [SerializeField] private MeshFilter waterMesh;

        private float[] xs;
        private float[] zMin;
        private float[] zMax;

        private static RiverWaterVolume instance;

        /// <summary>
        /// Cached volume. The getter also repairs the reference after a domain
        /// reload or a late scene activation, so fishing, swimming and fish
        /// schools never end up permanently disabled with a null instance.
        /// </summary>
        public static RiverWaterVolume Instance
        {
            get
            {
                if (instance == null)
                {
                    RiverWaterVolume[] volumes = FindObjectsByType<RiverWaterVolume>(
                        FindObjectsInactive.Include, FindObjectsSortMode.None);

                    for (int i = 0; i < volumes.Length; i++)
                    {
                        if (volumes[i] == null) continue;
                        volumes[i].EnsureReady();
                        if (instance != null) break;
                    }
                }

                return instance;
            }
        }

        public float WaterLevel => waterLevel;

        /// <summary>Called by the landscape builder so the baked data matches the generated mesh.</summary>
        public void Configure(float level, MeshFilter mesh)
        {
            waterLevel = level;
            waterMesh = mesh;
            RebuildSamples();
        }

        private void Awake()
        {
            instance = this;
            RebuildSamples();
        }

        private void OnEnable()
        {
            instance = this;
            if (xs == null || xs.Length == 0) RebuildSamples();
        }

        private void EnsureReady()
        {
            if (xs == null || xs.Length == 0) RebuildSamples();
            if (xs != null && xs.Length > 0) instance = this;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void RebuildSamples()
        {
            var mf = waterMesh != null ? waterMesh : GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;

            Vector3[] verts = mf.sharedMesh.vertices;
            Transform tr = mf.transform;
            var ranges = new Dictionary<int, Vector2>();
            var keys = new List<int>(512);

            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 w = tr.TransformPoint(verts[i]);
                int key = Mathf.RoundToInt(w.x * 50.0f);
                if (ranges.TryGetValue(key, out Vector2 range))
                {
                    if (w.z < range.x) range.x = w.z;
                    if (w.z > range.y) range.y = w.z;
                    ranges[key] = range;
                }
                else
                {
                    ranges[key] = new Vector2(w.z, w.z);
                    keys.Add(key);
                }
            }

            keys.Sort();
            xs = new float[keys.Count];
            zMin = new float[keys.Count];
            zMax = new float[keys.Count];
            for (int i = 0; i < keys.Count; i++)
            {
                xs[i] = keys[i] / 50.0f;
                Vector2 range = ranges[keys[i]];
                zMin[i] = range.x;
                zMax[i] = range.y;
            }
        }

        private bool FindX(float x, out int index, out float t)
        {
            index = -1;
            t = 0f;
            if (xs == null || xs.Length == 0) return false;
            if (x <= xs[0]) { index = 0; return true; }
            if (x >= xs[xs.Length - 1]) { index = xs.Length - 1; return true; }

            int lo = 0;
            int hi = xs.Length - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (xs[mid] <= x) lo = mid; else hi = mid;
            }
            index = lo;
            t = Mathf.InverseLerp(xs[lo], xs[hi], x);
            return true;
        }

        private void SpanAt(float x, out float lo, out float hi)
        {
            lo = hi = 0f;
            if (!FindX(x, out int i, out float t)) return;
            if (i >= xs.Length - 1)
            {
                lo = zMin[i];
                hi = zMax[i];
                return;
            }
            lo = Mathf.Lerp(zMin[i], zMin[i + 1], t);
            hi = Mathf.Lerp(zMax[i], zMax[i + 1], t);
        }

        /// <summary>Returns the river Z span at the given world X.</summary>
        public bool GetRiverSpan(float x, out float zLow, out float zHigh)
        {
            SpanAt(x, out zLow, out zHigh);
            return zHigh > zLow;
        }

        /// <summary>True when the world position lies over (and inside) the water ribbon.</summary>
        public bool TryGetSurface(Vector3 worldPos, out float surfaceY)
        {
            surfaceY = waterLevel;
            SpanAt(worldPos.x, out float lo, out float hi);
            return worldPos.z >= lo && worldPos.z <= hi;
        }

        public bool IsUnderwater(Vector3 worldPos)
        {
            return TryGetSurface(worldPos, out float surfaceY) && worldPos.y < surfaceY;
        }

        public float GetDepth(Vector3 worldPos)
        {
            return TryGetSurface(worldPos, out float surfaceY) ? Mathf.Max(0f, surfaceY - worldPos.y) : 0f;
        }
    }
}
