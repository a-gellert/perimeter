using UnityEngine;
using Perimeter.Core;

namespace Perimeter.Environment
{
    /// <summary>
    /// Dynamically modifies sunlight, shadows, and spore fog based on day/night phase.
    /// Ported directly from Godot's TaigaLighting.
    /// </summary>
    public class TaigaLighting : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Light sunLight;

        [Header("Sun Colors")]
        [SerializeField] private Color daySunColor = new Color(1.0f, 0.88f, 0.72f);
        [SerializeField] private Color nightSunColor = new Color(0.46f, 0.56f, 0.72f);
        [SerializeField] private Color sunsetSunColor = new Color(1.0f, 0.62f, 0.34f);

        [Header("Fog Colors")]
        [SerializeField] private Color dayFogColor = new Color(0.56f, 0.60f, 0.58f);
        [SerializeField] private Color nightFogColor = new Color(0.040f, 0.055f, 0.075f); // Crisp dark moonlit slate mist
        [SerializeField] private float fogDensity = 0.0005f;

        [Header("Visibility Haze")]
        [Tooltip("Linear haze fades the world out between these distances.")]
        [SerializeField] private bool useLinearHaze = true;
        [SerializeField] private float hazeStart = 60.0f;
        [SerializeField] private float hazeEnd = 300.0f;

        // Weather modifiers, written by WeatherManager and applied in UpdateLighting
        // so that day/night and weather never fight over the same RenderSettings.
        private float weatherLightMultiplier = 1f;
        private Color weatherLightTint = Color.white;
        private float weatherAmbientMultiplier = 1f;
        private Color weatherFogTint = Color.white;
        private float weatherFogBlend;
        private float weatherFogDistanceMultiplier = 1f;
        private float lightningFlash;
        private float baseAmbientIntensity = 1f;

        /// <summary>
        /// Called by WeatherManager every frame. Weather owns these modifiers; the
        /// day/night cycle still owns the base values.
        /// </summary>
        public void SetWeather(
            float lightMultiplier,
            Color lightTint,
            float ambientMultiplier,
            Color fogTint,
            float fogBlend,
            float fogDistanceMultiplier,
            float flash)
        {
            weatherLightMultiplier = Mathf.Clamp(lightMultiplier, 0.05f, 2f);
            weatherLightTint = lightTint;
            weatherAmbientMultiplier = Mathf.Clamp(ambientMultiplier, 0.05f, 2f);
            weatherFogTint = fogTint;
            weatherFogBlend = Mathf.Clamp01(fogBlend);
            weatherFogDistanceMultiplier = Mathf.Clamp(fogDistanceMultiplier, 0.2f, 2f);
            lightningFlash = Mathf.Clamp01(flash);
        }

        private void OnEnable()
        {
            GameEvents.OnTimeContinuousUpdated += UpdateLighting;
        }

        private void OnDisable()
        {
            GameEvents.OnTimeContinuousUpdated -= UpdateLighting;
        }

        private void Start()
        {
            if (sunLight == null)
            {
                sunLight = RenderSettings.sun;
                if (sunLight == null)
                {
                    var dirLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                    foreach (var l in dirLights)
                    {
                        if (l.type == LightType.Directional)
                        {
                            sunLight = l;
                            break;
                        }
                    }
                }
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = useLinearHaze ? FogMode.Linear : FogMode.ExponentialSquared;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.fogStartDistance = hazeStart;
            RenderSettings.fogEndDistance = hazeEnd;
            baseAmbientIntensity = RenderSettings.ambientIntensity;
        }

        private void UpdateLighting(float totalHour)
        {
            // Lower, longer Gothic arc: the sun never climbs past ~58 degrees,
            // which keeps long shadows and warm side-lighting through the day.
            float sunPitch = Mathf.Sin((totalHour - 6.0f) / 12.0f * Mathf.PI) * 58.0f;

            if (sunLight != null)
            {
                sunLight.transform.rotation = Quaternion.Euler(sunPitch, -30.0f, 0.0f);

                // Smooth day weight using smoothstep
                float dayWeight = 0.0f;
                if (totalHour >= 6.0f && totalHour <= 18.0f)
                    dayWeight = 1.0f;
                else if (totalHour > 4.0f && totalHour < 6.0f)
                    dayWeight = Mathf.SmoothStep(0f, 1f, (totalHour - 4.0f) / 2.0f);
                else if (totalHour > 18.0f && totalHour < 20.0f)
                    dayWeight = 1.0f - Mathf.SmoothStep(0f, 1f, (totalHour - 18.0f) / 2.0f);
                else
                    dayWeight = 0.0f;

                // Intensity curve: 0.12 (night) to 1.15 (noon), softer than before.
                float targetIntensity = Mathf.Lerp(0.15f, 1.35f, dayWeight);

                // Sunset tinting at dawn and dusk
                float sunsetWeight = 4.0f * dayWeight * (1.0f - dayWeight);
                Color baseColor = Color.Lerp(nightSunColor, daySunColor, dayWeight);
                Color finalColor = Color.Lerp(baseColor, sunsetSunColor, sunsetWeight * 0.55f);

                // Weather dims and desaturates the sun; lightning briefly overexposes it.
                targetIntensity *= weatherLightMultiplier * (1.0f + lightningFlash * 1.6f);
                finalColor *= weatherLightTint;
                finalColor = Color.Lerp(finalColor, new Color(0.86f, 0.91f, 1.0f), lightningFlash * 0.75f);

                sunLight.intensity = targetIntensity;
                sunLight.color = finalColor;
                sunLight.shadowStrength = Mathf.Clamp01(0.60f + 0.55f * weatherLightMultiplier);

                // Enable shadow only when sun is above or near horizon
                bool sunAbove = sunPitch >= -5.0f && sunPitch <= 185.0f;
                sunLight.shadows = sunAbove ? LightShadows.Soft : LightShadows.None;
            }

            // Atmosphere / Fog color
            float fogWeight = 0.0f;
            if (totalHour >= 6.5f && totalHour <= 18.0f)
                fogWeight = 1.0f;
            else if (totalHour > 5.0f && totalHour < 6.5f)
                fogWeight = Mathf.SmoothStep(0f, 1f, (totalHour - 5.0f) / 1.5f);
            else if (totalHour > 18.0f && totalHour < 19.5f)
                fogWeight = 1.0f - Mathf.SmoothStep(0f, 1f, (totalHour - 18.0f) / 1.5f);

            RenderSettings.fogColor = Color.Lerp(nightFogColor, dayFogColor, fogWeight);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.085f, 0.095f, 0.118f), new Color(0.50f, 0.58f, 0.62f), fogWeight);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.065f, 0.070f, 0.078f), new Color(0.46f, 0.48f, 0.40f), fogWeight);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.032f, 0.030f, 0.028f), new Color(0.20f, 0.17f, 0.12f), fogWeight);

            // Weather fog / visibility / ambient response.
            Color fogColor = RenderSettings.fogColor;
            fogColor = Color.Lerp(fogColor, weatherFogTint, weatherFogBlend);
            fogColor = Color.Lerp(fogColor, new Color(0.78f, 0.83f, 0.93f), lightningFlash * 0.7f);
            RenderSettings.fogColor = fogColor;

            RenderSettings.fogStartDistance = hazeStart * weatherFogDistanceMultiplier;
            RenderSettings.fogEndDistance = hazeEnd * weatherFogDistanceMultiplier;
            RenderSettings.ambientIntensity = baseAmbientIntensity * weatherAmbientMultiplier *
                                              (1.0f + lightningFlash * 1.0f);
        }
    }
}
