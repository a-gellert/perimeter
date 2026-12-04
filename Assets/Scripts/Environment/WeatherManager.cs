using System;
using System.Collections;
using UnityEngine;
using Perimeter.Core;

namespace Perimeter.Environment
{
    public enum WeatherState
    {
        Clear,
        PartlyCloudy,
        Overcast,
        Rain,
        Storm
    }

    /// <summary>
    /// Runtime weather system for Perimeter.
    ///
    /// Owns cloud coverage, cloud shadows, rain and thunderstorms and feeds the
    /// skybox / lighting shaders through global properties. Everything is
    /// procedural and pooled:
    ///   - clouds are a single texture lookup in the existing skybox shader;
    ///   - cloud shadows are one full-screen pass that is skipped entirely when
    ///     the sky is (nearly) clear;
    ///   - rain is one GPU particle system that pauses when it is not raining;
    ///   - rain/wind/thunder audio is synthesized once and reuses a few clips.
    ///
    /// The module is intentionally self-contained: call SetWeatherState() from
    /// quest script, the story director or a debug console and the world reacts.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class WeatherManager : MonoBehaviour
    {
        public static WeatherManager Instance { get; private set; }

        [Header("Auto Weather Cycle")]
        [Tooltip("Automatically move through random weather states.")]
        [SerializeField] private bool autoCycle = true;
        [Tooltip("Real-time seconds between weather changes.")]
        [SerializeField] private Vector2 changeIntervalSeconds = new Vector2(90f, 220f);
        [Tooltip("Units per second the cloud coverage moves towards its target (1 / seconds).")]
        [SerializeField] private float coverageChangeSpeed = 0.02f;
        [SerializeField] private float rainChangeSpeed = 0.05f;

        [Header("Wind")]
        [SerializeField] private float windDirectionDegrees = 35f;
        [SerializeField] private float windStrength = 0.6f;
        [SerializeField] private float cloudDriftSpeed = 0.0018f;

        [Header("Cloud Shadows")]
        [SerializeField] private float cloudShadowScale = 0.0007f;
        [SerializeField] private float cloudShadowStrength = 0.62f;
        [SerializeField] private float cloudShadowDriftSpeed = 0.00025f;

        [Header("Rain")]
        [SerializeField] private int maxRainParticles = 650;
        [SerializeField] private float rainVolumeSize = 24f;
        [SerializeField] private float rainFallSpeed = 22f;
        [SerializeField] private float maxRainEmissionRate = 480f;

        [Header("Rain Occlusion")]
        [Tooltip("Layers that can cover the player: roofs, walls, terrain. Player/UI layers are ignored.")]
        [SerializeField] private LayerMask rainOcclusionMask = 1 << 0 | 1 << 6 | 1 << 9 | 1 << 12;
        [SerializeField] private float rainOcclusionHeight = 24f;
        [SerializeField] private float rainOcclusionRadius = 0.55f;
        [SerializeField] private float rainOcclusionCheckInterval = 0.2f;
        [Tooltip("Optional trigger volumes describing indoor spaces. Volumes are found automatically.")]
        [SerializeField] private bool useShelterVolumes = true;

        [Header("Thunderstorm")]
        [Tooltip("Seconds between lightning strikes while a storm is active.")]
        [SerializeField] private Vector2 lightningIntervalSeconds = new Vector2(9f, 24f);
        [Tooltip("Thunder follows the flash after this many seconds (speed of sound).")]
        [SerializeField] private Vector2 thunderDelaySeconds = new Vector2(1.6f, 4.6f);

        [Header("References")]
        [SerializeField] private Texture2D cloudNoiseTexture;
        [SerializeField] private Material rainMaterialTemplate;
        [SerializeField] private TaigaLighting taigaLighting;

        // Global shader property ids.
        private static readonly int CloudNoiseTexId = Shader.PropertyToID("_CloudNoiseTex");
        private static readonly int CloudCoverageId = Shader.PropertyToID("_CloudCoverage");
        private static readonly int CloudShadowStrengthId = Shader.PropertyToID("_CloudShadowStrength");
        private static readonly int CloudShadowOffsetId = Shader.PropertyToID("_CloudShadowOffset");
        private static readonly int CloudShadowScaleId = Shader.PropertyToID("_CloudShadowScale");

        private static readonly int WeatherCoverageId = Shader.PropertyToID("_WeatherCoverage");
        private static readonly int WeatherCloudOffsetId = Shader.PropertyToID("_WeatherCloudOffset");
        private static readonly int WeatherCloudLitId = Shader.PropertyToID("_WeatherCloudLit");
        private static readonly int WeatherCloudDarkId = Shader.PropertyToID("_WeatherCloudDark");
        private static readonly int WeatherSkyTintId = Shader.PropertyToID("_WeatherSkyTint");
        private static readonly int WeatherFlashId = Shader.PropertyToID("_WeatherFlash");
        private static readonly int RainColorId = Shader.PropertyToID("_Color");

        private static readonly float[] StateCoverage = { 0.0f, 0.34f, 0.64f, 0.84f, 1.0f };
        private static readonly float[] StateRain = { 0.0f, 0.0f, 0.0f, 0.55f, 1.0f };
        private static readonly int[] StateWeights = { 24, 28, 18, 18, 12 };

        private WeatherState state = WeatherState.PartlyCloudy;
        private float coverage = 0.34f;
        private float rain;
        private float targetCoverage = 0.34f;
        private float targetRain;

        private float flash;
        private float stormTimer;
        private float nextWeatherChangeAt;
        private bool rainPlaying;
        private bool stormWasActive;
        private bool underCover;
        private float rainShelter;
        private float occlusionTimer;
        private int warmupFrames = 3;
        private float currentWindSpeed;
        private float windAngleRadians;

        private Vector2 cloudOffsetA;
        private Vector2 cloudOffsetB;
        private Vector2 shadowOffset;

        private ParticleSystem rainSystem;
        private ParticleSystemRenderer rainRenderer;
        private ParticleSystem.MainModule rainMain;
        private ParticleSystem.EmissionModule rainEmission;
        private ParticleSystem.VelocityOverLifetimeModule rainVelocity;
        private Texture2D rainTexture;
        private Material rainMaterial;

        private AudioSource rainSource;
        private AudioSource windSource;
        private AudioSource thunderSource;
        private AudioClip rainClip;
        private AudioClip windClip;
        private AudioClip[] thunderClips;

        private Camera targetCamera;
        private bool ownsCloudNoise;

        public WeatherState State => state;
        public float CloudCoverage => coverage;
        public float RainIntensity => rain;
        public bool IsStormActive => stormWasActive;
        public bool AutoCycle => autoCycle;

        public event Action<WeatherState> WeatherChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            if (taigaLighting == null) taigaLighting = FindFirstObjectByType<TaigaLighting>();
            if (cloudNoiseTexture == null)
            {
                cloudNoiseTexture = CreateCloudNoiseTexture(256, 1337);
                ownsCloudNoise = true;
            }

            windAngleRadians = windDirectionDegrees * Mathf.Deg2Rad;

            BuildRainSystem();
            BuildAudio();
            PrewarmEffects();

            Shader.SetGlobalTexture(CloudNoiseTexId, cloudNoiseTexture);
            Shader.SetGlobalFloat(CloudShadowScaleId, cloudShadowScale);
            Shader.SetGlobalFloat(CloudCoverageId, 0f);
            Shader.SetGlobalFloat(CloudShadowStrengthId, 0f);
            Shader.SetGlobalFloat(WeatherCoverageId, 0f);
            Shader.SetGlobalFloat(WeatherFlashId, 0f);
            Shader.SetGlobalColor(WeatherCloudLitId, Color.white);
            Shader.SetGlobalColor(WeatherCloudDarkId, new Color(0.5f, 0.54f, 0.6f));
            Shader.SetGlobalColor(WeatherSkyTintId, Color.white);

            nextWeatherChangeAt = Time.time + UnityEngine.Random.Range(changeIntervalSeconds.x, changeIntervalSeconds.y);
        }

