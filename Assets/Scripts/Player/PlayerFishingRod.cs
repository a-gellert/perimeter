using System;
using System.Collections.Generic;
using UnityEngine;
using Perimeter.Core;
using Perimeter.Environment;

namespace Perimeter.Player
{
    /// <summary>
    /// Full fishing loop: charge and cast the rod, read the nibbles, strike at
    /// the right moment, then play the fish with a tension bar before landing it.
    /// The rod, line and bobber are all animated so the process reads clearly in
    /// first person.
    /// </summary>
    [DefaultExecutionOrder(30)]
    public class PlayerFishingRod : MonoBehaviour
    {
        private enum FishingState
        {
            Idle,
            Charging,
            Casting,
            Waiting,
            Biting,
            Hooked,
            Caught
        }

        [Serializable]
        public class FishSpecies
        {
            public string id = "okun";
            public string displayName = "Окунь";
            public float minWeight = 0.2f;
            public float maxWeight = 1.1f;
            [Tooltip("How hard this fish fights; scales tension build-up.")]
            public float strength = 1f;
            public float baseWeight = 20f;
            public float nightBonus = 1f;
            public float rainBonus = 1f;
            public float schoolBonus = 1f;
            public float experiencePerKg = 10f;
            public Color tint = Color.white;

            public FishSpecies() { }

            public FishSpecies(string id, string displayName, float minWeight, float maxWeight,
                float strength, float baseWeight, float nightBonus, float rainBonus,
                float schoolBonus, float experiencePerKg, Color tint)
            {
                this.id = id;
                this.displayName = displayName;
                this.minWeight = minWeight;
                this.maxWeight = maxWeight;
                this.strength = strength;
                this.baseWeight = baseWeight;
                this.nightBonus = nightBonus;
                this.rainBonus = rainBonus;
                this.schoolBonus = schoolBonus;
                this.experiencePerKg = experiencePerKg;
                this.tint = tint;
            }
        }

        [Header("Weapon Model")]
        [SerializeField] private Transform weaponModel;
        [SerializeField] private Transform rodTip;
        [SerializeField] private LineRenderer fishingLine;

        [Header("Pose")]
        [SerializeField] private Vector3 restLocalPosition = new Vector3(0.22f, 0.02f, 0.15f);
        [SerializeField] private Vector3 restLocalEuler = new Vector3(16f, 0f, 0f);

        [Header("Cast")]
        [SerializeField] private float maxChargeTime = 1.15f;
        [SerializeField] private float minCastSpeed = 10.0f;
        [SerializeField] private float maxCastSpeed = 24.0f;
        [SerializeField] private float minCastLift = 2.2f;
        [SerializeField] private float maxCastLift = 5.2f;

        [Header("Fishing")]
        [SerializeField] private Vector2 biteDelayRange = new Vector2(4.0f, 11.0f);
        [SerializeField] private float biteWindow = 1.9f;
        [SerializeField] private float reelSpeed = 0.155f;
        [SerializeField] private float slackReelLoss = 0.075f;
        [SerializeField] private float fightTimeout = 24.0f;
        [SerializeField] private float maxWaterAimDistance = 34.0f;
        [Tooltip("Casts within this radius of a visible fish school bite much faster.")]
        [SerializeField] private float schoolBiteRadius = 12.0f;

        [Header("Tension Fight")]
        [SerializeField] private float tensionRiseRate = 0.60f;
        [SerializeField] private float tensionFallRate = 0.95f;
        [Tooltip("Seconds the line can sit at maximum tension before it snaps.")]
        [SerializeField] private float tensionSnapGrace = 0.55f;
        [SerializeField] private float fishStaminaDrain = 0.040f;
        [SerializeField] private float fishStaminaRecovery = 0.022f;
        [SerializeField] private float safeTensionMin = 0.22f;
        [SerializeField] private float safeTensionMax = 0.86f;

        [Header("Fish Table")]
        [Tooltip("Left empty, a default taiga fish table is created at runtime.")]
        [SerializeField] private List<FishSpecies> species = new List<FishSpecies>();

        private static Material lineMaterial;
        private static Material bobberMaterial;

        private FishingState state = FishingState.Idle;
        private FishingBobber bobber;
        private Camera playerCamera;
        private float charge;
        private float biteTimer;
        private float jigTimer;
        private float stateTimer;
        private float reelProgress;
        private bool reeling;
        private float hookedStartTime;
        private float messageTimer;
        private string message = string.Empty;
        private PlayerWeaponManager weaponManager;

        // Fight state
        private FishSpecies hookedSpecies;
        private float hookedWeight;
        private float hookedStrength = 1f;
        private float tension;
        private float fishStamina = 1f;
        private float struggleTimer;
        private bool struggling;
        private float jumpTimer;
        private float snapTimer;
        private float reelAudioTimer;
        private float splashCooldown;
        private bool waitingNearSchool;
        private int catchXp;
        private bool catchRecord;
        private float previousRecord;

        // Bite telegraph
        private float nibbleTimer;
        private float nibbleFxTimer;

        // GUI
        private GUIStyle promptStyle;
        private GUIStyle bigStyle;
        private GUIStyle titleStyle;
        private GUIStyle cardTitleStyle;
        private GUIStyle cardSpeciesStyle;
        private GUIStyle cardDetailStyle;
        private GUIStyle hintStyle;
        private static Texture2D whiteTexture;
        private bool lineHot;

        public bool IsBusy => state != FishingState.Idle;
        public string CurrentStatus => GetStatusText();

