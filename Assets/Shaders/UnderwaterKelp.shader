// Low-poly river kelp. Double-sided tapered blades that sway with the current.
Shader "Custom/UnderwaterKelp"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _SwayStrength ("Sway", Float) = 0.45
        _SwaySpeed ("Sway Speed", Float) = 1.0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _SwayStrength;
                float _SwaySpeed;
                half _Smoothness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4 color       : COLOR;
                half fogFactor    : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);

                // uv.y is 0 at the root and 1 at the tip, so the sway grows
                // quadratically towards the top of every blade.
                float sway = saturate(IN.uv.y);
                float wave = _Time.y * _SwaySpeed + positionWS.x * 0.35f + positionWS.z * 0.5f;
                positionWS.x += sin(wave) * sway * sway * _SwayStrength;
                positionWS.z += cos(wave * 0.73f) * sway * sway * _SwayStrength * 0.6f;

                OUT.positionWS = positionWS;
                OUT.positionCS = TransformWorldToHClip(positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                if (facing < 0.0) N = -N;

                Light mainLight = GetMainLight();
                float ndl = saturate(dot(N, mainLight.direction));

                half3 color = IN.color.rgb * _Color.rgb;
                color *= 0.55f + 0.55f * ndl;
                color += IN.color.rgb * 0.10f;
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Unlit"
}
