using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Perimeter.Environment
{
    /// <summary>
    /// Collects far-LOD tree instances from every forest chunk and draws them
    /// in a few large instanced batches instead of one batch per chunk.
    /// Near-LOD trees stay per-chunk so their tighter culling is preserved.
    /// </summary>
    public static class MultiMeshForestFarBatch
    {
        private sealed class Group
        {
            public Mesh Mesh;
            public Material Material;
            public Material FoliageMaterial;
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>(2048);
        }

        private const int MaxInstancesPerDraw = 1023;
        private static readonly List<Group> Groups = new List<Group>(4);
        private static readonly Matrix4x4[] Buffer = new Matrix4x4[MaxInstancesPerDraw];
        private static int _frame = -1;

        public static void Submit(Mesh mesh, Material material, Material foliageMaterial, Matrix4x4[] matrices, int count)
        {
            if (mesh == null || material == null || matrices == null || count <= 0) return;

            int frame = Time.frameCount;
            if (_frame != frame)
            {
                _frame = frame;
                for (int i = 0; i < Groups.Count; i++) Groups[i].Matrices.Clear();
            }

            Group group = null;
            for (int i = 0; i < Groups.Count; i++)
            {
                var g = Groups[i];
                if (g.Mesh == mesh && g.Material == material && g.FoliageMaterial == foliageMaterial)
                {
                    group = g;
                    break;
                }
            }

            if (group == null)
            {
                group = new Group
                {
                    Mesh = mesh,
                    Material = material,
                    FoliageMaterial = foliageMaterial
                };
                Groups.Add(group);
            }

            for (int i = 0; i < count; i++) group.Matrices.Add(matrices[i]);
        }

        public static void Flush()
        {
            if (_frame != Time.frameCount) return;

            for (int i = 0; i < Groups.Count; i++)
            {
                var group = Groups[i];
                int total = group.Matrices.Count;
                if (total == 0) continue;

                for (int start = 0; start < total; start += MaxInstancesPerDraw)
                {
                    int count = Mathf.Min(MaxInstancesPerDraw, total - start);
                    for (int n = 0; n < count; n++) Buffer[n] = group.Matrices[start + n];

                    Graphics.DrawMeshInstanced(
                        group.Mesh,
                        0,
                        group.Material,
                        Buffer,
                        count,
                        null,
                        ShadowCastingMode.Off,
                        true
                    );

                    if (group.Mesh.subMeshCount > 1 && group.FoliageMaterial != null)
                    {
                        Graphics.DrawMeshInstanced(
                            group.Mesh,
                            1,
                            group.FoliageMaterial,
                            Buffer,
                            count,
                            null,
                            ShadowCastingMode.Off,
                            true
                        );
                    }
                }
            }

            for (int i = 0; i < Groups.Count; i++) Groups[i].Matrices.Clear();
            _frame = -1;
        }
    }
}