        private void Awake()
        {
            if (weaponModel == null) weaponModel = transform;
            transform.localPosition = restLocalPosition;
            transform.localRotation = Quaternion.Euler(restLocalEuler);

            weaponManager = GetComponentInParent<PlayerWeaponManager>();
            if (fishingLine == null) fishingLine = GetComponentInChildren<LineRenderer>(true);

            EnsureSpecies();
            EnsureLine();
            if (fishingLine != null) fishingLine.enabled = false;
            if (rodTip == null)
            {
                Transform tip = transform.Find("RodTip");
                if (tip != null) rodTip = tip;
            }
        }

        private void OnDisable()
        {
            ResetFishing(false);
            if (fishingLine != null) fishingLine.enabled = false;
        }

        /// <summary>Applies the runtime rest pose in the editor preview.</summary>
        public void ApplyEditorRestPose()
        {
            transform.localPosition = restLocalPosition;
            transform.localRotation = Quaternion.Euler(restLocalEuler);
        }

        private void EnsureSpecies()
        {
            if (species != null && species.Count > 0) return;

            species = new List<FishSpecies>
            {
                new FishSpecies("plotva", "Плотва", 0.08f, 0.45f, 0.80f, 34f,
                    1.1f, 1.0f, 1.3f, 4f, new Color(0.72f, 0.82f, 0.82f)),
                new FishSpecies("okun", "Окунь", 0.18f, 1.10f, 0.95f, 30f,
                    1.0f, 1.0f, 1.25f, 5f, new Color(0.52f, 0.72f, 0.48f)),
                new FishSpecies("shchuka", "Щука", 0.70f, 4.80f, 1.25f, 16f,
                    1.35f, 1.35f, 1.45f, 8f, new Color(0.42f, 0.58f, 0.40f)),
                new FishSpecies("nalim", "Налим", 0.50f, 3.40f, 1.15f, 7f,
                    3.20f, 1.20f, 0.85f, 10f, new Color(0.48f, 0.39f, 0.28f)),
                new FishSpecies("taimen", "Таймень", 2.00f, 11.50f, 1.60f, 3f,
                    0.80f, 1.60f, 1.50f, 14f, new Color(0.95f, 0.64f, 0.24f))
            };
        }

        private void Update()
        {
            if (playerCamera == null) playerCamera = Camera.main;

            bool active = weaponManager == null || weaponManager.ActiveSlot == PlayerWeaponManager.SlotFishingRod;
            if (!active)
            {
                if (state != FishingState.Idle) ResetFishing(false);
                return;
            }

            float dt = Time.deltaTime;
            stateTimer += dt;
            if (splashCooldown > 0f) splashCooldown -= dt;

            switch (state)
            {
                case FishingState.Charging:
                    charge = Mathf.Clamp01(charge + dt / Mathf.Max(0.05f, maxChargeTime));
                    break;

                case FishingState.Casting:
                    if (bobber == null || bobber.Landed)
                    {
                        if (bobber != null && bobber.InWater)
                        {
                            EnterWaiting();
                        }
                        else
                        {
                            SetMessage("Поплавок упал мимо воды — перезабросьте", 1.8f);
                            ResetFishing(false);
                        }
                    }
                    break;

                case FishingState.Waiting:
                    UpdateWaiting(dt);
                    break;

                case FishingState.Biting:
                    if (stateTimer > biteWindow)
                    {
                        SetMessage("Рыба сошла с крючка...", 1.5f);
                        EnterWaiting();
                    }
                    break;

                case FishingState.Hooked:
                    UpdateFight(dt);
                    break;

                case FishingState.Caught:
                    if (stateTimer > 4.2f)
                    {
                        ResetFishing(true);
                    }
                    break;
            }

            AnimateRod(dt);
            if (messageTimer > 0f) messageTimer -= dt;
        }

        private void UpdateWaiting(float dt)
        {
            if (nibbleFxTimer > 0f)
            {
                nibbleFxTimer -= dt;
                if (nibbleFxTimer <= 0f && bobber != null) bobber.SetNibbling(false);
            }

            if (jigTimer > 0f)
            {
                jigTimer -= dt;
                if (jigTimer <= 0f && bobber != null) bobber.SetBiting(false);
            }

            // Small false taps make the bobber look alive and tell the player
            // to keep watching before the real strike.
            nibbleTimer -= dt;
            if (nibbleTimer <= 0f)
            {
                nibbleTimer = UnityEngine.Random.Range(1.3f, 3.6f);
                if (biteTimer > 0.9f && bobber != null)
                {
                    bobber.SetNibbling(true);
                    nibbleFxTimer = 0.24f;
                    AudioManager.Instance?.PlaySFX3D("fish_nibble", GetBobberSoundPosition(), 0.32f, 16f);
                    RuntimeFX.SpawnWaterRipple(GetBobberSoundPosition(), 0.55f);
                }
            }

            biteTimer -= dt;
            if (biteTimer <= 0f)
            {
                StartBite();
            }
        }

        private void StartBite()
        {
            state = FishingState.Biting;
            stateTimer = 0f;
            if (bobber != null)
            {
                bobber.SetNibbling(false);
                bobber.SetBiting(true);
            }

            Vector3 pos = GetBobberSoundPosition();
            AudioManager.Instance?.PlaySFX3D("fish_bite", pos, 1.0f, 45.0f);
            RuntimeFX.SpawnSplash(pos, 0.55f);
            RuntimeFX.SpawnWaterRipple(pos, 1.15f);
        }

