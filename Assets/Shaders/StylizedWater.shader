// Stylised low-poly water for the Perimeter river.
// Flat, slightly animated surface with a fresnel tint and painted foam edge.
Shader "Custom/StylizedWater"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.22, 0.52, 0.55, 0.78)
        _DeepColor ("Deep Color", Color) = (0.08, 0.28, 0.42, 0.92)
        _FoamColor ("Foam Color", Color) = (0.86, 0.94, 0.92, 0.95)
        _WaveScale ("Wave Scale", Float) = 1.0
        _WaveSpeed ("Wave Speed", Float) = 0.8
        _WaveHeight ("Wave Height", Float) = 0.055
        _Smoothness ("Smoothness", Range(0, 1)) = 0.8
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
        }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half4  color      : COLOR;
                half   fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _WaveScale;
                float _WaveSpeed;
                float _WaveHeight;
                half _Smoothness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                positionWS.y += sin(positionWS.x * 0.11 * _WaveScale + t) * _WaveHeight;
                positionWS.y += sin(positionWS.z * 0.17 * _WaveScale - t * 1.3) * _WaveHeight * 0.7;

                VertexPositionInputs posInputs = GetVertexPositionInputs(TransformWorldToObject(positionWS));
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float3 N = normalize(IN.normalWS);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - IN.positionWS);
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.0);

                half3 water = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(fresnel * 0.9 + 0.15));
                water = lerp(water, IN.color.rgb, 0.35);

                // Painted foam along the ribbon edges (UV.x goes 0..1 across the river).
                float edge = saturate(abs(IN.uv.x * 2.0 - 1.0));
                float wobble = 0.5 + 0.5 * sin(IN.positionWS.x * 0.45 + _Time.y * 1.7);
                float foam = smoothstep(0.80, 0.985, edge) * (0.55 + 0.45 * wobble);

                half3 color = water;

                // Flat stylised lighting: no shadow sampling or specular bands.
                Light mainLight = GetMainLight();
                float NdotL = saturate(dot(N, mainLight.direction));
                color *= 0.86 + 0.14 * mainLight.color * NdotL;

                color = lerp(color, _FoamColor.rgb, foam * 0.75);
                color = MixFog(color, IN.fogFactor);

                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Unlit"
}