        private void Start()
        {
            SetWeatherState(state, true);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Shader.SetGlobalFloat(CloudCoverageId, 0f);
                Shader.SetGlobalFloat(CloudShadowStrengthId, 0f);
                Shader.SetGlobalFloat(WeatherCoverageId, 0f);
                Shader.SetGlobalFloat(WeatherFlashId, 0f);
            }

            if (rainMaterial != null) Destroy(rainMaterial);
            if (rainTexture != null) Destroy(rainTexture);
            if (ownsCloudNoise && cloudNoiseTexture != null) Destroy(cloudNoiseTexture);

            if (rainClip != null) Destroy(rainClip);
            if (windClip != null) Destroy(windClip);
            if (thunderClips != null)
            {
                for (int i = 0; i < thunderClips.Length; i++)
                {
                    if (thunderClips[i] != null) Destroy(thunderClips[i]);
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (autoCycle)
            {
                if (Time.time >= nextWeatherChangeAt)
                {
                    SetWeatherState(PickRandomState());
                }
            }

            coverage = Mathf.MoveTowards(coverage, targetCoverage, coverageChangeSpeed * dt);
            rain = Mathf.MoveTowards(rain, targetRain, rainChangeSpeed * dt);

            UpdateWind(dt);
            UpdateStorm(dt);
            UpdateRainOcclusion(dt);
            ApplyVisuals(dt);
            UpdateRainParticles();
        }

        private void LateUpdate()
        {
            // Keep the rain volume centred on the player without reparenting it.
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null) return;

            if (rainSystem != null)
            {
                Vector3 position = targetCamera.transform.position;
                position.y += 1f; // rain falls slightly below eye level too
                rainSystem.transform.position = position;

                if (rainPlaying)
                {
                    rainVelocity.x = new ParticleSystem.MinMaxCurve(Mathf.Sin(windAngleRadians) * currentWindSpeed * 7f);
                    rainVelocity.z = new ParticleSystem.MinMaxCurve(Mathf.Cos(windAngleRadians) * currentWindSpeed * 7f);
                }
            }
        }