        public void PrimaryDown()
        {
            switch (state)
            {
                case FishingState.Idle:
                    if (!TryGetWaterAimPoint(out _))
                    {
                        SetMessage("Наведите удилище на воду", 1.6f);
                        AudioManager.Instance?.PlaySFX2D("swing", 0.25f);
                        return;
                    }
                    state = FishingState.Charging;
                    charge = 0f;
                    stateTimer = 0f;
                    break;

                case FishingState.Biting:
                    HookFish();
                    break;

                case FishingState.Waiting:
                    // Clicking early just jigs the bobber a little and can
                    // coax a nearby fish into taking the bait sooner.
                    if (bobber != null)
                    {
                        bobber.SetBiting(true);
                        jigTimer = 0.35f;
                        biteTimer = Mathf.Min(biteTimer, 1.2f);
                        AudioManager.Instance?.PlaySFX3D("fish_nibble", GetBobberSoundPosition(), 0.35f, 16f);
                        RuntimeFX.SpawnWaterRipple(GetBobberSoundPosition(), 0.7f);
                    }
                    break;

                case FishingState.Hooked:
                    reeling = true;
                    break;

                case FishingState.Caught:
                    ResetFishing(true);
                    break;
            }
        }

        public void PrimaryUp()
        {
            switch (state)
            {
                case FishingState.Charging:
                    if (!TryGetWaterAimPoint(out _))
                    {
                        state = FishingState.Idle;
                        charge = 0f;
                        SetMessage("Поплавок не попадает в воду", 1.6f);
                        break;
                    }
                    CastBobber(charge);
                    break;

                case FishingState.Hooked:
                    reeling = false;
                    break;
            }
        }

        public void PrimaryHold(bool held)
        {
            if (state == FishingState.Hooked) reeling = held;
        }

