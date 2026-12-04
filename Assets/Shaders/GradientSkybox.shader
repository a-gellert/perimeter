// Soft three-band skybox with a drifting procedural cloud layer.
// Cloud coverage, tint and lightning flash are driven by WeatherManager through
// global shader properties, so the skybox material itself never changes.
Shader "Custom/GradientSkybox"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.38, 0.66, 0.86, 1)
        _HorizonColor ("Horizon", Color) = (0.78, 0.90, 0.94, 1)
        _GroundColor ("Below Horizon", Color) = (0.44, 0.52, 0.44, 1)
        _Exponent ("Horizon Softness", Range(0.2, 8)) = 1.6
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _ZenithColor;
            half4 _HorizonColor;
            half4 _GroundColor;
            half _Exponent;

            // Global weather uniforms (set by WeatherManager).
            sampler2D _CloudNoiseTex;
            half _WeatherCoverage;
            half4 _WeatherCloudOffset;
            half3 _WeatherCloudLit;
            half3 _WeatherCloudDark;
            half3 _WeatherSkyTint;
            half _WeatherFlash;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.direction = v.vertex.xyz;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.direction);
                float h = dir.y;

                float up = pow(saturate(h), 0.55);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, saturate(up * _Exponent));

                float down = pow(saturate(-h), 0.45);
                half3 ground = lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(down * _Exponent));
                half3 color = h >= 0.0 ? sky : ground;

                // Gentle warm band right at the horizon.
                float band = saturate(1.0 - abs(h) * 9.0);
                color = lerp(color, _HorizonColor.rgb, band * 0.18);

                // --- Cloud layer -------------------------------------------------
                half cloudAmount = 0.0;
                half3 cloudColor = 0.0;

                if (h > 0.0 && _WeatherCoverage > 0.001)
                {
                    // Project the view direction onto a flat cloud deck.
                    float2 uv = dir.xz / max(h, 0.055) * 0.42;
                    float n1 = tex2D(_CloudNoiseTex, uv + _WeatherCloudOffset.xy).r;
                    float n2 = tex2D(_CloudNoiseTex, uv * 2.37 + _WeatherCloudOffset.zw + 0.31).r;

                    float n = n1 * 0.66 + n2 * 0.34;
                    float threshold = 1.0 - _WeatherCoverage;
                    float mask = saturate((n - threshold) / max(0.06, 0.34 * _WeatherCoverage));
                    mask = mask * mask * (3.0 - 2.0 * mask);

                    // Fade the stretched projection near the horizon.
                    mask *= smoothstep(0.02, 0.30, h);

                    // Slightly lighter tops, darker bases.
                    half lit = saturate(n * 1.55);
                    cloudColor = lerp(_WeatherCloudDark, _WeatherCloudLit, lit);
                    cloudAmount = mask * saturate(_WeatherCoverage * 1.25);
                }

                color = lerp(color, cloudColor, cloudAmount);

                // Overcast skies grey out even the parts without clouds.
                color = lerp(color, color * _WeatherSkyTint, saturate(_WeatherCoverage * 0.85));

                // Lightning lights the whole sky, strongest inside the clouds.
                half flash = saturate(_WeatherFlash);
                half3 flashColor = lerp(half3(0.10, 0.13, 0.20), half3(0.90, 0.95, 1.0), cloudAmount);
                color += flashColor * flash * 0.55;

                return half4(color, 1.0);
            }
            ENDCG
        }
    }

    FallBack Off
}