        #region Public API

        /// <summary>Switches to a preset weather state, optionally with no transition.</summary>
        public void SetWeatherState(WeatherState newState, bool immediate = false)
        {
            state = newState;
            targetCoverage = StateCoverage[(int)newState];
            targetRain = StateRain[(int)newState];

            if (immediate)
            {
                coverage = targetCoverage;
                rain = targetRain;
            }

            if (newState == WeatherState.Storm)
            {
                stormTimer = UnityEngine.Random.Range(2.5f, 6f);
            }

            if (autoCycle)
            {
                nextWeatherChangeAt = Time.time + UnityEngine.Random.Range(changeIntervalSeconds.x, changeIntervalSeconds.y);
            }

            WeatherChanged?.Invoke(newState);
        }

        /// <summary>Directly drives cloud coverage and rain (0..1). Use for cutscenes.</summary>
        public void SetWeather(float cloudCoverage, float rainIntensity, bool immediate = false)
        {
            targetCoverage = Mathf.Clamp01(cloudCoverage);
            targetRain = Mathf.Clamp01(rainIntensity);

            // Keep the preset label roughly in sync with the values.
            if (targetRain > 0.8f && targetCoverage > 0.9f) state = WeatherState.Storm;
            else if (targetRain > 0.05f) state = WeatherState.Rain;
            else if (targetCoverage > 0.55f) state = WeatherState.Overcast;
            else if (targetCoverage > 0.2f) state = WeatherState.PartlyCloudy;
            else state = WeatherState.Clear;

            if (immediate)
            {
                coverage = targetCoverage;
                rain = targetRain;
            }
        }

        public void SetAutoCycle(bool enabled)
        {
            autoCycle = enabled;
            if (enabled) nextWeatherChangeAt = Time.time + UnityEngine.Random.Range(changeIntervalSeconds.x, changeIntervalSeconds.y);
        }

        /// <summary>Fires a single lightning strike immediately (debug / scripted moment).</summary>
        public void TriggerLightning()
        {
            StartCoroutine(LightningRoutine());
        }

        #endregion

        #region Weather logic

        private WeatherState PickRandomState()
        {
            int total = 0;
            for (int i = 0; i < StateWeights.Length; i++) total += StateWeights[i];

            int roll = UnityEngine.Random.Range(0, total);
            for (int i = 0; i < StateWeights.Length; i++)
            {
                roll -= StateWeights[i];
                if (roll < 0) return (WeatherState)i;
            }

            return WeatherState.PartlyCloudy;
        }

        private void UpdateWind(float dt)
        {
            // Gentle gusting so cloud shadows never feel mechanical.
            float gust = Mathf.PerlinNoise(Time.time * 0.035f, 0.37f);
            currentWindSpeed = windStrength * (0.55f + 0.45f * gust);
            windAngleRadians = windDirectionDegrees * Mathf.Deg2Rad;

            float drift = cloudDriftSpeed * currentWindSpeed * dt;
            cloudOffsetA += new Vector2(Mathf.Sin(windAngleRadians), Mathf.Cos(windAngleRadians)) * drift;
            cloudOffsetB += new Vector2(Mathf.Cos(windAngleRadians), -Mathf.Sin(windAngleRadians)) * (drift * 0.6f) +
                            new Vector2(Mathf.Sin(windAngleRadians), Mathf.Cos(windAngleRadians)) * (drift * 0.35f);

            shadowOffset += new Vector2(Mathf.Sin(windAngleRadians), Mathf.Cos(windAngleRadians)) *
                            (cloudShadowDriftSpeed * currentWindSpeed * dt);
        }

