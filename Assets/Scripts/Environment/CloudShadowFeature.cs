using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Perimeter.Environment
{
    /// <summary>
    /// Multiplies the opaque scene colour by a drifting world-space cloud mask.
    ///
    /// The pass is only enqueued while WeatherManager reports a non-zero cloud
    /// shadow strength, so clear skies and night-time cost nothing. The mask is
    /// sampled from one small tiling texture (two lookups) and the world position
    /// is reconstructed from the camera depth texture that URP already produces.
    /// </summary>
    public class CloudShadowFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader cloudShadowShader;

        private Material material;
        private CloudShadowPass pass;

        private static readonly int ShadowStrengthId = Shader.PropertyToID("_CloudShadowStrength");

        public override void Create()
        {
            Shader shader = cloudShadowShader != null
                ? cloudShadowShader
                : Shader.Find("Hidden/Perimeter/CloudShadows");

            if (shader == null)
            {
                material = null;
                pass = null;
                return;
            }

            material = CoreUtils.CreateEngineMaterial(shader);
            pass = new CloudShadowPass(material)
            {
                renderPassEvent = RenderPassEvent.AfterRenderingOpaques
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (material == null || pass == null) return;
            if (renderingData.cameraData.cameraType == CameraType.Preview ||
                renderingData.cameraData.cameraType == CameraType.Reflection) return;

            // Fully skipped while there are no clouds to cast shadows.
            if (Shader.GetGlobalFloat(ShadowStrengthId) < 0.01f) return;

            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            if (material != null)
            {
                CoreUtils.Destroy(material);
                material = null;
            }
        }

        private class CloudShadowPass : ScriptableRenderPass
        {
            private readonly Material material;

            private class PassData
            {
                public TextureHandle source;
                public Material material;
            }

            public CloudShadowPass(Material material)
            {
                this.material = material;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
                if (resourceData.isActiveTargetBackBuffer) return;

                TextureHandle source = resourceData.activeColorTexture;
                TextureHandle depth = resourceData.cameraDepthTexture;
                if (!depth.IsValid()) return;

                TextureHandle destination = renderGraph.CreateTexture(source, "CloudShadowColor", false);

                using (IRasterRenderGraphBuilder builder =
                       renderGraph.AddRasterRenderPass<PassData>("Cloud Shadows", out PassData passData))
                {
                    passData.source = source;
                    passData.material = material;

                    builder.UseTexture(source, AccessFlags.Read);
                    builder.UseTexture(depth, AccessFlags.Read);
                    builder.SetRenderAttachment(destination, 0);
                    builder.AllowPassCulling(false);

                    builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                    {
                        Blitter.BlitTexture(context.cmd, data.source,
                            new Vector4(1f, 1f, 0f, 0f), data.material, 0);
                    });
                }

                resourceData.cameraColor = destination;
            }
        }
    }
}
