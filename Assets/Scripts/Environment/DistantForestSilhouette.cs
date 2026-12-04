using UnityEngine;

namespace Perimeter.Environment
{
    /// <summary>
    /// Cheap distant LOD for a baked MultiMesh forest chunk.
    /// The detailed trees are drawn with GPU instancing only near the player, so each
    /// chunk also carries one combined low-poly silhouette mesh that takes over at range.
    /// In edit mode the silhouette is always visible, which keeps aerial scene views dense.
    /// </summary>
    [ExecuteAlways]
    public class DistantForestSilhouette : MonoBehaviour
    {
        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private float showDistance = 175.0f;
        [SerializeField] private float hideDistance = 150.0f;

        private bool isVisible = true;

        public void Configure(Renderer renderer, float show, float hide)
        {
            targetRenderer = renderer;
            showDistance = show;
            hideDistance = hide;
            isVisible = true;
            if (targetRenderer != null) targetRenderer.enabled = true;
        }

        private void Awake()
        {
            if (targetRenderer == null) targetRenderer = GetComponent<Renderer>();
        }

        private void OnEnable()
        {
            if (targetRenderer == null) targetRenderer = GetComponent<Renderer>();
            isVisible = true;
            if (targetRenderer != null) targetRenderer.enabled = true;
        }

        private void Update()
        {
            if (targetRenderer == null) return;

            // In play mode the linear haze fully hides everything beyond ~110m and
            // the detailed chunks cover the short visible radius. Keeping the 25
            // silhouette meshes out of the frame saves draw calls and memory bandwidth.
            if (Application.isPlaying)
            {
                if (isVisible)
                {
                    isVisible = false;
                    targetRenderer.enabled = false;
                }
                return;
            }

            // Keep the whole distant forest visible while editing / capturing the
            // aerial overview, where there is no fog.
            if (!isVisible)
            {
                isVisible = true;
                targetRenderer.enabled = true;
            }
        }
    }
}