        /// <summary>
        /// Returns true only when the camera is actually pointed at the river
        /// surface with a clear line of sight. This prevents casts into the
        /// ground, the pier deck or a nearby wall.
        /// </summary>
        public bool TryGetWaterAimPoint(out Vector3 waterPoint)
        {
            waterPoint = Vector3.zero;

            if (playerCamera == null) playerCamera = Camera.main;
            var water = RiverWaterVolume.Instance;
            if (playerCamera == null || water == null) return false;

            Vector3 origin = playerCamera.transform.position;
            Vector3 direction = playerCamera.transform.forward;
            if (direction.y > -0.035f) return false;
            if (origin.y <= water.WaterLevel + 0.1f) return false;

            float distance = (water.WaterLevel - origin.y) / direction.y;
            if (distance < 2.0f || distance > maxWaterAimDistance) return false;

            Vector3 target = origin + direction * distance;
            if (!water.TryGetSurface(target, out float surfaceY)) return false;

            // The water ribbon has no collider, so any physics hit before the
            // water plane means something solid is blocking the cast.
            int mask = ~((1 << 2) | (1 << 7));
            if (Physics.Raycast(origin, direction, out _, Mathf.Max(0.1f, distance - 0.25f), mask,
                    QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            waterPoint = new Vector3(target.x, surfaceY, target.z);
            return true;
        }

        private void CastBobber(float power)
        {
            if (playerCamera == null) playerCamera = Camera.main;
            if (playerCamera == null) return;

            Vector3 origin = rodTip != null ? rodTip.position : transform.position + transform.forward * 1.6f;
            Vector3 direction = playerCamera.transform.forward;
            float speed = Mathf.Lerp(minCastSpeed, maxCastSpeed, power);
            float lift = Mathf.Lerp(minCastLift, maxCastLift, power);
            Vector3 velocity = direction * speed + Vector3.up * lift;

            if (bobber != null) Destroy(bobber.gameObject);
            bobber = CreateBobber(origin);
            bobber.Launch(origin, velocity);

            state = FishingState.Casting;
            stateTimer = 0f;
            charge = 0f;
            GameEvents.TriggerWeaponAction(WeaponAction.FishingCast, 0.7f + power * 0.5f);

            AudioManager.Instance?.PlaySFX3D("fishing_cast", origin, 0.8f, 30.0f);
        }

        private void EnterWaiting()
        {
            state = FishingState.Waiting;
            stateTimer = 0f;

            waitingNearSchool = bobber != null &&
                                RiverFishSchool.TryGetNearestSchool(bobber.Position, schoolBiteRadius, out _);

            float delay = UnityEngine.Random.Range(biteDelayRange.x, biteDelayRange.y);
            biteTimer = delay * GetBiteDelayModifier();
            nibbleTimer = UnityEngine.Random.Range(0.8f, 2.2f);

            if (bobber != null)
            {
                bobber.SetBiting(false);
                bobber.SetNibbling(false);
            }
        }

        private float GetBiteDelayModifier()
        {
            float modifier = 1f;

            if (waitingNearSchool) modifier *= 0.65f;

            TimeManager time = TimeManager.Instance;
            if (time != null)
            {
                if (time.CurrentPhase == DayPhase.DAWN || time.CurrentPhase == DayPhase.DUSK)
                    modifier *= 0.82f;
                else if (time.CurrentPhase == DayPhase.NIGHT)
                    modifier *= 1.06f;
            }

            WeatherManager weather = WeatherManager.Instance;
            if (weather != null)
            {
                float rain = weather.RainIntensity;
                if (rain > 0.15f) modifier *= Mathf.Lerp(1f, 0.72f, Mathf.Clamp01(rain * 1.4f));
            }

            if (bobber != null && WorldZoneManager.Instance != null &&
                WorldZoneManager.Instance.GetZoneAtPosition(bobber.Position) == ZoneType.SouthFishingPier)
            {
                modifier *= 0.85f;
            }

            return Mathf.Clamp(modifier, 0.45f, 1.25f);
        }

        private void HookFish()
        {
            if (bobber == null) return;

            hookedSpecies = RollSpecies();
            float sizeRoll = Mathf.Pow(UnityEngine.Random.value, 1.7f);
            hookedWeight = Mathf.Lerp(hookedSpecies.minWeight, hookedSpecies.maxWeight, sizeRoll);
            hookedStrength = hookedSpecies.strength * Mathf.Lerp(0.85f, 1.18f, sizeRoll);

            state = FishingState.Hooked;
            stateTimer = 0f;
            hookedStartTime = Time.time;
            reelProgress = 0.06f;
            tension = 0.30f;
            fishStamina = 1f;
            reeling = false;
            struggling = false;
            struggleTimer = UnityEngine.Random.Range(0.9f, 1.7f);
            jumpTimer = UnityEngine.Random.Range(1.3f, 2.8f);
            snapTimer = 0f;
            reelAudioTimer = 0f;

            if (bobber != null)
            {
                bobber.SetBiting(false);
                bobber.SetNibbling(false);
                bobber.SetFighting(true);
            }

            Vector3 pos = GetBobberSoundPosition();
            AudioManager.Instance?.PlaySFX3D("fish_hook", pos, 1.0f, 40.0f);
            RuntimeFX.SpawnSplash(pos, 0.85f);
            RuntimeFX.SpawnWaterRipple(pos, 1.3f);
        }

        private FishSpecies RollSpecies()
        {
            EnsureSpecies();

            TimeManager time = TimeManager.Instance;
            WeatherManager weather = WeatherManager.Instance;
            bool night = time != null && time.CurrentPhase == DayPhase.NIGHT;
            float rain = weather != null ? Mathf.Clamp01(weather.RainIntensity) : 0f;

            float total = 0f;
            for (int i = 0; i < species.Count; i++)
            {
                total += GetSpeciesWeight(species[i], night, rain);
            }

            float roll = UnityEngine.Random.value * Mathf.Max(0.001f, total);
            for (int i = 0; i < species.Count; i++)
            {
                roll -= GetSpeciesWeight(species[i], night, rain);
                if (roll <= 0f) return species[i];
            }

            return species[0];
        }

        private float GetSpeciesWeight(FishSpecies fish, bool night, float rain)
        {
            if (fish == null) return 0f;

            float weight = Mathf.Max(0.01f, fish.baseWeight);
            if (night) weight *= Mathf.Max(0.05f, fish.nightBonus);
            if (rain > 0.15f) weight *= Mathf.Lerp(1f, Mathf.Max(0.05f, fish.rainBonus), rain);
            if (waitingNearSchool) weight *= Mathf.Max(0.05f, fish.schoolBonus);
            return weight;
        }

        private void UpdateFight(float dt)
        {
            if (bobber == null)
            {
                ResetFishing(false);
                return;
            }

            float strength = Mathf.Max(0.6f, hookedStrength);

            // Fish alternates between calm and struggle bursts. Struggles raise
            // tension quickly and slow the reel, so the player must pump LMB.
            struggleTimer -= dt;
            if (struggleTimer <= 0f)
            {
                struggling = !struggling;
                if (struggling)
                {
                    struggleTimer = UnityEngine.Random.Range(0.45f, 0.95f) * Mathf.Lerp(0.8f, 1.15f, fishStamina);
                    PlayStruggleBurst();
                }
                else
                {
                    struggleTimer = UnityEngine.Random.Range(0.85f, 1.8f) * Mathf.Lerp(1.2f, 0.7f, fishStamina);
                }
            }

            jumpTimer -= dt;
            if (jumpTimer <= 0f && bobber.InWater)
            {
                jumpTimer = UnityEngine.Random.Range(1.3f, 3.2f);
                bobber.Jump(UnityEngine.Random.Range(1.1f, 2.4f));
                Vector3 jumpPos = GetBobberSoundPosition();
                RuntimeFX.SpawnSplash(jumpPos, 0.75f);
                RuntimeFX.SpawnWaterRipple(jumpPos, 1.4f);
                AudioManager.Instance?.PlaySFX3D("splash", jumpPos, 0.55f, 28f);
            }

            if (reeling)
            {
                tension += tensionRiseRate * strength * dt * (struggling ? 1.65f : 1f);
                float strain = 1f - Mathf.Clamp01((tension - 0.72f) * 2.5f) * 0.45f;
                float staminaBoost = 1f + (1f - fishStamina) * 0.55f;
                reelProgress += reelSpeed * dt * (struggling ? 0.5f : 1f) * strain * staminaBoost;
                fishStamina = Mathf.Max(0f, fishStamina - fishStaminaDrain * dt * (struggling ? 1.35f : 1f));

                reelAudioTimer -= dt;
                if (reelAudioTimer <= 0f)
                {
                    reelAudioTimer = 0.11f;
                    AudioManager.Instance?.PlaySFX3D("fishing_reel", GetBobberSoundPosition(), 0.11f, 16f);
                }
            }
            else
            {
                tension -= tensionFallRate * dt;
                float slack = tension < safeTensionMin ? 1.6f : 1f;
                reelProgress -= slackReelLoss * dt * slack;
                fishStamina = Mathf.Min(1f, fishStamina + fishStaminaRecovery * dt);
                reelAudioTimer = 0f;
            }

            tension = Mathf.Clamp01(tension);
            reelProgress = Mathf.Clamp01(reelProgress);

            if (tension >= 0.995f)
            {
                snapTimer += dt;
                if (snapTimer > tensionSnapGrace)
                {
                    LineSnaps();
                    return;
                }
            }
            else
            {
                snapTimer = 0f;
            }

            bobber.PlayHookedWobble(tension, struggling);

            Vector3 target = rodTip != null ? rodTip.position : transform.position;
            bobber.PullTowards(target, dt * (reeling ? 0.9f : 0.35f));

            if (reelProgress >= 1f)
            {
                CatchFish();
                return;
            }

            if (reelProgress <= 0f && Time.time - hookedStartTime > 5f)
            {
                SetMessage("Леска ослабла — рыба сорвалась!", 1.9f);
                AudioManager.Instance?.PlaySFX3D("line_snap", GetBobberSoundPosition(), 0.6f, 28f);
                ResetFishing(true);
                return;
            }

            if (Time.time - hookedStartTime > fightTimeout)
            {
                SetMessage("Рыба ушла...", 1.7f);
                ResetFishing(true);
            }
        }

        private void PlayStruggleBurst()
        {
            Vector3 pos = GetBobberSoundPosition();
            AudioManager.Instance?.PlaySFX3D("fish_struggle", pos, 0.55f, 30f);
            RuntimeFX.SpawnWaterRipple(pos, 1.25f, new Color(0.88f, 0.94f, 0.96f));

            if (splashCooldown <= 0f)
            {
                splashCooldown = 0.5f;
                RuntimeFX.SpawnSplash(pos, 0.5f);
            }
        }

        private void LineSnaps()
        {
            Vector3 pos = GetBobberSoundPosition();
            SetMessage("Леска не выдержала — рыба ушла!", 2.2f);
            AudioManager.Instance?.PlaySFX3D("line_snap", pos, 1.0f, 38f);
            AudioManager.Instance?.PlaySFX3D("splash", pos, 0.5f, 24f);
            RuntimeFX.SpawnSplash(pos, 0.5f);
            RuntimeFX.SpawnWaterRipple(pos, 1.0f);
            ResetFishing(true);
        }

        private void CatchFish()
        {
            state = FishingState.Caught;
            stateTimer = 0f;
            reeling = false;

            float maxWeight = hookedSpecies != null ? hookedSpecies.maxWeight : hookedWeight;
            string recordKey = "FishRecord_" + (hookedSpecies != null ? hookedSpecies.id : "unknown");
            previousRecord = PlayerPrefs.GetFloat(recordKey, 0f);
            catchRecord = hookedWeight > previousRecord + 0.001f;
            if (catchRecord)
            {
                PlayerPrefs.SetFloat(recordKey, hookedWeight);
                PlayerPrefs.Save();
            }

            catchXp = Mathf.Max(6, Mathf.RoundToInt(hookedWeight * (hookedSpecies != null ? hookedSpecies.experiencePerKg : 10f)));
            if (catchRecord) catchXp += 12;

            message = "РЫБА ПОЙМАНА!";
            messageTimer = 4.0f;
            GameEvents.TriggerWeaponAction(WeaponAction.FishingCatch, 1f);

            if (EconomyManager.Instance != null)
            {
                EconomyManager.Instance.AddResource(ResourceType.Fish, 1);
            }

            if (ProgressionManager.Instance != null)
            {
                ProgressionManager.Instance.AddExperience(catchXp, "fishing:" + (hookedSpecies != null ? hookedSpecies.id : "fish"));
            }

            string speciesId = hookedSpecies != null ? hookedSpecies.id : "fish";
            GameSignals.Emit("fish.caught", hookedWeight);
            GameSignals.Emit($"fish.caught.{GameSignals.NormalizeId(speciesId)}", hookedWeight);
            if (catchRecord && hookedWeight >= maxWeight * 0.8f)
            {
                GameSignals.Emit("fish.trophy", hookedWeight);
            }

            Vector3 pos = GetBobberSoundPosition();
            RuntimeFX.SpawnSplash(pos, 1.35f);
            RuntimeFX.SpawnWaterRipple(pos, 1.9f, new Color(0.86f, 0.95f, 0.98f));

            float sizeRatio = hookedSpecies != null
                ? Mathf.InverseLerp(hookedSpecies.minWeight, hookedSpecies.maxWeight, hookedWeight)
                : 0.5f;
            Color fishTint = hookedSpecies != null ? hookedSpecies.tint : new Color(0.7f, 0.8f, 0.82f);
            RuntimeFX.SpawnCatchFish(pos, fishTint, Mathf.Lerp(0.8f, 1.55f, sizeRatio));

            AudioManager.Instance?.PlaySFX3D("fish_catch", pos, 1.0f, 45f);
            if (catchRecord)
            {
                AudioManager.Instance?.PlaySFX2D("fish_trophy", 0.65f);
            }

            if (bobber != null)
            {
                bobber.SetFighting(false);
                bobber.SetBiting(false);
                bobber.SetNibbling(false);
                bobber.StartCoroutine(bobber.DespawnAfter(1.2f));
                bobber = null;
            }
            if (fishingLine != null) fishingLine.enabled = false;
        }

        private void ResetFishing(bool playSound)
        {
            state = FishingState.Idle;
            charge = 0f;
            reelProgress = 0f;
            reeling = false;
            biteTimer = 0f;
            jigTimer = 0f;
            nibbleTimer = 0f;
            nibbleFxTimer = 0f;
            stateTimer = 0f;
            tension = 0f;
            fishStamina = 1f;
            struggling = false;
            snapTimer = 0f;
            reelAudioTimer = 0f;
            splashCooldown = 0f;
            lineHot = false;

            if (bobber != null)
            {
                bobber.SetFighting(false);
                Destroy(bobber.gameObject);
                bobber = null;
            }
            if (weaponModel != null)
            {
                weaponModel.localPosition = restLocalPosition;
                weaponModel.localRotation = Quaternion.Euler(restLocalEuler);
            }
        }

        private void AnimateRod(float dt)
        {
            if (weaponModel == null) return;

            Vector3 targetPos = restLocalPosition;
            Vector3 targetEuler = restLocalEuler;
            float lerp = 10f;
            float time = Time.time;

            switch (state)
            {
                case FishingState.Charging:
                    targetPos += new Vector3(-0.06f, -0.05f, -0.16f) * charge;
                    targetEuler += new Vector3(-24f, 8f, -6f) * charge;
                    lerp = 12f;
                    break;

                case FishingState.Casting:
                    targetPos += new Vector3(0.04f, 0.03f, 0.24f);
                    targetEuler += new Vector3(24f, -10f, 8f);
                    lerp = 16f;
                    break;

                case FishingState.Waiting:
                    float nibbleShake = nibbleFxTimer > 0f ? 1.6f : 0f;
                    targetPos += new Vector3(0.02f, Mathf.Sin(time * 1.4f) * 0.006f, 0.12f);
                    targetEuler += new Vector3(10f + Mathf.Sin(time * 30f) * nibbleShake,
                        -4f, 3f + Mathf.Sin(time * 26f) * nibbleShake);
                    break;

                case FishingState.Biting:
                    targetPos += new Vector3(0.01f, -0.02f, 0.10f);
                    targetEuler += new Vector3(8f + Mathf.Sin(time * 34f) * 4f,
                        -4f, 3f + Mathf.Sin(time * 30f) * 5f);
                    lerp = 14f;
                    break;

                case FishingState.Hooked:
                    float shake = struggling ? Mathf.Sin(time * 42f) * 3.2f : Mathf.Sin(time * 12f) * 1.1f;
                    float bend = Mathf.Lerp(0f, 1f, tension);
                    targetPos += new Vector3(-0.05f - bend * 0.03f, -0.04f, -0.06f + reelProgress * 0.08f);
                    targetEuler += new Vector3(-12f - bend * 18f + shake, 6f, -8f + shake * 0.6f);
                    lerp = 9f;
                    break;

                case FishingState.Caught:
                    targetPos += new Vector3(0.03f, 0.13f, 0.05f);
                    targetEuler += new Vector3(32f, -8f, -4f);
                    lerp = 8f;
                    break;
            }

            weaponModel.localPosition = Vector3.Lerp(weaponModel.localPosition, targetPos, dt * lerp);
            weaponModel.localRotation = Quaternion.Slerp(weaponModel.localRotation, Quaternion.Euler(targetEuler), dt * lerp);
        }

        private void LateUpdate()
        {
            if (fishingLine == null) return;

            bool visible = bobber != null && state != FishingState.Idle && state != FishingState.Charging && state != FishingState.Caught;
            fishingLine.enabled = visible;
            if (!visible) return;

            Vector3 start = rodTip != null ? rodTip.position : transform.position + transform.forward * 1.7f;
            Vector3 end = bobber.Position;

            float sag;
            float shake;
            switch (state)
            {
                case FishingState.Casting:
                    sag = 0.08f;
                    shake = 0f;
                    break;
                case FishingState.Waiting:
                    sag = 0.42f;
                    shake = 0.008f;
                    break;
                case FishingState.Biting:
                    sag = 0.28f;
                    shake = 0.035f;
                    break;
                case FishingState.Hooked:
                    sag = Mathf.Lerp(0.44f, 0.02f, tension);
                    shake = struggling ? 0.06f : 0.012f;
                    break;
                default:
                    sag = 0.15f;
                    shake = 0f;
                    break;
            }

            const int points = 16;
            fishingLine.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                float t = i / (float)(points - 1);
                Vector3 p = Vector3.Lerp(start, end, t);
                p.y -= Mathf.Sin(t * Mathf.PI) * sag;
                float envelope = Mathf.Sin(t * Mathf.PI);
                p.x += Mathf.Sin(Time.time * 22f + t * 9f) * shake * envelope;
                p.z += Mathf.Cos(Time.time * 19f + t * 7f) * shake * envelope * 0.7f;
                fishingLine.SetPosition(i, p);
            }

            bool hot = state == FishingState.Hooked && tension > 0.82f;
            if (hot != lineHot)
            {
                lineHot = hot;
                Color startColor = hot ? new Color(1f, 0.55f, 0.28f, 0.95f) : new Color(0.86f, 0.88f, 0.82f, 0.85f);
                Color endColor = hot ? new Color(1f, 0.78f, 0.55f, 0.75f) : new Color(0.72f, 0.76f, 0.70f, 0.45f);
                fishingLine.startColor = startColor;
                fishingLine.endColor = endColor;
            }
        }

        private FishingBobber CreateBobber(Vector3 position)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "FishingBobber";
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.16f;

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                if (bobberMaterial == null)
                {
                    Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                    if (shader == null) shader = Shader.Find("Standard");
                    bobberMaterial = new Material(shader) { name = "RuntimeBobber" };
                    bobberMaterial.SetColor("_BaseColor", new Color(0.92f, 0.12f, 0.08f));
                    bobberMaterial.SetColor("_Color", new Color(0.92f, 0.12f, 0.08f));
                }
                renderer.sharedMaterial = bobberMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            return go.AddComponent<FishingBobber>();
        }

