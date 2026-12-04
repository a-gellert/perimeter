using UnityEngine;

namespace Perimeter.Environment
{
    /// <summary>
    /// Near/far instancing assets for one forest chunk. The near tier uses the
    /// POLYGON (Synty-style) LOD0 pine/spruce meshes, the far tier their LOD1
    /// meshes. Spore chunks reuse the same structure with a dead tree body and
    /// an extra instanced amber-cluster mesh from Blender.
    /// </summary>
    [System.Serializable]
    public class ForestChunkLodConfig
    {
        [Header("Near LOD (detailed POLY trees)")]
        public Mesh nearPineMesh;
        public Material nearPineMaterial;
        public float nearPineScale = 1.0f;

        public Mesh nearSpruceMesh;
        public Material nearSpruceMaterial;
        public float nearSpruceScale = 1.0f;

        [Tooltip("Extra instanced mesh drawn on near trees (e.g. amber spore clusters).")]
        public Mesh nearExtraMesh;
        public Material nearExtraMaterial;
        public float nearExtraScale = 1.0f;

        [Header("Far LOD (POLY LOD1 trees)")]
        public Mesh farPineMesh;
        public Material farPineMaterial;
        public float farPineScale = 1.0f;

        public Mesh farSpruceMesh;
        public Material farSpruceMaterial;
        public float farSpruceScale = 1.0f;

        [Header("Multi-Submesh Foliage (Cedar Valley)")]
        public Material nearFoliageMaterial;
        public Material farFoliageMaterial;

        [Header("Switch")]
        public float nearDistance = 120.0f;
        [Tooltip("Distance band around nearDistance where a tree keeps its current LOD. Stops flicker at the boundary.")]
        public float nearHysteresis = 10.0f;
    }
}