        private void UpdateStorm(float dt)
        {
            bool storm = state == WeatherState.Storm && coverage > 0.88f && rain > 0.7f;

            if (storm && !stormWasActive)
            {
                stormTimer = UnityEngine.Random.Range(3f, lightningIntervalSeconds.y);
                stormWasActive = true;
            }
            else if (!storm && stormWasActive)
            {
                stormWasActive = false;
            }

            if (stormWasActive)
            {
                stormTimer -= dt;
                if (stormTimer <= 0f)
                {
                    stormTimer = UnityEngine.Random.Range(lightningIntervalSeconds.x, lightningIntervalSeconds.y);
                    StartCoroutine(LightningRoutine());
                }
            }

            flash = Mathf.MoveTowards(flash, 0f, dt * 5.5f);
        }

        private void UpdateRainOcclusion(float dt)
        {
            occlusionTimer -= dt;
            if (occlusionTimer <= 0f)
            {
                occlusionTimer = Mathf.Max(0.05f, rainOcclusionCheckInterval);

                if (targetCamera == null) targetCamera = Camera.main;
                if (targetCamera != null)
                {
                    Vector3 position = targetCamera.transform.position;
                    bool covered = useShelterVolumes && RainShelterVolume.IsSheltered(position);

                    if (!covered && rainOcclusionHeight > 0f)
                    {
                        int mask = rainOcclusionMask.value;
                        Vector3 origin = position + Vector3.up * 0.2f;

                        // A sphere cast catches solid roof colliders; a few extra
                        // rays cover the space around the player's head so standing
                        // at the edge of a roof still counts as sheltered.
                        if (Physics.SphereCast(origin, rainOcclusionRadius, Vector3.up,
                                out _, rainOcclusionHeight, mask, QueryTriggerInteraction.Ignore))
                        {
                            covered = true;
                        }
                        else
                        {
                            const float offset = 1.1f;
                            for (int i = 0; i < 4; i++)
                            {
                                Vector3 side = i == 0 ? Vector3.forward :
                                               i == 1 ? Vector3.back :
                                               i == 2 ? Vector3.right : Vector3.left;
                                if (Physics.Raycast(origin + side * offset, Vector3.up,
                                        rainOcclusionHeight, mask, QueryTriggerInteraction.Ignore))
                                {
                                    covered = true;
                                    break;
                                }
                            }
                        }
                    }

                    underCover = covered;
                }
            }

            // Fade instead of switching, so stepping through a doorway does not
            // make the rain pop in or out.
            rainShelter = Mathf.MoveTowards(rainShelter, underCover ? 1f : 0f, dt * 3.5f);
        }

        private IEnumerator LightningRoutine()
        {
            int pulses = UnityEngine.Random.Range(1, 4);
            for (int i = 0; i < pulses; i++)
            {
                flash = Mathf.Max(flash, UnityEngine.Random.Range(0.55f, 1f));
                yield return new WaitForSeconds(UnityEngine.Random.Range(0.035f, 0.085f));
                flash *= 0.45f;
                yield return new WaitForSeconds(UnityEngine.Random.Range(0.03f, 0.11f));
            }

            float strength = UnityEngine.Random.Range(0.75f, 1f);
            StartCoroutine(ThunderAfterDelay(UnityEngine.Random.Range(thunderDelaySeconds.x, thunderDelaySeconds.y), strength));
        }

        private IEnumerator ThunderAfterDelay(float delay, float strength)
        {
            yield return new WaitForSeconds(delay);
            if (thunderClips == null || thunderClips.Length == 0 || thunderSource == null) yield break;

            AudioClip clip = thunderClips[UnityEngine.Random.Range(0, thunderClips.Length)];
            thunderSource.PlayOneShot(clip, Mathf.Lerp(0.45f, 0.95f, strength));
        }

