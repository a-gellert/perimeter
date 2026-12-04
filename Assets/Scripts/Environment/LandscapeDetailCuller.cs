using UnityEngine;

namespace Perimeter.Environment
{
    /// <summary>
    /// Distance-culls the decorative meadow meshes (flowers and bushes).
    ///
    /// The landscape builder merges thousands of tiny flowers into ~200 m tiles.
    /// A tile is one draw call and can hold up to 40k triangles, so without a
    /// distance limit the flowers were one of the most expensive things on screen
    /// (and they were also rendered twice by the SSAO depth prepass).
    ///
    /// This component disables those renderers beyond a short distance. It also
    /// forces bushes to stop casting shadows, which removes another full shadow
    /// pass for geometry that is too small to read at that distance.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class LandscapeDetailCuller : MonoBehaviour
    {
        [Header("Distances (metres)")]
        [SerializeField] private float flowersDistance = 130.0f;
        [SerializeField] private float bushesDistance = 85.0f;
        [Tooltip("Extra distance a renderer must travel past the limit before it is hidden again.")]
        [SerializeField] private float hysteresis = 12.0f;

        [Header("Update")]
        [Tooltip("Checks per second are cheap, but there is no need to do it every frame.")]
        [SerializeField] private float refreshInterval = 0.2f;

        private Renderer[] flowers;
        private Bounds[] flowerBounds;
        private bool[] flowerVisible;

        private Renderer[] bushes;
        private Bounds[] bushBounds;
        private bool[] bushVisible;

        private Camera targetCamera;
        private float timer;

        private void Awake()
        {
            CacheRenderers();
        }

        private void OnEnable()
        {
            if (flowers == null) CacheRenderers();
            Refresh(true);
        }

        private void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;

            timer = Mathf.Max(0.05f, refreshInterval);
            Refresh(false);
        }

        private void CacheRenderers()
        {
            MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);

            int flowerCount = 0;
            int bushCount = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                string name = renderers[i].gameObject.name;
                if (name.StartsWith("MeadowFlowers")) flowerCount++;
                else if (name.StartsWith("MeadowBushes")) bushCount++;
            }

            flowers = new Renderer[flowerCount];
            flowerBounds = new Bounds[flowerCount];
            flowerVisible = new bool[flowerCount];

            bushes = new Renderer[bushCount];
            bushBounds = new Bounds[bushCount];
            bushVisible = new bool[bushCount];

            int f = 0;
            int b = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer renderer = renderers[i];
                string name = renderer.gameObject.name;

                if (name.StartsWith("MeadowFlowers"))
                {
                    flowers[f] = renderer;
                    flowerBounds[f] = renderer.bounds;
                    flowerVisible[f] = renderer.enabled;
                    f++;
                }
                else if (name.StartsWith("MeadowBushes"))
                {
                    // Bushes are small ground clutter; shadow casting is not worth
                    // the extra shadow-map geometry.
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                    bushes[b] = renderer;
                    bushBounds[b] = renderer.bounds;
                    bushVisible[b] = renderer.enabled;
                    b++;
                }
            }
        }

        private void Refresh(bool force)
        {
            if (flowers == null || bushes == null) return;

            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null) return;

            Vector3 cameraPosition = targetCamera.transform.position;

            CullGroup(flowers, flowerBounds, flowerVisible, cameraPosition, flowersDistance, force);
            CullGroup(bushes, bushBounds, bushVisible, cameraPosition, bushesDistance, force);
        }

        private void CullGroup(Renderer[] renderers, Bounds[] bounds, bool[] visible,
            Vector3 cameraPosition, float distance, bool force)
        {
            float showSqr = distance * distance;
            float hideSqr = (distance + hysteresis) * (distance + hysteresis);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;

                float sqrDistance = bounds[i].SqrDistance(cameraPosition);
                bool shouldShow = visible[i] ? sqrDistance <= hideSqr : sqrDistance <= showSqr;

                if (force || shouldShow != visible[i])
                {
                    visible[i] = shouldShow;
                    renderers[i].enabled = shouldShow;
                }
            }
        }
    }
}