        private void EnsureLine()
        {
            if (fishingLine != null) return;

            GameObject lineGo = new GameObject("FishingLine");
            lineGo.transform.SetParent(transform, false);
            fishingLine = lineGo.AddComponent<LineRenderer>();
            fishingLine.useWorldSpace = true;
            fishingLine.positionCount = 16;
            fishingLine.startWidth = 0.007f;
            fishingLine.endWidth = 0.004f;

            if (lineMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                lineMaterial = new Material(shader) { name = "RuntimeFishingLine" };
            }
            fishingLine.material = lineMaterial;
            fishingLine.startColor = new Color(0.86f, 0.88f, 0.82f, 0.85f);
            fishingLine.endColor = new Color(0.72f, 0.76f, 0.70f, 0.45f);
            fishingLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fishingLine.receiveShadows = false;
            fishingLine.enabled = false;
        }

        private Vector3 GetBobberSoundPosition()
        {
            return bobber != null ? bobber.Position : transform.position + transform.forward * 8f;
        }

        private void SetMessage(string text, float duration)
        {
            message = text;
            messageTimer = duration;
        }

        private string GetStatusText()
        {
            switch (state)
            {
                case FishingState.Charging: return "Заброс...";
                case FishingState.Casting: return "Поплавок в полёте";
                case FishingState.Waiting: return "Ждём поклёвку";
                case FishingState.Biting: return "ПОКЛЁВКА!";
                case FishingState.Hooked: return "Вываживание";
                case FishingState.Caught: return "Рыба поймана";
                default: return string.Empty;
            }
        }

