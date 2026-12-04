// Stylised low-poly river water for the Perimeter landscape.
// The river mesh stores its depth to the riverbed in UV.y (0 at the shoreline,
// 1 in the deepest part of the channel). That drives the shallow/deep colour
// ramp, the shoreline foam band and the transparency, so the water meets the
// banks cleanly without relying on the depth texture.
Shader "Scripts For Unity/Stylized Water"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.13, 0.52, 0.52, 0.55)
        _DeepColor ("Deep Color", Color) = (0.03, 0.19, 0.31, 0.97)
        _HorizonColor ("Sky Reflection Color", Color) = (0.46, 0.68, 0.76, 1)
        _FoamColor ("Foam Color", Color) = (0.93, 0.97, 0.95, 1)
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 3.5
        _WaveHeight ("Wave Height", Range(0, 1)) = 0.06
        _WaveFrequency ("Wave Frequency", Range(0.1, 5)) = 1.2
        _WaveSpeed ("Wave Speed", Range(0, 5)) = 1.0
        _FoamScale ("Foam Scale", Range(0.1, 10)) = 2.5
        _FoamAmount ("Foam Amount", Range(0, 1)) = 0.18
        _GlintStrength ("Sun Glint", Range(0, 4)) = 0.5
        [Toggle(_SHORE_FOAM)] _ShoreFoam ("Shore Foam", Float) = 1
        _ShoreDistance ("Shore Foam Distance", Range(0.05, 4)) = 1.2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _SHORE_FOAM
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _HorizonColor;
                half4 _FoamColor;
                float _FresnelPower;
                float _WaveHeight;
                float _WaveFrequency;
                float _WaveSpeed;
                float _FoamScale;
                float _FoamAmount;
                float _GlintStrength;
                float _ShoreFoam;
                float _ShoreDistance;
            CBUFFER_END

            float SfuHash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float SfuValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);
                float n000 = SfuHash13(i);
                float n100 = SfuHash13(i + float3(1, 0, 0));
                float n010 = SfuHash13(i + float3(0, 1, 0));
                float n110 = SfuHash13(i + float3(1, 1, 0));
                float n001 = SfuHash13(i + float3(0, 0, 1));
                float n101 = SfuHash13(i + float3(1, 0, 1));
                float n011 = SfuHash13(i + float3(0, 1, 1));
                float n111 = SfuHash13(i + float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y),
                            lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y), u.z);
            }

            // Two octaves are plenty for the painted foam shapes.
            float SfuFractalNoise(float3 p)
            {
                float n = SfuValueNoise(p) * 0.65;
                n += SfuValueNoise(p * 2.03) * 0.35;
                return n;
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float wave        : TEXCOORD3;
                float fogFactor   : TEXCOORD4;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);

                // Two crossed sine waves and their slopes.
                float t = _Time.y * _WaveSpeed;
                float ax = positionWS.x * _WaveFrequency + t;
                float az = positionWS.z * _WaveFrequency * 0.8 + t * 0.9;
                float wave = sin(ax) * cos(az);
                float slopeX = cos(ax) * cos(az) * _WaveFrequency * _WaveHeight;
                float slopeZ = -sin(ax) * sin(az) * _WaveFrequency * 0.8 * _WaveHeight;
                positionWS.y += wave * _WaveHeight;

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = normalize(float3(-slopeX, 1.0, -slopeZ));
                output.uv = input.uv;
                output.wave = wave;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float2 p = input.positionWS.xz;
                float t = _Time.y;

                // Fine animated ripples bend the surfacing normal so the fresnel
                // and the sun glint travel across the river.
                float2 d1 = normalize(float2(0.85, 0.35));
                float2 d2 = normalize(float2(-0.45, 0.9));
                float2 d3 = normalize(float2(0.25, -1.0));
                float2 ripple = d1 * cos(dot(p, d1) * 1.30 + t * 1.6) * 0.055
                              + d2 * cos(dot(p, d2) * 2.10 - t * 2.1) * 0.034
                              + d3 * cos(dot(p, d3) * 3.60 + t * 2.7) * 0.018;
                normalWS = normalize(float3(normalWS.x - ripple.x, normalWS.y, normalWS.z - ripple.y));

                // uv.y = 0 at the bank, 1 mid-channel. The mesh is about 6m deep
                // at its deepest, so scale back to metres for the foam band.
                float depth01 = saturate(input.uv.y);
                float depthM = depth01 * 6.0;
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _FresnelPower);

                half3 water = lerp(_ShallowColor.rgb, _DeepColor.rgb, smoothstep(0.03, 0.80, depth01));
                water = lerp(water, _HorizonColor.rgb, fresnel * 0.55);

                // Seen from below the surface reads as a bright Snell's-window
                // ceiling instead of a dark sheet.
                float underside = saturate(-dot(normalWS, viewDirWS));
                water = lerp(water, _HorizonColor.rgb * 1.25 + 0.05, underside * 0.35);

                float noise = SfuFractalNoise(float3(p * _FoamScale + float2(t * 0.10, t * 0.06), t * 0.08));

                // Broken shoreline foam band: a thin bright lip right at the
                // waterline plus a sparse, noise-broken wash further out.
                float shoreMask = 1.0 - saturate(depthM / max(_ShoreDistance, 0.01));
                float shoreFoam = smoothstep(0.04, 0.42, shoreMask * (0.75 + 0.5 * noise));
                shoreFoam *= 0.55 + 0.45 * saturate(sin(p.x * 0.9 + p.y * 0.7 + t * 2.0) * 0.5 + 0.5);
                float lip = 1.0 - smoothstep(0.0, 0.28, depthM);
                shoreFoam = saturate(shoreFoam + lip * 0.55);

                // A few drifting crest patches.
                float crest = saturate(input.wave * 0.5 + 0.5);
                float crestMask = noise * lerp(0.72, 1.12, crest);
                float crestFoam = smoothstep(1.02 - _FoamAmount, 1.06 - _FoamAmount, crestMask) * 0.65;

                float foam = saturate(shoreFoam + crestFoam);

                // Flat stylised lighting plus a sun glint.
                Light mainLight = GetMainLight();
                half3 color = water * (0.90 + 0.10 * mainLight.color);
                color = lerp(color, _FoamColor.rgb, foam);

                float3 halfDirWS = normalize(mainLight.direction + viewDirWS);
                float glint = pow(saturate(dot(normalWS, halfDirWS)), 96.0) * _GlintStrength;
                color += glint * mainLight.color;

                color = MixFog(color, input.fogFactor);

                float alpha = lerp(_ShallowColor.a, _DeepColor.a, smoothstep(0.0, 0.70, depth01));
                alpha = saturate(alpha + foam * 0.35 + glint);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
