using UnityEngine;
using Perimeter.Building;
using Perimeter.Core;
using Perimeter.Environment;
using Perimeter.Mobile;

namespace Perimeter.Player
{
    /// <summary>
    /// First-person player controller for Perimeter.
    /// Handles movement, sprint stamina drain, jump, slope speed/fatigue penalties,
    /// log carry speed reduction, footstep noise, and camera look.
    /// Freezes player inputs during Architect tablet mode and while dead/paused.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float walkSpeed = 4.0f;
        [SerializeField] private float sprintSpeed = 6.5f;
        [SerializeField] private float jumpVelocity = 4.8f;
        [SerializeField] private float gravity = 18.0f;

        [Header("Slopes")]
        [Tooltip("Extra ray length used to sample the ground normal under the player.")]
        [SerializeField] private float groundProbeDistance = 1.4f;
        [Tooltip("Speed multiplier when climbing the steepest slope (1 = no penalty).")]
        [Range(0.2f, 1f)]
        [SerializeField] private float uphillSpeedMultiplier = 0.55f;
        [SerializeField] private float slopeStaminaDrain = 7.0f;

        [Header("Look")]
        [SerializeField] private Transform headTransform;
        [SerializeField] private float mouseSensitivity = 2.0f;
        [SerializeField] private float minPitchDeg = -85.0f;
        [SerializeField] private float maxPitchDeg = 85.0f;

        [Header("Footsteps & Noise")]
        [SerializeField] private float walkStepDistance = 2.6f;
        [SerializeField] private float sprintStepDistance = 1.8f;
        [SerializeField] private float walkNoiseRadius = 9.0f;
        [SerializeField] private float sprintNoiseRadius = 17.0f;
        [SerializeField] private float carriedLogNoiseMultiplier = 1.25f;

        [Header("Swimming")]
        [SerializeField] private float swimSpeed = 3.0f;
        [SerializeField] private float swimFastSpeed = 4.4f;
        [SerializeField] private float swimVerticalSpeed = 2.2f;
        [Tooltip("How far the feet sit below the surface while floating.")]
        [SerializeField] private float surfaceFloatOffset = 1.45f;
        [SerializeField] private float enterWaterDepth = 0.8f;
        [SerializeField] private float exitWaterDepth = 0.55f;

        [Header("References")]
        [SerializeField] private PlayerStats stats;
        [SerializeField] private PlayerCarrier carrier;
        [SerializeField] private PlayerWeaponManager weaponManager;
        [SerializeField] private PlayerInteraction interaction;

        private CharacterController characterController;
        private Vector3 velocity;
        private float pitch = 0.0f;
        private bool isArchitectMode = false;
        private bool isSprinting = false;
        private bool isSwimming = false;
        private float waterSurfaceY = 0.0f;
        private bool wasGrounded = true;
        private bool hasStepReference = false;
        private Vector3 lastStepPosition;

        // Slope sampling is a ground raycast. It only needs to run a few times
        // per second because slopes and movement direction change slowly.
        private float cachedSlopeFactor;
        private float nextSlopeSampleTime;
        private const float SlopeSampleInterval = 0.12f;

        private ClimbableLadder activeLadder;
        private float climbT;