        private void ApplyVisuals(float dt)
        {
            float dayFactor = DayFactor();

            // --- Lighting / fog response ------------------------------------
            float lightMultiplier = Mathf.Clamp01(1f - 0.55f * coverage - 0.32f * rain);
            Color lightTint = Color.Lerp(Color.white, new Color(0.66f, 0.71f, 0.79f), coverage * 0.8f);

            Color dayFog = new Color(0.50f, 0.55f, 0.59f);
            Color nightFog = new Color(0.055f, 0.062f, 0.080f);
            Color fogTint = Color.Lerp(nightFog, dayFog, dayFactor);
            float fogBlend = Mathf.Clamp01(coverage * 0.72f + rain * 0.12f);
            float fogDistanceMultiplier = Mathf.Lerp(1f, 0.62f, rain * 0.85f + coverage * 0.15f);

            if (taigaLighting != null)
            {
                taigaLighting.SetWeather(
                    Mathf.Clamp(lightMultiplier, 0.12f, 1f),
                    lightTint,
                    Mathf.Clamp(1f - 0.45f * coverage - 0.2f * rain, 0.25f, 1f),
                    fogTint,
                    fogBlend,
                    fogDistanceMultiplier,
                    flash);
            }

            // --- Sky / cloud shader uniforms --------------------------------
            Color sunColor = RenderSettings.sun != null ? RenderSettings.sun.color : new Color(1f, 0.92f, 0.8f);
            float lit = Mathf.Lerp(0.10f, 1f, dayFactor);
            Color cloudLit = Color.Lerp(new Color(0.12f, 0.14f, 0.21f),
                                        Color.Lerp(sunColor, Color.white, 0.35f), lit);
            Color cloudDark = cloudLit * Mathf.Lerp(0.5f, 0.68f, dayFactor);

            float stormDarken = stormWasActive ? 0.78f : 1f;
            cloudLit *= stormDarken;
            cloudDark *= stormDarken;

            Color skyTint = Color.Lerp(Color.white, new Color(0.60f, 0.65f, 0.71f), coverage * 0.85f);

            Shader.SetGlobalFloat(WeatherCoverageId, coverage);
            Shader.SetGlobalVector(WeatherCloudOffsetId,
                new Vector4(cloudOffsetA.x, cloudOffsetA.y, cloudOffsetB.x, cloudOffsetB.y));
            Shader.SetGlobalColor(WeatherCloudLitId, cloudLit);
            Shader.SetGlobalColor(WeatherCloudDarkId, cloudDark);
            Shader.SetGlobalColor(WeatherSkyTintId, skyTint);
            Shader.SetGlobalFloat(WeatherFlashId, flash);

            // --- Cloud shadows ----------------------------------------------
            // Shadows only matter while the sun is up; at night the pass is skipped.
            float sunElevation = RenderSettings.sun != null
                ? Mathf.Clamp01(-RenderSettings.sun.transform.forward.y * 4f)
                : 1f;
            float shadowStrength = coverage * cloudShadowStrength * dayFactor * sunElevation;
            shadowStrength *= 1f - Mathf.Clamp01(flash * 1.2f);

            // Render the pass once or twice during loading even in clear weather.
            // The shader/pipeline state is then created up front instead of the
            // first time clouds appear, which used to cause a small hitch.
            if (warmupFrames > 0)
            {
                warmupFrames--;
                shadowStrength = 0.02f;
            }

            Shader.SetGlobalFloat(CloudCoverageId, coverage);
            Shader.SetGlobalFloat(CloudShadowStrengthId, shadowStrength);
            Shader.SetGlobalVector(CloudShadowOffsetId,
                new Vector4(shadowOffset.x, shadowOffset.y, shadowOffset.x * 2.7f, shadowOffset.y * 2.7f));

            // Rain is unlit, so tint it with the time of day to keep it from
            // glowing at night.
            if (rainMaterial != null)
            {
                Color rainTint = Color.Lerp(new Color(0.34f, 0.40f, 0.50f),
                                            new Color(0.75f, 0.82f, 0.92f), dayFactor);
                rainTint.a = 0.85f * (1f - rainShelter * 0.95f);
                rainMaterial.SetColor(RainColorId, rainTint);
            }

            // --- Audio -------------------------------------------------------
            UpdateAudio();
        }

        private float DayFactor()
        {
            float hour = TimeManager.Instance != null ? TimeManager.Instance.CurrentHour : 12f;

            if (hour >= 7f && hour <= 17.5f) return 1f;
            if (hour > 5f && hour < 7f) return Mathf.SmoothStep(0f, 1f, (hour - 5f) / 2f);
            if (hour > 17.5f && hour < 19.5f) return 1f - Mathf.SmoothStep(0f, 1f, (hour - 17.5f) / 2f);
            return 0f;
        }