        #region Fishing GUI

        private void EnsureGui()
        {
            if (whiteTexture == null)
            {
                whiteTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                whiteTexture.SetPixel(0, 0, Color.white);
                whiteTexture.Apply(false, true);
                whiteTexture.hideFlags = HideFlags.DontSave;
            }

            if (promptStyle != null) return;

            promptStyle = MakeLabelStyle(17, FontStyle.Bold, new Color(0.95f, 0.94f, 0.85f));
            hintStyle = MakeLabelStyle(14, FontStyle.Normal, new Color(0.76f, 0.84f, 0.82f));
            bigStyle = MakeLabelStyle(30, FontStyle.Bold, new Color(1f, 0.85f, 0.35f));
            titleStyle = MakeLabelStyle(13, FontStyle.Bold, new Color(0.55f, 0.80f, 0.82f));
            cardTitleStyle = MakeLabelStyle(18, FontStyle.Bold, new Color(0.55f, 0.85f, 0.78f));
            cardSpeciesStyle = MakeLabelStyle(34, FontStyle.Bold, Color.white);
            cardDetailStyle = MakeLabelStyle(18, FontStyle.Normal, new Color(0.92f, 0.90f, 0.80f));
        }

        private static GUIStyle MakeLabelStyle(int fontSize, FontStyle fontStyle, Color color)
        {
            var style = new GUIStyle
            {
                font = GUI.skin.label.font,
                fontSize = fontSize,
                fontStyle = fontStyle,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                richText = true
            };

            // Assign the state colour after construction: assigning a fresh
            // GUIStyleState inside the initializer is ignored on some IMGUI
            // skin reloads and leaves the text black.
            style.normal.textColor = color;
            return style;
        }

