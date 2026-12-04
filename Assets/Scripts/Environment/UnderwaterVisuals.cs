using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Perimeter.Environment
{
    /// <summary>
    /// Drives the underwater look while the camera is below the river surface:
    /// a teal colour filter, vignette, slight lens distortion and a dense water
    /// fog that hides the shore and replaces the dry landscape look with water.
    /// Fog is blended in LateUpdate so the day/night TaigaLighting can not stomp
    /// on the underwater values.
    /// </summary>
    public class UnderwaterVisuals : MonoBehaviour
    {
        [Header("Detection")]
        [SerializeField] private Camera targetCamera;

        [Header("Underwater Fog")]
        [SerializeField] private Color fogColor = new Color(0.045f, 0.18f, 0.19f);
        [SerializeField] private float fogStart = 2.0f;
        [SerializeField] private float fogEnd = 28.0f;
        [SerializeField] private float fogDensity = 0.04f;

        [Header("Post Process")]
        [SerializeField] private Color colorFilter = new Color(0.64f, 0.92f, 0.95f);
        [SerializeField] private float saturation = -6.0f;
        [SerializeField] private float contrast = 5.0f;
        [SerializeField] private float postExposure = 0.05f;
        [SerializeField] private float vignetteIntensity = 0.30f;
        [SerializeField] private float lensDistortion = 0.10f;
        [SerializeField] private float blendSpeed = 4.5f;

        private Volume volume;
        private float weight;
        private bool captured;

        private Color dryColor;
        private float dryStart;
        private float dryEnd;
        private float dryDensity;

        private void Awake()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            CreateVolume();
        }

        private void OnDestroy()
        {
            if (volume != null)
            {
                Destroy(volume.gameObject);
            }
        }

        private void CreateVolume()
        {
            if (volume != null) return;

            var go = new GameObject("UnderwaterPostFX");
            go.transform.SetParent(transform, false);

            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100.0f;
            volume.weight = 0.0f;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var adjustments = profile.Add<ColorAdjustments>(true);
            adjustments.colorFilter.Override(colorFilter);
            adjustments.saturation.Override(saturation);
            adjustments.contrast.Override(contrast);
            adjustments.postExposure.Override(postExposure);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(vignetteIntensity);
            vignette.smoothness.Override(0.5f);
            vignette.color.Override(new Color(0.015f, 0.075f, 0.085f, 1f));

            var distortion = profile.Add<LensDistortion>(true);
            distortion.intensity.Override(lensDistortion);
            distortion.scale.Override(1.0f);

            volume.sharedProfile = profile;
        }

        private void LateUpdate()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null) return;

            var water = RiverWaterVolume.Instance;
            bool underwater = water != null && water.IsUnderwater(targetCamera.transform.position);

            float dt = Time.unscaledDeltaTime;
            weight = Mathf.MoveTowards(weight, underwater ? 1f : 0f, dt * blendSpeed);

            if (volume != null) volume.weight = weight;

            if (!underwater && weight <= 0.001f)
            {
                // Remember the current dry weather so the transition out is smooth
                // and the day/night cycle keeps controlling the normal haze.
                CaptureDryFog();
                return;
            }

            if (!captured) CaptureDryFog();
            if (!captured) return;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(dryColor, fogColor, weight);
            RenderSettings.fogStartDistance = Mathf.Lerp(dryStart, fogStart, weight);
            RenderSettings.fogEndDistance = Mathf.Lerp(dryEnd, fogEnd, weight);
            RenderSettings.fogDensity = Mathf.Lerp(dryDensity, fogDensity, weight);
        }

        private void CaptureDryFog()
        {
            dryColor = RenderSettings.fogColor;
            dryStart = RenderSettings.fogStartDistance;
            dryEnd = RenderSettings.fogEndDistance;
            dryDensity = RenderSettings.fogDensity;
            captured = true;
        }
    }
}