        #endregion

        #region Rain particles

        /// <summary>
        /// Allocates the particle buffers and audio voices once during the loading
        /// screen. Without this the first rain loop of a session can hitch.
        /// </summary>
        private void PrewarmEffects()
        {
            if (rainSystem != null)
            {
                rainEmission.rateOverTime = 0f;
                rainSystem.Play();
                rainSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            PrewarmSource(rainSource);
            PrewarmSource(windSource);
            PrewarmSource(thunderSource);
        }

        private static void PrewarmSource(AudioSource source)
        {
            if (source == null || source.clip == null) return;

            float volume = source.volume;
            source.volume = 0f;
            source.Play();
            source.Stop();
            source.volume = volume;
        }

        private void BuildRainSystem()        {
            GameObject rainGO = new GameObject("RainParticles");
            rainGO.transform.SetParent(transform, false);
            rainGO.hideFlags = HideFlags.DontSave;

            rainSystem = rainGO.AddComponent<ParticleSystem>();
            rainSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            rainMain = rainSystem.main;
            rainMain.loop = true;
            rainMain.playOnAwake = false;
            rainMain.duration = 4f;
            rainMain.startLifetime = 1.0f;
            rainMain.startSpeed = 0f;
            rainMain.startSize3D = true;
            rainMain.startSizeX = new ParticleSystem.MinMaxCurve(0.024f, 0.045f);
            rainMain.startSizeY = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            rainMain.startSizeZ = new ParticleSystem.MinMaxCurve(0.024f, 0.045f);
            rainMain.startRotation = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            rainMain.startColor = new Color(0.75f, 0.82f, 0.92f, 0.8f);
            rainMain.maxParticles = Mathf.Max(64, maxRainParticles);
            rainMain.simulationSpace = ParticleSystemSimulationSpace.World;
            rainMain.gravityModifier = 0f;
            rainMain.scalingMode = ParticleSystemScalingMode.Hierarchy;

            rainEmission = rainSystem.emission;
            rainEmission.enabled = true;
            rainEmission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = rainSystem.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(rainVolumeSize, 1f, rainVolumeSize);
            shape.position = new Vector3(0f, 18f, 0f);

            rainVelocity = rainSystem.velocityOverLifetime;
            rainVelocity.enabled = true;
            rainVelocity.space = ParticleSystemSimulationSpace.World;
            rainVelocity.x = new ParticleSystem.MinMaxCurve(0f);
            rainVelocity.y = new ParticleSystem.MinMaxCurve(-rainFallSpeed);
            rainVelocity.z = new ParticleSystem.MinMaxCurve(0f);

            ParticleSystem.NoiseModule noise = rainSystem.noise;
            noise.enabled = false;

            rainRenderer = rainGO.GetComponent<ParticleSystemRenderer>();
            rainRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            rainRenderer.alignment = ParticleSystemRenderSpace.View;
            rainRenderer.lengthScale = 2.6f;
            rainRenderer.velocityScale = 0.035f;
            rainRenderer.maxParticleSize = 0.5f;
            rainRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rainRenderer.receiveShadows = false;
            rainRenderer.sortMode = ParticleSystemSortMode.None;

            rainTexture = CreateRainTexture();
            rainMaterial = rainMaterialTemplate != null
                ? new Material(rainMaterialTemplate)
                : CreateRainMaterial(rainTexture);
            rainMaterial.hideFlags = HideFlags.DontSave;
            rainMaterial.mainTexture = rainTexture;
            rainMaterial.SetColor("_Color", new Color(0.75f, 0.82f, 0.92f, 0.9f));
            rainRenderer.sharedMaterial = rainMaterial;

            rainGO.SetActive(true);
        }

        private static Texture2D CreateRainTexture()
        {
            const int width = 4;
            const int height = 32;
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            texture.name = "RainStreak";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / (height - 1);
                // Soft diagonal streak: bright core, faded ends.
                float alpha = Mathf.Sin(v * Mathf.PI);
                alpha *= 0.35f + 0.65f * Mathf.Sin(v * Mathf.PI * 0.5f);
                for (int x = 0; x < width; x++)
                {
                    float across = 1f - Mathf.Abs((x + 0.5f) / width - 0.5f) * 2f;
                    pixels[y * width + x] = new Color(1f, 1f, 1f, alpha * across);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static Material CreateRainMaterial(Texture2D texture)
        {
            Shader shader = Shader.Find("Hidden/Perimeter/RainStreak");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            Material material = new Material(shader) { name = "RuntimeRainStreaks" };
            material.hideFlags = HideFlags.DontSave;
            material.mainTexture = texture;
            material.SetColor("_Color", new Color(0.75f, 0.82f, 0.92f, 0.9f));
            material.renderQueue = 3000;
            return material;
        }

        private void UpdateRainParticles()
        {
            if (rainSystem == null) return;

            float effectiveRain = rain * (1f - rainShelter);
            float emissionRate = effectiveRain * maxRainEmissionRate;

            if (effectiveRain > 0.015f)
            {
                if (!rainPlaying || !rainSystem.isPlaying || rainSystem.isPaused)
                {
                    rainSystem.Play();
                    rainPlaying = true;
                }

                rainEmission.rateOverTime = emissionRate;
            }
            else if (rainPlaying)
            {
                // Stop emitting; pause the system once the last drop has landed.
                rainEmission.rateOverTime = 0f;
                rainSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (rainSystem.particleCount == 0)
                {
                    rainSystem.Pause();
                    rainPlaying = false;
                }
            }
        }

        #endregion

        #region Audio

        private void BuildAudio()
        {
            rainSource = gameObject.AddComponent<AudioSource>();
            rainSource.playOnAwake = false;
            rainSource.loop = true;
            rainSource.spatialBlend = 0f;
            rainSource.volume = 0f;

            windSource = gameObject.AddComponent<AudioSource>();
            windSource.playOnAwake = false;
            windSource.loop = true;
            windSource.spatialBlend = 0f;
            windSource.volume = 0f;

            thunderSource = gameObject.AddComponent<AudioSource>();
            thunderSource.playOnAwake = false;
            thunderSource.spatialBlend = 0f;
            thunderSource.volume = 1f;

            rainClip = CreateRainLoop(22050, 4.0f, 7331);
            windClip = CreateWindLoop(22050, 5.0f, 9127);
            thunderClips = new[]
            {
                CreateThunder(22050, 3.4f, 4241),
                CreateThunder(22050, 3.0f, 8815)
            };

            rainSource.clip = rainClip;
            windSource.clip = windClip;
        }

        private void UpdateAudio()
        {
            if (rainSource == null) return;

            float rainVolume = Mathf.Clamp01(rain) * 0.5f * (1f - rainShelter * 0.85f);
            if (rainVolume > 0.01f)
            {
                if (!rainSource.isPlaying) rainSource.Play();
                rainSource.volume = rainVolume;
            }
            else if (rainSource.isPlaying)
            {
                rainSource.Stop();
            }

            float windVolume = Mathf.Clamp01(coverage - 0.2f) * 0.22f + (stormWasActive ? 0.06f : 0f);
            if (windVolume > 0.005f)
            {
                if (!windSource.isPlaying) windSource.Play();
                windSource.volume = windVolume;
            }
            else if (windSource.isPlaying)
            {
                windSource.Stop();
            }
        }

        private static AudioClip CreateRainLoop(int rate, float duration, int seed)
        {
            int samples = Mathf.Max(1, (int)(rate * duration));
            float[] data = new float[samples];
            System.Random random = new System.Random(seed);

            float low = 0f;
            float slower = 0f;
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                low += (white - low) * 0.28f;
                slower += (low - slower) * 0.08f;

                // Broadband hiss plus a soft low rumble.
                data[i] = white * 0.16f + low * 0.5f + slower * 0.7f;
            }

            // Random droplets for texture.
            int droplets = (int)(duration * 45f);
            for (int d = 0; d < droplets; d++)
            {
                int start = random.Next(0, Mathf.Max(1, samples - 400));
                float amplitude = (float)(random.NextDouble() * 0.16 + 0.03);
                int length = random.Next(30, 220);
                float pitch = (float)(random.NextDouble() * 900.0 + 1600.0);
                for (int j = 0; j < length && start + j < samples; j++)
                {
                    float t = (float)j / length;
                    float envelope = (1f - t) * (1f - t);
                    data[start + j] += Mathf.Sin(t * Mathf.PI * 2f * pitch / rate * length * 0.02f) * envelope * amplitude;
                }
            }

            NormalizeLoop(data, rate);
            return CreateClip("WeatherRainLoop", data, rate);
        }

        private static AudioClip CreateWindLoop(int rate, float duration, int seed)
        {
            int samples = Mathf.Max(1, (int)(rate * duration));
            float[] data = new float[samples];
            System.Random random = new System.Random(seed);

            float low = 0f;
            float slower = 0f;
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                low += (white - low) * 0.06f;
                slower += (low - slower) * 0.02f;

                float t = (float)i / rate;
                float gust = 0.6f + 0.4f * Mathf.Sin(t * 1.7f + Mathf.Sin(t * 0.43f) * 2f);
                data[i] = slower * 2.1f * gust;
            }

            NormalizeLoop(data, rate);
            return CreateClip("WeatherWindLoop", data, rate);
        }

        private static AudioClip CreateThunder(int rate, float duration, int seed)
        {
            int samples = Mathf.Max(1, (int)(rate * duration));
            float[] data = new float[samples];
            System.Random random = new System.Random(seed);

            float low = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / rate;
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                low += (white - low) * 0.035f;

                float crackEnvelope = Mathf.Exp(-t * 14f);
                float rumbleEnvelope = Mathf.Exp(-t * 0.85f) * (1f - Mathf.Exp(-t * 6f));
                float rumble = Mathf.Sin(t * Mathf.PI * 2f * (42f + Mathf.Sin(t * 1.3f) * 9f)) * 0.55f;
                float wobble = Mathf.Sin(t * Mathf.PI * 2f * (61f + Mathf.Sin(t * 2.1f) * 13f)) * 0.25f;

                data[i] = white * crackEnvelope * 0.55f +
                          (low * 3.2f + rumble + wobble) * rumbleEnvelope * 0.9f;
            }

            Normalize(data);
            return CreateClip("WeatherThunder", data, rate);
        }

