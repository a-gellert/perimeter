// Screen-space cloud shadows for URP.
// Reconstructs world position from the camera depth texture and multiplies the
// scene colour by a drifting, tileable cloud mask. Injected as a renderer
// feature only while clouds actually cover the sky, so clear weather costs
// nothing at all.
Shader "Hidden/Perimeter/CloudShadows"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "CloudShadows"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D_X(_BlitTexture);
            TEXTURE2D(_CloudNoiseTex);
            SAMPLER(sampler_CloudNoiseTex);

            float4 _CloudShadowOffset;
            float _CloudCoverage;
            float _CloudShadowStrength;
            float _CloudShadowScale;

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.uv);

                float rawDepth = SampleSceneDepth(input.uv);

                // Leave sky pixels untouched.
            #if UNITY_REVERSED_Z
                if (rawDepth <= 0.000001) return scene;
            #else
                if (rawDepth >= 0.999999) return scene;
            #endif

                float3 positionWS = ComputeWorldSpacePosition(input.uv, rawDepth, UNITY_MATRIX_I_VP);

                float2 uv = positionWS.xz * _CloudShadowScale + _CloudShadowOffset.xy;
                float n1 = SAMPLE_TEXTURE2D(_CloudNoiseTex, sampler_CloudNoiseTex, uv).r;
                float n2 = SAMPLE_TEXTURE2D(_CloudNoiseTex, sampler_CloudNoiseTex, uv * 2.13 + _CloudShadowOffset.zw).r;

                float n = n1 * 0.68 + n2 * 0.32;

                // Clouds start appearing when the noise crosses the coverage threshold.
                float threshold = 1.0 - _CloudCoverage;
                float mask = saturate((n - threshold) / max(0.05, 0.35 * _CloudCoverage));
                mask = mask * mask * (3.0 - 2.0 * mask);

                float darken = 1.0 - mask * _CloudShadowStrength;
                scene.rgb *= darken;

                return scene;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