        public Transform HeadTransform => headTransform != null ? headTransform : transform;
        public bool IsArchitectMode => isArchitectMode;
        public bool IsSprinting => isSprinting;
        public bool IsSwimming => isSwimming;
        public bool IsClimbing => activeLadder != null;
        public bool IsMoving { get; private set; }

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            if (stats == null) stats = GetComponent<PlayerStats>();
            if (carrier == null) carrier = GetComponent<PlayerCarrier>();
            if (weaponManager == null) weaponManager = GetComponentInChildren<PlayerWeaponManager>();
            if (interaction == null) interaction = GetComponent<PlayerInteraction>();
        }

        private void Start()
        {
            Application.runInBackground = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            lastStepPosition = transform.position;
            hasStepReference = true;
        }

        private void OnEnable()
        {
            GameEvents.OnCameraModeChanged += HandleCameraModeChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnCameraModeChanged -= HandleCameraModeChanged;
        }

        private void HandleCameraModeChanged(CameraMode mode)
        {
            isArchitectMode = (mode == CameraMode.ARCHITECT);
            if (isArchitectMode)
            {
                CancelClimb();
                IsMoving = false;
                isSprinting = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void Update()
        {
            // Toggle Architect Tablet mode with [Tab] or [B] on desktop.
            if (PerimeterInput.IsDesktop &&
                (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.B)))
            {
                CameraMode newMode = isArchitectMode ? CameraMode.FPV : CameraMode.ARCHITECT;
                GameEvents.TriggerRequestModeSwitch(newMode);
            }

            if (isArchitectMode)
            {
                // Keep the body grounded even while the tablet freezes movement input.
                ApplyGravityOnly();
                return;
            }

            // Keep gravity authoritative while dead so the body settles on the ground.
            if (stats != null && stats.IsDead)
            {
                CancelClimb();
                IsMoving = false;
                isSprinting = false;
                ApplyGravityOnly();
                return;
            }

            HandleLook();

            if (activeLadder == null) TryEnterLadder();
            if (activeLadder != null)
            {
                HandleClimb();
                return;
            }

            UpdateWaterState();

            if (isSwimming)
            {
                HandleSwim();
            }
            else
            {
                HandleMovement();
            }

            // Periodic zone tracking
            if (WorldZoneManager.Instance != null && Time.frameCount % 30 == 0)
            {
                WorldZoneManager.Instance.UpdatePlayerPosition(transform.position);
            }
        }

        private void UpdateWaterState()
        {
            var water = RiverWaterVolume.Instance;
            bool inWater = water != null && water.TryGetSurface(transform.position, out waterSurfaceY);

            if (!isSwimming)
            {
                // Start swimming once the body is properly submerged, so walking
                // through the shallow edge does not snap the player into water.
                if (inWater && transform.position.y + enterWaterDepth < waterSurfaceY)
                {
                    EnterWater();
                }
            }
            else if (!inWater ||
                     (characterController.isGrounded &&
                      waterSurfaceY - transform.position.y < exitWaterDepth))
            {
                ExitWater();
            }
        }

        private void EnterWater()
        {
            isSwimming = true;
            velocity = Vector3.zero;
            isSprinting = false;
            IsMoving = false;
            hasStepReference = false;
        }

        private void ExitWater()
        {
            isSwimming = false;
            velocity = Vector3.zero;
        }

        #region Ladder Climbing

        /// <summary>Starts climbing the given ladder. Called by the ladder's [E] interaction.</summary>
        public void BeginClimb(ClimbableLadder ladder)
        {
            if (ladder == null || activeLadder != null || characterController == null) return;

            activeLadder = ladder;
            climbT = ladder.GetClimbT(transform.position);
            velocity = Vector3.zero;
            isSprinting = false;
            IsMoving = false;
            hasStepReference = false;

            // CharacterController does not handle vertical overlaps with the
            // deck edge gracefully, so move the body manually while climbing.
            characterController.enabled = false;
            transform.rotation = ladder.FacingRotation;
        }

        /// <summary>Walking into a ladder (W) starts the climb without needing [E].</summary>
        private void TryEnterLadder()
        {
            bool movingForward = PerimeterInput.IsMobile
                ? PerimeterInput.Move.y > 0.4f
                : Input.GetKey(KeyCode.W);
            if (!movingForward) return;

            ClimbableLadder ladder = ClimbableLadder.FindClosest(transform.position, 1.65f);
            if (ladder == null) return;

            // Only start from the lower half of the ladder. Descending from the
            // deck intentionally uses the [E] prompt so walking forwards on the
            // deck cannot make the player step off the edge.
            if (ladder.GetClimbT(transform.position) > 0.6f) return;

            Vector3 facing = ladder.FacingRotation * Vector3.forward;
            if (Vector3.Dot(transform.forward, facing) < 0.15f) return;

            BeginClimb(ladder);
        }

        private void HandleClimb()
        {
            if (activeLadder == null)
            {
                if (characterController != null) characterController.enabled = true;
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float vertical = GetMoveInput().y;

            if (ConsumeJumpPressed())
            {
                FinishClimb();
                return;
            }

            float climbRate = activeLadder.ClimbSpeed / activeLadder.Height;
            climbT = Mathf.Clamp01(climbT + vertical * climbRate * dt);

            // Keep the body at the ladder line. The view still rotates freely.
            transform.position = activeLadder.GetPoint(climbT);
            Quaternion face = activeLadder.FacingRotation;
            transform.rotation = Quaternion.Slerp(transform.rotation, face, dt * 10f);

            IsMoving = Mathf.Abs(vertical) > 0.01f;
            isSprinting = false;

            if (stats != null) stats.RegenerateStamina(dt * 0.35f);

            if (climbT >= 0.999f && vertical > 0f)
            {
                FinishClimb();
            }
            else if (climbT <= 0.001f && vertical < 0f)
            {
                FinishClimb();
            }
        }

        private void FinishClimb()
        {
            if (activeLadder == null) return;

            ClimbableLadder ladder = activeLadder;
            Vector3 exit = ladder.GetPoint(climbT);

            // Step onto the deck when reaching the top, otherwise step back
            // to the ground anchor in front of the ladder.
            if (climbT > 0.99f)
            {
                exit += ladder.FacingRotation * Vector3.forward * 0.30f;
            }

            activeLadder = null;
            transform.position = exit;
            velocity = Vector3.zero;
            if (characterController != null) characterController.enabled = true;
        }

        private void CancelClimb()
        {
            if (activeLadder == null) return;
            activeLadder = null;
            if (characterController != null) characterController.enabled = true;
        }

        #endregion

        private void HandleSwim()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector2 moveInput = GetMoveInput();
            float horizontal = moveInput.x;
            float vertical = moveInput.y;

            Vector3 cameraForward = HeadTransform.forward;
            Vector3 planarForward = new Vector3(cameraForward.x, 0f, cameraForward.z);
            if (planarForward.sqrMagnitude < 0.0001f) planarForward = transform.forward;
            planarForward.Normalize();

            // Swimming follows the view direction: look down and hold W to dive.
            Vector3 moveDirection = planarForward * vertical + transform.right * horizontal;
            moveDirection += Vector3.up * (cameraForward.y * vertical);
            if (moveDirection.sqrMagnitude > 1f) moveDirection.Normalize();

            bool sprintSwim = IsSprintHeld() && moveDirection.sqrMagnitude > 0.01f;
            float speed = sprintSwim ? swimFastSpeed : swimSpeed;

            float verticalInput = 0f;
            if (PerimeterInput.IsDesktop)
            {
                if (Input.GetKey(KeyCode.Space)) verticalInput += 1f;
                if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C)) verticalInput -= 1f;
            }

            Vector3 motion = moveDirection * speed;
            motion += Vector3.up * (verticalInput * swimVerticalSpeed);

            // Keep the head at the waterline unless the player actively dives.
            bool diving = verticalInput < 0f;
            if (!diving)
            {
                float floatFeetY = waterSurfaceY - surfaceFloatOffset;

                // Gentle buoyancy lifts the swimmer back towards the surface
                // when they are not holding the dive key.
                if (transform.position.y < floatFeetY - 0.05f)
                {
                    motion.y += 0.7f;
                }

                float nextFeetY = transform.position.y + motion.y * dt;
                if (nextFeetY > floatFeetY)
                {
                    motion.y = (floatFeetY - transform.position.y) / dt;
                }
            }

            characterController.Move(motion * dt);
            velocity.y = 0f;

            IsMoving = moveDirection.sqrMagnitude > 0.01f || Mathf.Abs(verticalInput) > 0.01f;
            isSprinting = false;

            if (stats != null)
            {
                stats.RegenerateStamina(dt * (IsMoving ? 0.3f : 0.6f));
            }

            hasStepReference = false;
        }

        private void HandleLook()
        {
            // Do not rotate the view while paused or while the cursor is free (menus/tablet).
            if (Time.timeScale <= 0f) return;
            if (PerimeterInput.IsDesktop && Cursor.lockState != CursorLockMode.Locked) return;

            float sens = SettingsManager.Instance != null ? SettingsManager.Instance.MouseSensitivity : mouseSensitivity;
            Vector2 look = PerimeterInput.ConsumeLook();
            float mouseX = look.x * sens;
            float mouseY = look.y * sens;

            transform.Rotate(Vector3.up * mouseX);

            pitch -= mouseY;
            pitch = Mathf.Clamp(pitch, minPitchDeg, maxPitchDeg);

            if (headTransform != null)
            {
                headTransform.localEulerAngles = new Vector3(pitch, 0f, 0f);
            }
        }

        private Vector2 GetMoveInput()
        {
            return PerimeterInput.Move;
        }

        private bool IsSprintHeld()
        {
            return PerimeterInput.SprintHeld;
        }

        private bool ConsumeJumpPressed()
        {
            return PerimeterInput.ConsumeJump();
        }

        private void HandleMovement()
        {
            float dt = Time.deltaTime;
            bool isGrounded = characterController.isGrounded;
            float fallSpeed = velocity.y;
            HandleLanding(isGrounded, fallSpeed);

            if (isGrounded && velocity.y < 0f)
            {
                velocity.y = -2.0f;
            }

            // Input direction
            Vector2 moveInput = GetMoveInput();
            float horizontal = moveInput.x;
            float vertical = moveInput.y;
            Vector3 inputDir = new Vector3(horizontal, 0f, vertical).normalized;

            int carriedLogs = EconomyManager.Instance != null ? EconomyManager.Instance.PlayerLogs : 0;
            bool isMoving = inputDir.sqrMagnitude > 0.05f;
            IsMoving = isMoving;

            // Sprinting logic
            bool wantsSprint = IsSprintHeld() && isMoving;
            bool canSprint = wantsSprint && stats != null && stats.CurrentStamina > 5.0f && carriedLogs == 0;
            isSprinting = canSprint;

            // Speed calculation
            float speed = isSprinting ? sprintSpeed : walkSpeed;

            // Weight penalty from carried logs (up to -45%)
            if (carriedLogs > 0)
            {
                speed *= Mathf.Max(0.5f, 1.0f - carriedLogs * 0.15f);
            }

            // Fatigue penalty
            if (stats != null && stats.Fatigue > 70f)
            {
                speed *= 0.7f;
            }

            // Slope penalty: slower and more tiring to climb.
            Vector3 moveDirection = transform.right * inputDir.x + transform.forward * inputDir.z;
            float slopeFactor = isMoving ? GetUphillFactorCached(moveDirection) : 0f;
            if (slopeFactor > 0f)
            {
                speed *= Mathf.Lerp(1f, uphillSpeedMultiplier, slopeFactor);
            }

            // Stamina drain or regen
            if (stats != null)
            {
                if (isSprinting)
                {
                    stats.ConsumeStamina(12.0f * dt);
                }
                else if (isMoving && slopeFactor > 0.05f)
                {
                    stats.ConsumeStamina(slopeStaminaDrain * slopeFactor * dt);
                    stats.RegenerateStamina(dt * 0.35f);
                }
                else
                {
                    stats.RegenerateStamina(dt);
                }
            }

            // Jump
            if (ConsumeJumpPressed() && isGrounded && carriedLogs <= 1)
            {
                velocity.y = jumpVelocity;
                if (stats != null) stats.ConsumeStamina(8.0f);
                GameEvents.TriggerNoiseEmitted(transform.position, walkNoiseRadius * 0.75f);
                GameEvents.TriggerPlayerJumped();
            }

            // Apply gravity
            velocity.y -= gravity * dt;

            // World movement
            Vector3 targetMove = moveDirection * speed;
            Vector3 move = targetMove + Vector3.up * velocity.y;

            characterController.Move(move * dt);

            HandleFootsteps(isGrounded, isMoving, carriedLogs);
            wasGrounded = isGrounded;
        }

        private void ApplyGravityOnly()
        {
            bool isGrounded = characterController.isGrounded;
            if (isGrounded && velocity.y < 0f)
            {
                velocity.y = -2.0f;
            }

            velocity.y -= gravity * Time.deltaTime;
            characterController.Move(Vector3.up * velocity.y * Time.deltaTime);
            wasGrounded = isGrounded;
        }

        /// <summary>
        /// Returns 0 on flat/downhill ground and up to 1 when climbing a steep slope.
        /// Samples at a fixed interval to avoid one ground raycast every frame.
        /// </summary>
        private float GetUphillFactorCached(Vector3 moveDirection)
        {
            if (Time.time >= nextSlopeSampleTime)
            {
                nextSlopeSampleTime = Time.time + SlopeSampleInterval;
                cachedSlopeFactor = EvaluateUphillFactor(moveDirection);
            }

            return cachedSlopeFactor;
        }

        /// <summary>
        /// Returns 0 on flat/downhill ground and up to 1 when climbing a steep slope.
        /// </summary>
        private float EvaluateUphillFactor(Vector3 moveDirection)
        {
            if (moveDirection.sqrMagnitude < 0.001f) return 0f;

            Vector3 origin = transform.position + Vector3.up * 0.25f;
            int mask = ~(1 << gameObject.layer);

            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, groundProbeDistance, mask, QueryTriggerInteraction.Ignore))
            {
                return 0f;
            }

            float steepness = Mathf.Clamp01((1f - Mathf.Clamp01(hit.normal.y)) * 3f);
            if (steepness <= 0f) return 0f;

            Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, hit.normal).normalized;
            float uphillDot = Mathf.Clamp01(Vector3.Dot(moveDirection.normalized, -downhill));
            return steepness * uphillDot;
        }

        private void HandleFootsteps(bool isGrounded, bool isMoving, int carriedLogs)
        {
            if (!isGrounded || !isMoving)
            {
                hasStepReference = false;
                return;
            }

            if (!hasStepReference)
            {
                lastStepPosition = transform.position;
                hasStepReference = true;
                return;
            }

            float stepDistance = isSprinting ? sprintStepDistance : walkStepDistance;
            Vector3 flatCurrent = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 flatLast = new Vector3(lastStepPosition.x, 0f, lastStepPosition.z);
            if (Vector3.Distance(flatCurrent, flatLast) < stepDistance) return;

            lastStepPosition = transform.position;

            float noiseRadius = isSprinting ? sprintNoiseRadius : walkNoiseRadius;
            if (carriedLogs > 0) noiseRadius *= carriedLogNoiseMultiplier;

            GameEvents.TriggerNoiseEmitted(transform.position, noiseRadius);

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX3D("footstep", transform.position, isSprinting ? 0.55f : 0.35f, 14f);
            }
        }

        private void HandleLanding(bool isGrounded, float fallSpeed)
        {
            if (isGrounded && !wasGrounded && fallSpeed < -4.0f)
            {
                float noiseRadius = Mathf.Clamp(Mathf.Abs(fallSpeed) * 1.5f, 7f, 22f);
                GameEvents.TriggerNoiseEmitted(transform.position, noiseRadius);
                GameEvents.TriggerPlayerLanded(-fallSpeed);

                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlaySFX3D("footstep", transform.position, 0.7f, 16f);
                }
            }
        }
    }
}