        private void OnGUI()
        {
            if (weaponManager != null && weaponManager.ActiveSlot != PlayerWeaponManager.SlotFishingRod) return;
            if (state == FishingState.Idle && messageTimer <= 0f) return;

            EnsureGui();

            // Keep the alignment explicit: Unity can rebuild the IMGUI skin
            // between play sessions, and the fishing panel must stay centred.
            promptStyle.alignment = TextAnchor.MiddleCenter;
            hintStyle.alignment = TextAnchor.MiddleCenter;
            bigStyle.alignment = TextAnchor.MiddleCenter;
            titleStyle.alignment = TextAnchor.MiddleCenter;
            cardTitleStyle.alignment = TextAnchor.MiddleCenter;
            cardSpeciesStyle.alignment = TextAnchor.MiddleCenter;
            cardDetailStyle.alignment = TextAnchor.MiddleCenter;

            promptStyle.normal.textColor = new Color(0.95f, 0.94f, 0.85f);
            hintStyle.normal.textColor = new Color(0.76f, 0.84f, 0.82f);
            titleStyle.normal.textColor = new Color(0.55f, 0.80f, 0.82f);
            cardTitleStyle.normal.textColor = new Color(0.55f, 0.85f, 0.78f);
            cardDetailStyle.normal.textColor = new Color(0.90f, 0.88f, 0.78f);

            GUI.depth = -1000;

            float centerX = Screen.width * 0.5f;

            if (state == FishingState.Caught)
            {
                DrawCatchCard(centerX);
                return;
            }

            float y = Screen.height - 270f;
            Rect panel = new Rect(centerX - 250f, y - 14f, 500f, 118f);
            DrawRect(panel, new Color(0.025f, 0.055f, 0.06f, 0.78f));
            DrawRect(new Rect(panel.x, panel.y, 3f, panel.height), new Color(0.32f, 0.70f, 0.66f, 0.9f));

            string status = messageTimer > 0f ? message : GetStatusText();
            if (state != FishingState.Biting)
            {
                GUI.Label(new Rect(centerX - 230f, y, 460f, 28f), status, promptStyle);
            }

            switch (state)
            {
                case FishingState.Charging:
                    DrawBar(new Rect(centerX - 130f, y + 34f, 260f, 10f), charge, new Color(0.35f, 0.75f, 0.95f));
                    GUI.Label(new Rect(centerX - 230f, y + 50f, 460f, 22f),
                        "Отпустите ЛКМ — заброс", hintStyle);
                    break;

                case FishingState.Waiting:
                    string waitingHint;
                    if (nibbleFxTimer > 0f) waitingHint = "Поплавок дёрнулся — не спешите...";
                    else if (waitingNearSchool) waitingHint = "Рыба рядом — не зевайте!";
                    else waitingHint = "ЛКМ — поддразнить поплавок";
                    GUI.Label(new Rect(centerX - 230f, y + 34f, 460f, 22f), waitingHint, hintStyle);
                    break;

                case FishingState.Biting:
                    float pulse = 0.75f + Mathf.Sin(Time.unscaledTime * 18f) * 0.25f;
                    bigStyle.normal.textColor = new Color(1f, 0.80f, 0.28f, pulse);
                    GUI.Label(new Rect(centerX - 230f, y - 4f, 460f, 44f), "ПОКЛЁВКА!", bigStyle);
                    float left = Mathf.Clamp01(1f - stateTimer / Mathf.Max(0.1f, biteWindow));
                    DrawBar(new Rect(centerX - 130f, y + 42f, 260f, 10f), left, new Color(1f, 0.62f, 0.20f));
                    GUI.Label(new Rect(centerX - 230f, y + 58f, 460f, 22f),
                        "ЛКМ — подсечь!", hintStyle);
                    break;

                case FishingState.Hooked:
                    DrawTensionBar(new Rect(centerX - 150f, y + 32f, 300f, 16f), tension);
                    DrawBar(new Rect(centerX - 150f, y + 56f, 300f, 8f), reelProgress,
                        new Color(0.95f, 0.70f, 0.25f));

                    string tip;
                    if (tension >= 0.94f) tip = "ЛЕСКА НА ПРЕДЕЛЕ! Отпустите ЛКМ";
                    else if (tension < safeTensionMin) tip = "Слабина — подматывайте ЛКМ";
                    else if (struggling) tip = "Рыба бьётся! Отпустите и снова тяните";
                    else if (fishStamina < 0.25f) tip = "Рыба устала — тащите к берегу!";
                    else tip = "Держите леску в зелёной зоне";

                    hintStyle.normal.textColor = tension >= 0.94f
                        ? new Color(1f, 0.55f, 0.35f)
                        : new Color(0.76f, 0.84f, 0.82f);
                    GUI.Label(new Rect(centerX - 230f, y + 72f, 460f, 22f), tip, hintStyle);
                    break;
            }
        }