        private static AudioClip CreateClip(string name, float[] data, int rate)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void Normalize(float[] data)
        {
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            if (peak <= 0.0001f) return;

            float scale = 0.9f / peak;
            for (int i = 0; i < data.Length; i++) data[i] *= scale;
        }

        private static void NormalizeLoop(float[] data, int rate)
        {
            Normalize(data);

            // Crossfade the tail into the head so the loop has no click.
            int fade = Mathf.Min(data.Length / 4, Mathf.Max(1, rate / 8));
            for (int i = 0; i < fade; i++)
            {
                float t = (float)i / (fade - 1);
                int tail = data.Length - fade + i;
                data[tail] = Mathf.Lerp(data[tail], data[i], t);
            }
        }

        #endregion

        #region Procedural cloud texture

        /// <summary>
        /// Builds a seamless value-noise cloud mask. Used as a fallback at runtime
        /// and by the editor setup to bake Assets/Art/Textures/T_CloudNoise.png.
        /// </summary>
        public static Texture2D CreateCloudNoiseTexture(int size, int seed)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            texture.name = "RuntimeCloudNoise";
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;
            texture.anisoLevel = 2;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float n = TileableFbm(u, v, seed);
                    n = Mathf.Clamp01(n * 1.18f - 0.06f);
                    pixels[y * size + x] = new Color(n, n, n, 1f);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(true, false);
            return texture;
        }

        private static float TileableFbm(float u, float v, int seed)
        {
            float sum = 0f;
            float amplitude = 1f;
            float normalization = 0f;
            int period = 4;

            for (int octave = 0; octave < 5; octave++)
            {
                float noise = TileableValueNoise(u * period, v * period, period, seed + octave * 131);
                sum += noise * amplitude;
                normalization += amplitude;
                amplitude *= 0.5f;
                period *= 2;
            }

            return sum / normalization;
        }

        private static float TileableValueNoise(float x, float y, int period, int seed)
        {
            float fx = Mathf.Floor(x);
            float fy = Mathf.Floor(y);

            int x0 = ((int)fx % period + period) % period;
            int y0 = ((int)fy % period + period) % period;
            int x1 = (x0 + 1) % period;
            int y1 = (y0 + 1) % period;

            float tx = x - fx;
            float ty = y - fy;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            float a = Hash01(x0, y0, seed);
            float b = Hash01(x1, y0, seed);
            float c = Hash01(x0, y1, seed);
            float d = Hash01(x1, y1, seed);

            float top = Mathf.Lerp(a, b, tx);
            float bottom = Mathf.Lerp(c, d, tx);
            return Mathf.Lerp(top, bottom, ty);
        }

        private static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                int n = x * 73856093 ^ y * 19349663 ^ seed * 83492791;
                n = (n << 13) ^ n;
                return (float)((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 2147483647f;
            }
        }

        #endregion
    }
}
