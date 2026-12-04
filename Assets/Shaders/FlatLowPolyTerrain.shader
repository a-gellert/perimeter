Shader "Custom/FlatLowPolyTerrain"
{
    Properties
    {
        _GrassColor ("Grass Color", Color) = (0.28, 0.42, 0.22, 1)
        _RockColor ("Rock Color / Steep", Color) = (0.35, 0.33, 0.30, 1)
        _CliffColor ("Cliff / High Rock", Color) = (0.22, 0.20, 0.18, 1)
        _SlopeThreshold ("Slope Steepness Threshold", Range(0.1, 0.95)) = 0.65
        _SlopeBlend ("Slope Blend Smoothness", Range(0.01, 0.5)) = 0.1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.05
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fogFactor   : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _GrassColor;
                half4 _RockColor;
                half4 _CliffColor;
                float _SlopeThreshold;
                float _SlopeBlend;
                half _Smoothness;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Geometric flat face normal computed purely from screen derivatives
                float3 dX = ddx(input.positionWS);
                float3 dY = ddy(input.positionWS);
                float3 flatNormalWS = normalize(cross(dY, dX));

                // Triplanar slope blend based on face normal verticality
                float upFactor = saturate(flatNormalWS.y);
                float slope = 1.0 - upFactor;

                // Color based on slope (flat ground = grass, steep slope = rock/cliff)
                float t = smoothstep(_SlopeThreshold - _SlopeBlend, _SlopeThreshold + _SlopeBlend, slope);
                half3 baseAlbedo = lerp(_GrassColor.rgb, _RockColor.rgb, t);

                // Slight variation for very steep cliffs
                float tCliff = smoothstep(_SlopeThreshold + 0.15, 1.0, slope);
                baseAlbedo = lerp(baseAlbedo, _CliffColor.rgb, tCliff * 0.7);

                // Lighting calculation
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half NdotL = saturate(dot(flatNormalWS, mainLight.direction));
                half3 directLight = mainLight.color * (NdotL * mainLight.shadowAttenuation);
                
                half3 ambientLight = SampleSH(flatNormalWS);
                half3 finalColor = baseAlbedo * (directLight + ambientLight);

                finalColor = MixFog(finalColor, input.fogFactor);
                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings vertShadow(ShadowAttributes input)
            {
                ShadowVaryings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _MainLightPosition.xyz));
                return output;
            }

            half4 fragShadow(ShadowVaryings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