        private void DrawCatchCard(float centerX)
        {
            float cardWidth = 430f;
            float cardHeight = 214f;
            float x = centerX - cardWidth * 0.5f;

            // Keep the card clear of the quest tracker in the top-right corner.
            float safeRightX = Screen.width - 390f - cardWidth;
            x = Mathf.Max(16f, Mathf.Min(x, safeRightX));
            float y = Screen.height * 0.26f;

            DrawRect(new Rect(x, y, cardWidth, cardHeight), new Color(0.025f, 0.05f, 0.055f, 0.92f));
            DrawRect(new Rect(x, y, cardWidth, 3f), new Color(0.95f, 0.72f, 0.30f, 0.95f));
            DrawRect(new Rect(x + 16f, y + 18f, 4f, cardHeight - 36f), new Color(0.30f, 0.62f, 0.56f, 0.9f));

            GUI.Label(new Rect(x + 30f, y + 14f, cardWidth - 60f, 24f), "РЫБА ПОЙМАНА", cardTitleStyle);

            FishSpecies fish = hookedSpecies;
            string displayName = fish != null ? fish.displayName : "Рыба";
            Color speciesColor = fish != null ? fish.tint : Color.white;
            speciesColor.a = 1f;
            cardSpeciesStyle.normal.textColor = speciesColor;
            GUI.Label(new Rect(x + 30f, y + 36f, cardWidth - 60f, 46f), displayName, cardSpeciesStyle);

            GUI.Label(new Rect(x + 30f, y + 84f, cardWidth - 60f, 26f),
                $"{hookedWeight:0.00} кг", cardDetailStyle);

            float recordLineY = y + 112f;
            if (catchRecord)
            {
                cardDetailStyle.normal.textColor = new Color(1f, 0.78f, 0.32f);
                string recordText = previousRecord > 0.001f
                    ? $"НОВЫЙ РЕКОРД · было {previousRecord:0.00} кг"
                    : "ПЕРВАЯ РЫБА ЭТОГО ВИДА";
                GUI.Label(new Rect(x + 30f, recordLineY, cardWidth - 60f, 24f), recordText, cardDetailStyle);
            }
            else
            {
                cardDetailStyle.normal.textColor = new Color(0.72f, 0.80f, 0.78f);
                GUI.Label(new Rect(x + 30f, recordLineY, cardWidth - 60f, 24f),
                    $"Рекорд: {previousRecord:0.00} кг", cardDetailStyle);
            }

            cardDetailStyle.normal.textColor = new Color(0.90f, 0.88f, 0.78f);
            GUI.Label(new Rect(x + 30f, y + 140f, cardWidth - 60f, 24f),
                $"+1 рыба · +{catchXp} XP", cardDetailStyle);

            GUI.Label(new Rect(x + 30f, y + 176f, cardWidth - 60f, 22f),
                "ЛКМ — продолжить", hintStyle);
        }

        private void DrawBar(Rect rect, float fill, Color color)
        {
            DrawRect(rect, new Color(0f, 0f, 0f, 0.55f));
            float width = Mathf.Max(0f, rect.width - 2f) * Mathf.Clamp01(fill);
            if (width > 0f)
            {
                DrawRect(new Rect(rect.x + 1f, rect.y + 1f, width, rect.height - 2f), color);
            }
        }

        private void DrawTensionBar(Rect rect, float value)
        {
            DrawRect(rect, new Color(0f, 0f, 0f, 0.6f));

            float innerWidth = rect.width - 2f;
            DrawRect(new Rect(rect.x + 1f, rect.y + 1f, innerWidth, rect.height - 2f), new Color(0.15f, 0.17f, 0.16f, 1f));

            // Green safe band.
            float safeStart = rect.x + 1f + innerWidth * safeTensionMin;
            float safeWidth = innerWidth * (safeTensionMax - safeTensionMin);
            DrawRect(new Rect(safeStart, rect.y + 1f, safeWidth, rect.height - 2f), new Color(0.22f, 0.52f, 0.30f, 0.9f));

            Color fillColor;
            if (value >= 0.94f) fillColor = new Color(1f, 0.28f, 0.20f);
            else if (value > safeTensionMax) fillColor = new Color(0.98f, 0.62f, 0.22f);
            else if (value < safeTensionMin) fillColor = new Color(0.35f, 0.62f, 0.78f);
            else fillColor = new Color(0.55f, 0.88f, 0.48f);

            float fillWidth = innerWidth * Mathf.Clamp01(value);
            DrawRect(new Rect(rect.x + 1f, rect.y + 1f, fillWidth, rect.height - 2f), fillColor);

            float markerX = rect.x + 1f + innerWidth * Mathf.Clamp01(value);
            DrawRect(new Rect(markerX - 1f, rect.y - 2f, 3f, rect.height + 4f), Color.white);
        }

        private static void DrawRect(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = previous;
        }

        #endregion
    }
}
