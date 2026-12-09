using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Perimeter.Core;

namespace Perimeter.Player
{
    /// <summary>
    /// Procedural first-person arms holding the active tool. The rig is built
    /// from tiny vertex-coloured meshes at runtime, solved with a two-bone IK
    /// and animated with breathing, look sway, walk/sprint bob, swim strokes
    /// and weapon-driven recoil. The common motion travels with the HandSlot
    /// so the weapon and both palms stay glued together.
    /// It slides out of view in Architect Mode and is raised back on return.
    /// </summary>
    public class FirstPersonHands : MonoBehaviour
    {
        [Header("Rig Proportions")]
        [SerializeField] private float upperArmLength = 0.38f;
        [SerializeField] private float forearmLength = 0.38f;
        [SerializeField] private float handScale = 1.15f;
        [SerializeField] private Vector3 rightShoulder = new Vector3(0.26f, -0.46f, 0.06f);
        [SerializeField] private Vector3 leftShoulder = new Vector3(-0.24f, -0.46f, 0.06f);
        [Tooltip("How strongly the elbows are pushed outward and down. Wide elbows keep the forearms off the weapon.")]
        [SerializeField] private float elbowOut = 1.05f;
        [SerializeField] private float elbowDown = 0.22f;

        [Header("Sway & Bob")]
        [SerializeField] private float idleSway = 0.004f;
        [SerializeField] private float walkSway = 0.012f;
        [SerializeField] private float sprintSway = 0.020f;
        [SerializeField] private float handFollowSharpness = 35f;

        [Header("Procedural Feel")]
        [Tooltip("How much the hands lag behind fast mouse look. 0 disables the effect.")]
        [SerializeField] private float lookSwayGain = 0.55f;
        [Tooltip("Maximum look-lag offset in metres.")]
        [SerializeField] private float lookSwayLimit = 0.028f;
        [SerializeField] private float lookSwayReturn = 9f;
        [Tooltip("Slow breathing motion added to the idle pose.")]
        [SerializeField] private float breathAmount = 0.0045f;
        [SerializeField] private float breathSpeed = 1.45f;
        [Tooltip("How far the hands dip when a different tool is equipped.")]
        [SerializeField] private float equipDip = 0.10f;
        [SerializeField] private float equipSpeed = 9f;
        [Tooltip("Scales recoil / swing impulses sent by weapons.")]
        [SerializeField] private float actionKickScale = 1f;
        [SerializeField] private float actionSpringStiffness = 165f;
        [SerializeField] private float actionSpringDamping = 19f;
        [Tooltip("Extra wrist sway (degrees) while walking and sprinting.")]
        [SerializeField] private float walkHandRoll = 1.2f;
        [SerializeField] private float sprintHandRoll = 2.6f;

        [Header("Visibility")]
        [SerializeField] private float hideDistance = 0.52f;
        [SerializeField] private float visibilitySpeed = 7.5f;

        [Header("Palette")]
        [SerializeField] private Color sleeveColor = new Color(0.28f, 0.27f, 0.19f, 1f);
        [SerializeField] private Color cuffColor = new Color(0.14f, 0.10f, 0.075f, 1f);
        [SerializeField] private Color gloveColor = new Color(0.19f, 0.135f, 0.095f, 1f);
        [SerializeField] private Color skinColor = new Color(0.62f, 0.44f, 0.31f, 1f);

        [Header("Weapon Hand Poses")]
        [Tooltip("Hand targets in HandSlot local space. Edit these with Perimeter/Hand Pose Editor.")]
        [SerializeField] private WeaponHandPose[] weaponPoses = new WeaponHandPose[PlayerWeaponManager.SlotCount];
        [SerializeField] private bool posesInitialized;
        [Tooltip("Bumped when the default grip rolls change so old prefabs migrate automatically.")]
        [SerializeField] private int poseRollVersion;
        private const int CurrentPoseRollVersion = 7;

        [Header("Hand Models")]
        [Tooltip("Build a clean low-poly fist at runtime. The imported right-hand mesh is usually the better choice.")]
        [SerializeField] private bool useProceduralFist = false;
        [Tooltip("Use the curled right-hand mesh for both hands. The shipped left mesh has much longer, open fingers.")]
        [SerializeField] private bool mirrorRightHandForBoth = true;
        [Tooltip("Rigged/mesh hand model used instead of the procedural mitten.")]
        [SerializeField] private GameObject rightHandModel;
        [SerializeField] private GameObject leftHandModel;
        [SerializeField] private Material handModelMaterial;
        [Tooltip("Rotation applied to the hand model inside the wrist pivot. Tune if the palm/fingers face the wrong way.")]
        [SerializeField] private Vector3 handMeshEuler = new Vector3(0f, -90f, 0f);
        [Tooltip("Grip point in the hand model's local space (before handMeshEuler), in raw mesh units.")]
        [SerializeField] private Vector3 handGripLocal = new Vector3(0f, -0.015f, 0.060f);
        [SerializeField] private float handVisualScale = 0.7f;
        [Tooltip("Extra roll around the grip axis for each hand. Use this to choose which side of the handle the palm/fingers sit on.")]
        [SerializeField] private float rightHandRoll = -90f;
        [SerializeField] private float leftHandRoll = -90f;

        [Header("Grip Curl")]
        [Tooltip("Optional vertex curl for imported open-hand meshes. The default mirrors the curled right hand instead.")]
        [SerializeField] private bool curlHandsIntoFists = false;
        [Tooltip("How far the fingertips wrap around the handle. 120-140 works for the Low Poly Hands mesh.")]
        [SerializeField] private float fingerCurlAngle = 128f;
        [Tooltip("Also fold the thumb across the fingers.")]
        [SerializeField] private bool curlThumbs = false;
        [SerializeField] private float thumbCurlAngle = 55f;

        /// <summary>
        /// Hand target pose for one weapon slot, expressed in HandSlot local
        /// space. Rotations are Euler angles. Keeping the data here lets the
        /// editor tool save poses straight into the Player prefab.
        /// </summary>
        [System.Serializable]
        public struct WeaponHandPose
        {
            public Vector3 rightPosition;
            public Vector3 rightRotation;
            [Tooltip("Extra roll around the right hand's grip axis (degrees).")]
            public float rightRoll;
            public Vector3 leftPosition;
            public Vector3 leftRotation;
            [Tooltip("Extra roll around the left hand's grip axis (degrees).")]
            public float leftRoll;
        }

        /// <summary>Motion presets used by the in-editor animation preview.</summary>
        public enum MotionPreview
        {
            Idle,
            Walk,
            Sprint,
            Swim,
            Impact
        }

        private sealed class ArmRig
        {
            public Transform UpperArm;
            public Transform Forearm;
            public Transform Hand;
            public bool IsRight;
            public bool UsesCustomHand;
            public Vector3 SmoothedHand;
            public Quaternion SmoothedRotation;
            public Vector3 SmoothVelocity;
            public bool HasSmoothed;
        }

        private struct GripSet
        {
            public Transform Weapon;
            public Renderer[] Renderers;
            public Vector3 RightHandLocal;
            public Quaternion RightHandRotation;
            public Vector3 LeftHandLocal;
            public Quaternion LeftHandRotation;
        }

        private readonly List<Renderer> armRenderers = new List<Renderer>();
        private readonly GripSet[] grips = new GripSet[PlayerWeaponManager.SlotCount];
        private readonly ViewmodelClearance clearance = new ViewmodelClearance();
        private bool armsObstructed;
        private readonly Dictionary<Transform, Mesh> handSourceMeshes = new Dictionary<Transform, Mesh>();
        private readonly Dictionary<Transform, Mesh> handFistMeshes = new Dictionary<Transform, Mesh>();
        private readonly List<Mesh> mirroredHandMeshes = new List<Mesh>();

        private Transform head;
        private Transform handSlot;
        private PlayerWeaponManager weaponManager;
        private PlayerController playerController;
        private PlayerStats playerStats;

        private ArmRig rightArm;
        private ArmRig leftArm;
        private Material handMaterial;
        private Vector3 rightHandBaseScale = Vector3.one;
        private Vector3 leftHandBaseScale = Vector3.one;
        private bool initialized;
        private bool architectMode;
        private float visibility = 1f;

        // Procedural animation state. These run on every frame and are kept
        // separate from the serialized pose data.
        private float proceduralTime;
        private float bobPhase;
        private float moveBlend;
        private float sprintBlend;
        private float swimBlend;
        private float aimBlend;
        private float equipDipBlend;
        private Vector3 lookSway;
        private Vector3 viewmodelOffset;
        private Vector3 handSlotBaseLocalPosition;
        private Quaternion handSlotBaseLocalRotation;
        private Transform handSlotBaseSource;
        private Vector3 actionOffset;
        private Vector3 actionVelocity;
        private Vector3 actionRotation;
        private Vector3 actionRotationVelocity;
        private Quaternion lastHeadRotation = Quaternion.identity;
        private bool hasLastHeadRotation;
        private int lastWeaponSlot = -1;

        // Editor preview overrides. The animation studio drives these while
        // the game is not running.
        private bool previewMotionActive;
        private MotionPreview previewMotion = MotionPreview.Idle;
        private float previewNextImpactTime;

        public bool IsInitialized => initialized;
        public bool IsArchitectMode => architectMode;
        public bool TargetVisible => !architectMode && !IsCarryingLogs && !IsDead && HasActiveWeapon();
        public float Visibility => visibility;
        public Transform HandsRoot => transform;
        public IReadOnlyList<Renderer> ArmRenderers => armRenderers;
        public bool IsHiddenByArchitect => architectMode;
        public Transform HandSlot
        {
            get
            {
                if (handSlot == null) ResolveReferences();
                return handSlot;
            }
        }

        public float RightHandRoll => rightHandRoll;
        public float LeftHandRoll => leftHandRoll;
        public float HandMeshYaw => handMeshEuler.y;
        public Vector3 HandMeshEuler => handMeshEuler;
        public Vector3 HandGripLocal => handGripLocal;
        public float HandVisualScale => handVisualScale;
        public int PoseCount => PlayerWeaponManager.SlotCount;
        public bool PosesInitialized => posesInitialized;
        public int ActiveSlot => weaponManager != null ? weaponManager.ActiveSlot : 0;

        private bool IsCarryingLogs => weaponManager != null && weaponManager.IsCarryingLogs;
        private bool IsDead => playerStats != null && playerStats.IsDead;

        private void Awake()
        {
            Initialize();
        }

        private void OnEnable()
        {
            GameEvents.OnCameraModeChanged += HandleCameraModeChanged;
            GameEvents.OnWeaponChanged += HandleWeaponChanged;
            GameEvents.OnWeaponAction += HandleWeaponAction;
            GameEvents.OnPlayerLanded += HandlePlayerLanded;
            GameEvents.OnPlayerJumped += HandlePlayerJumped;
            hasLastHeadRotation = false;
            lookSway = Vector3.zero;
        }

        private void OnDisable()
        {
            GameEvents.OnCameraModeChanged -= HandleCameraModeChanged;
            GameEvents.OnWeaponChanged -= HandleWeaponChanged;
            GameEvents.OnWeaponAction -= HandleWeaponAction;
            GameEvents.OnPlayerLanded -= HandlePlayerLanded;
            GameEvents.OnPlayerJumped -= HandlePlayerJumped;
            RestoreHandSlotBase();
        }

        private void OnDestroy()
        {
            foreach (Mesh fist in handFistMeshes.Values)
            {
                DestroyMesh(fist);
            }

            foreach (Mesh mirrored in mirroredHandMeshes)
            {
                DestroyMesh(mirrored);
            }

            handFistMeshes.Clear();
            mirroredHandMeshes.Clear();
        }

        /// <summary>
        /// Builds the rig. Public so edit-mode tests and editor tooling can
        /// initialise the component without entering play mode.
        /// </summary>
        public void Initialize()
        {
            ResolveReferences();
            EnsureDefaultPoses();
            MigratePoseRolls();

            if (rightArm == null || leftArm == null)
            {
                BuildMaterials();
                Mesh upperArmMesh = BuildArmTubeMesh("FP_UpperArm", 0.052f, 0.039f, sleeveColor, sleeveColor, false);
                Mesh forearmMesh = BuildArmTubeMesh("FP_Forearm", 0.039f, 0.029f, sleeveColor, cuffColor, true);
                Mesh rightHandMesh = BuildHandMesh("FP_Hand_R", false);
                Mesh leftHandMesh = BuildHandMesh("FP_Hand_L", true);

                rightArm = BuildArm("RightArm", true, upperArmMesh, forearmMesh, rightHandMesh);
                leftArm = BuildArm("LeftArm", false, upperArmMesh, forearmMesh, leftHandMesh);
            }

            BuildGripTargets();
            initialized = true;

            if (!Application.isPlaying)
            {
                ApplyPoseImmediately();
            }
        }

        /// <summary>
        /// Poses the arms once without smoothing. Used by the editor preview
        /// and by the Hand Pose Editor while the game is not running.
        /// </summary>
        public void ApplyPoseImmediately()
        {
            if (!initialized) Initialize();
            if (!initialized) return;

            RestoreHandSlotBase();
            visibility = 1f;
            transform.localPosition = Vector3.zero;
            SetArmsActive(true);

            int slot = weaponManager != null ? weaponManager.ActiveSlot : 0;
            if (slot < 0 || slot >= grips.Length) slot = 0;
            GripSet grip = grips[slot];
            if (grip.Weapon == null) return;

            Vector3 rightWorld = grip.Weapon.TransformPoint(grip.RightHandLocal);
            Quaternion rightWorldRotation = grip.Weapon.rotation * grip.RightHandRotation;
            Vector3 leftWorld = grip.Weapon.TransformPoint(grip.LeftHandLocal);
            Quaternion leftWorldRotation = grip.Weapon.rotation * grip.LeftHandRotation;

            Vector3 rightTarget = head.InverseTransformPoint(rightWorld);
            Quaternion rightRotation = Quaternion.Inverse(head.rotation) * rightWorldRotation;
            Vector3 leftTarget = head.InverseTransformPoint(leftWorld);
            Quaternion leftRotation = Quaternion.Inverse(head.rotation) * leftWorldRotation;

            SolveArm(rightArm, rightShoulder, rightTarget, rightRotation);
            SolveArm(leftArm, leftShoulder, leftTarget, leftRotation);
        }

        /// <summary>
        /// Re-applies the hand model rotation/scale/material and the grip
        /// offsets. Used by the Hand Pose Editor while tuning alignment.
        /// </summary>
        public void ApplyHandModelSettings()
        {
            if (!initialized) Initialize();
            if (!initialized) return;

            ApplyHandVisual(rightArm, rightHandBaseScale);
            ApplyHandVisual(leftArm, leftHandBaseScale);
            RebuildHandCurls();
            BuildGripTargets();

            if (!Application.isPlaying) ApplyPoseImmediately();
        }

        /// <summary>Re-applies the fist curl after the curl settings change.</summary>
        public void RebuildHandCurls()
        {
            if (useProceduralFist) return;
            ApplyFistCurl(rightArm, true);
            ApplyFistCurl(leftArm, false);
        }

        private void ApplyFistCurl(ArmRig arm, bool isRight)
        {
            if (arm == null || arm.Hand == null) return;
            Transform visual = arm.Hand.Find("HandVisual");
            if (visual == null) return;

            ApplyFistCurl(visual, isRight);
        }

        private void ApplyHandVisual(ArmRig arm, Vector3 baseScale)
        {
            if (arm == null || arm.Hand == null) return;

            Transform visual = arm.Hand.Find("HandVisual");
            if (visual == null) return;

            visual.localRotation = Quaternion.Euler(handMeshEuler);
            visual.localScale = baseScale * handVisualScale;

            if (handModelMaterial == null) return;
            foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = handModelMaterial;
            }
        }

        /// <summary>Editor-only weapon preview. Does not change the saved active slot.</summary>
        public void SelectWeaponPreview(int slot)
        {
            if (!initialized) Initialize();
            if (weaponManager == null) ResolveReferences();
            if (weaponManager != null) weaponManager.SelectWeapon(slot);
            if (initialized)
            {
                BuildGripTargets();
                if (!Application.isPlaying)
                {
                    ApplyWeaponEditorRestPose(slot);
                    ApplyPoseImmediately();
                }
            }
        }

        private void ApplyWeaponEditorRestPose(int slot)
        {
            if (weaponManager == null) return;

            switch (slot)
            {
                case PlayerWeaponManager.SlotRifle:
                    if (weaponManager.Rifle != null) weaponManager.Rifle.ApplyEditorRestPose();
                    break;
                case PlayerWeaponManager.SlotBow:
                    if (weaponManager.Bow != null) weaponManager.Bow.ApplyEditorRestPose();
                    break;
                case PlayerWeaponManager.SlotCrossbow:
                    if (weaponManager.Crossbow != null) weaponManager.Crossbow.ApplyEditorRestPose();
                    break;
                case PlayerWeaponManager.SlotFishingRod:
                    if (weaponManager.FishingRod != null) weaponManager.FishingRod.ApplyEditorRestPose();
                    break;
            }
        }

        private void ResolveReferences()
        {
            if (head == null) head = transform.parent;
            if (head == null) head = transform;

            playerController = GetComponentInParent<PlayerController>();
            playerStats = GetComponentInParent<PlayerStats>();
            weaponManager = GetComponentInParent<PlayerWeaponManager>();
            if (weaponManager == null && head != null)
            {
                weaponManager = head.GetComponentInChildren<PlayerWeaponManager>(true);
            }
            if (weaponManager == null)
            {
                weaponManager = FindFirstObjectByType<PlayerWeaponManager>();
            }

            if (weaponManager != null)
            {
                handSlot = weaponManager.transform;
            }
            else if (head != null)
            {
                handSlot = head.Find("HandSlot");
            }

            if (handSlot != null && handSlot != handSlotBaseSource)
            {
                handSlotBaseSource = handSlot;
                handSlotBaseLocalPosition = handSlot.localPosition;
                handSlotBaseLocalRotation = handSlot.localRotation;
            }
        }

        /// <summary>Used by the test suite without raising global events.</summary>
        public void SetArchitectMode(bool value)
        {
            architectMode = value;
        }

        public WeaponHandPose GetPose(int slot)
        {
            EnsurePoseArray();
            if (slot < 0 || slot >= weaponPoses.Length) return default;
            return weaponPoses[slot];
        }

        /// <summary>
        /// Updates one weapon pose and, when the rig is already built, applies
        /// it immediately so the editor tool can preview changes live.
        /// </summary>
        public void SetPose(int slot, WeaponHandPose pose)
        {
            EnsurePoseArray();
            if (slot < 0 || slot >= weaponPoses.Length) return;

            weaponPoses[slot] = pose;
            posesInitialized = true;
            if (initialized)
            {
                BuildGripTargets();
                if (!Application.isPlaying) ApplyPoseImmediately();
            }
        }

        public void RefreshGripTargets()
        {
            if (!initialized) return;
            ResolveReferences();
            BuildGripTargets();
            if (!Application.isPlaying) ApplyPoseImmediately();
        }

        /// <summary>
        /// Fills the serialized pose array only when it has never been set.
        /// Called from the editor setup and from Initialize for legacy prefabs.
        /// </summary>
        public void EnsureDefaultPoses()
        {
            if (posesInitialized && weaponPoses != null && weaponPoses.Length == PlayerWeaponManager.SlotCount)
            {
                return;
            }

            InitializeDefaultPoses();
        }

        /// <summary>Force-resets all hand poses to the built-in defaults.</summary>
        public void ResetPosesToDefaults()
        {
            InitializeDefaultPoses();
            if (initialized)
            {
                BuildGripTargets();
                if (!Application.isPlaying) ApplyPoseImmediately();
            }
        }

        /// <summary>
        /// Upgrades prefabs authored before per-hand rolls existed. The old
        /// rig mirrored the left roll, which made two-handed grips wrap the
        /// handle from opposite sides. New defaults keep both hands on the
        /// same side for stacked grips and keep the rifle/bow asymmetric.
        /// </summary>
        public void MigratePoseRolls()
        {
            if (poseRollVersion >= CurrentPoseRollVersion) return;
            if (!posesInitialized) return;

            ResolveReferences();

            if (poseRollVersion < 7)
            {
                // Version 6 switched to weapon-relative grip anchors; version 7 refines
                // the Gothic-style two-handed axe grip spacing along the angled haft.
                handGripLocal = new Vector3(0f, -0.015f, 0.060f);
                InitializeDefaultPoses();
                return;
            }

            int previousVersion = poseRollVersion;
            EnsurePoseArray();

            if (previousVersion < 2)
            {
                // Older prefabs serialized the mirrored left roll. Bring the
                // shared value to the new neutral side and let per-pose rolls
                // do the weapon-specific work.
                if (Mathf.Abs(Mathf.DeltaAngle(leftHandRoll, 90f)) < 0.5f)
                {
                    leftHandRoll = -90f;
                }

                for (int slot = 0; slot < weaponPoses.Length; slot++)
                {
                    WeaponHandPose pose = weaponPoses[slot];
                    pose.rightRoll = GetDefaultRightRoll(slot);
                    pose.leftRoll = GetDefaultLeftRoll(slot);
                    weaponPoses[slot] = pose;
                }
            }

            if (previousVersion < 3)
            {
                // The original fishing rod poses put the hands ~30 cm below
                // the rod. Only migrate the untouched defaults.
                WeaponHandPose rod = weaponPoses[PlayerWeaponManager.SlotFishingRod];
                if (rod.rightPosition.y < -0.20f && rod.leftPosition.y < -0.20f)
                {
                    rod.rightPosition = new Vector3(0.22f, 0.03f, 0.20f);
                    rod.leftPosition = new Vector3(0.22f, 0.10f, 0.42f);
                    weaponPoses[PlayerWeaponManager.SlotFishingRod] = rod;
                }
            }

            if (previousVersion < 4)
            {
                // The axe reads much better with both wrists behind the
                // handle instead of on either side of it.
                WeaponHandPose axe = weaponPoses[PlayerWeaponManager.SlotAxe];
                if (Mathf.Abs(axe.rightRoll) < 0.5f && Mathf.Abs(axe.leftRoll) < 0.5f)
                {
                    axe.rightRoll = -90f;
                    axe.leftRoll = -90f;
                    weaponPoses[PlayerWeaponManager.SlotAxe] = axe;
                }

                // Offset the rod hands a little so the near hand does not
                // completely hide the far one in first person.
                WeaponHandPose rod = weaponPoses[PlayerWeaponManager.SlotFishingRod];
                if (Mathf.Abs(rod.rightPosition.x - 0.22f) < 0.01f &&
                    Mathf.Abs(rod.leftPosition.x - 0.22f) < 0.01f &&
                    rod.rightPosition.y > -0.20f && rod.leftPosition.y > -0.20f)
                {
                    rod.rightPosition = new Vector3(0.24f, 0.03f, 0.20f);
                    rod.leftPosition = new Vector3(0.20f, 0.10f, 0.42f);
                    weaponPoses[PlayerWeaponManager.SlotFishingRod] = rod;
                }
            }

            if (previousVersion < 5)
            {
                // The old grip offset placed the handle at the wrist edge.
                // The new procedural fist expects the handle at the centre of
                // its finger loop (raw mesh units).
                if (Mathf.Abs(handGripLocal.y - 0.084f) < 0.01f &&
                    Mathf.Abs(handGripLocal.x) < 0.01f &&
                    Mathf.Abs(handGripLocal.z) < 0.01f)
                {
                    handGripLocal = new Vector3(0f, -0.015f, 0.060f);
                }
            }

            poseRollVersion = CurrentPoseRollVersion;
            posesInitialized = true;
        }

        private static float GetDefaultRightRoll(int slot)
        {
            if (slot == PlayerWeaponManager.SlotBow) return 180f;
            if (slot == PlayerWeaponManager.SlotAxe) return -90f;
            return 0f;
        }

        private static float GetDefaultLeftRoll(int slot)
        {
            // The rifle's support hand and the bow's draw hand keep the
            // mirrored roll; stacked two-handed tools share one side.
            if (slot == PlayerWeaponManager.SlotRifle) return 180f;
            if (slot == PlayerWeaponManager.SlotAxe) return -90f;
            return 0f;
        }

        /// <summary>Effective roll for one hand including the per-slot offset.</summary>
        public float GetEffectiveRoll(int slot, bool right)
        {
            WeaponHandPose pose = GetPose(slot);
            return (right ? rightHandRoll + pose.rightRoll : leftHandRoll + pose.leftRoll);
        }

        /// <summary>World position of the authored grip point for one hand.</summary>
        public Vector3 GetGripPointWorld(int slot, bool right)
        {
            if (handSlot == null) ResolveReferences();
            if (handSlot == null) return transform.position;
            WeaponHandPose pose = GetPose(slot);
            return handSlot.TransformPoint(right ? pose.rightPosition : pose.leftPosition);
        }

        /// <summary>Target world rotation of the hand pivot for one hand.</summary>
        public Quaternion GetHandRotationWorld(int slot, bool right)
        {
            if (handSlot == null) ResolveReferences();
            if (handSlot == null) return transform.rotation;
            WeaponHandPose pose = GetPose(slot);
            Vector3 euler = right ? pose.rightRotation : pose.leftRotation;
            Quaternion local = Quaternion.Euler(euler) *
                               Quaternion.AngleAxis(GetEffectiveRoll(slot, right), Vector3.forward);
            return handSlot.rotation * local;
        }

        /// <summary>
        /// Returns the actual axes of the hand mesh in world space. Palm is
        /// the outward normal of the palm; fingers points from the wrist to
        /// the fingertips; grip is the axis of the hole the handle passes
        /// through; wrist points from the grip to the wrist.
        /// </summary>
        public void GetHandAxesWorld(int slot, bool right, out Vector3 palm, out Vector3 fingers,
            out Vector3 gripAxis, out Vector3 wrist)
        {
            Quaternion handRotation = GetHandRotationWorld(slot, right);
            Quaternion meshToPivot = Quaternion.Euler(handMeshEuler);
            palm = handRotation * (meshToPivot * Vector3.forward);
            fingers = handRotation * (meshToPivot * Vector3.down);
            gripAxis = handRotation * (meshToPivot * Vector3.right);
            wrist = handRotation * (meshToPivot * Vector3.up);
        }

        /// <summary>World position where the wrist pivot should sit.</summary>
        public Vector3 GetWristPointWorld(int slot, bool right)
        {
            Vector3 grip = GetGripPointWorld(slot, right);
            Quaternion handRotation = GetHandRotationWorld(slot, right);
            Vector3 gripInPivot = Quaternion.Euler(handMeshEuler) * (handGripLocal * handVisualScale);
            return grip - handRotation * gripInPivot;
        }

        /// <summary>Rotates one hand around its grip axis (degrees).</summary>
        public void RotateHandRoll(int slot, bool right, float degrees)
        {
            if (Mathf.Abs(degrees) < 0.001f) return;

            EnsurePoseArray();
            if (slot < 0 || slot >= weaponPoses.Length) return;

            WeaponHandPose pose = weaponPoses[slot];
            if (right)
            {
                pose.rightRoll = Mathf.DeltaAngle(0f, pose.rightRoll + degrees);
            }
            else
            {
                pose.leftRoll = Mathf.DeltaAngle(0f, pose.leftRoll + degrees);
            }

            SetPose(slot, pose);
        }

        /// <summary>
        /// Rolls one hand around its grip axis so the palm points as close as
        /// possible to the requested world direction. Used by the animation
        /// studio's "palm forward/left/up" presets.
        /// </summary>
        public void AlignPalmToDirection(int slot, bool right, Vector3 desiredWorldDirection)
        {
            if (desiredWorldDirection.sqrMagnitude < 0.0001f) return;

            GetHandAxesWorld(slot, right, out Vector3 palm, out _, out Vector3 gripAxis, out _);
            desiredWorldDirection.Normalize();

            Vector3 palmOnPlane = Vector3.ProjectOnPlane(palm, gripAxis);
            Vector3 desiredOnPlane = Vector3.ProjectOnPlane(desiredWorldDirection, gripAxis);
            if (palmOnPlane.sqrMagnitude < 0.0001f || desiredOnPlane.sqrMagnitude < 0.0001f) return;

            float angle = Vector3.SignedAngle(palmOnPlane, desiredOnPlane, gripAxis);
            RotateHandRoll(slot, right, angle);
        }

        /// <summary>
        /// Live preview used by the animation studio while the game is not
        /// running. Drives the same procedural motion as gameplay.
        /// </summary>
        public void ApplyPreviewMotion(MotionPreview motion, float time, float deltaTime)
        {
            if (!initialized) Initialize();
            if (!initialized) return;

            previewMotionActive = true;
            previewMotion = motion;
            proceduralTime = time;

            visibility = 1f;
            transform.localPosition = Vector3.zero;
            SetArmsActive(true);

            ApplyPreviewImpactPulse(motion, time);
            UpdateRig(Mathf.Max(0.0001f, deltaTime), true);
        }

        public void StopPreviewMotion()
        {
            if (!previewMotionActive) return;
            previewMotionActive = false;
            actionOffset = Vector3.zero;
            actionVelocity = Vector3.zero;
            actionRotation = Vector3.zero;
            actionRotationVelocity = Vector3.zero;
            if (rightArm != null) rightArm.HasSmoothed = false;
            if (leftArm != null) leftArm.HasSmoothed = false;
            RestoreHandSlotBase();
            ApplyPoseImmediately();
        }

        /// <summary>Adds a one-off recoil/impact pulse for the preview.</summary>
        public void PreviewImpact(WeaponAction action, float intensity = 1f)
        {
            HandleWeaponAction(action, intensity);
        }

        private void ApplyPreviewImpactPulse(MotionPreview motion, float time)
        {
            if (motion != MotionPreview.Impact)
            {
                previewNextImpactTime = 0f;
                return;
            }

            if (time >= previewNextImpactTime)
            {
                HandleWeaponAction(WeaponAction.RifleShot, 0.85f);
                previewNextImpactTime = time + 1.15f;
            }
        }

        /// <summary>Editor-only helper: applies the hand model offsets immediately.</summary>
        public void SetHandModelSettings(Vector3 meshEuler, Vector3 gripLocal, float visualScale,
            float rightRoll, float leftRoll)
        {
            handMeshEuler = meshEuler;
            handGripLocal = gripLocal;
            handVisualScale = Mathf.Max(0.01f, visualScale);
            this.rightHandRoll = rightRoll;
            this.leftHandRoll = leftRoll;
            ApplyHandModelSettings();
        }

        private void EnsurePoseArray()
        {
            if (weaponPoses != null && weaponPoses.Length == PlayerWeaponManager.SlotCount) return;

            WeaponHandPose[] resized = new WeaponHandPose[PlayerWeaponManager.SlotCount];
            if (weaponPoses != null)
            {
                int count = Mathf.Min(weaponPoses.Length, resized.Length);
                System.Array.Copy(weaponPoses, resized, count);
            }
            weaponPoses = resized;
        }

        private void HandleCameraModeChanged(CameraMode mode)
        {
            architectMode = mode == CameraMode.ARCHITECT;
        }

        private void LateUpdate()
        {
            // Editor previews are posed explicitly through ApplyPoseImmediately;
            // the runtime solver must not run outside Play Mode.
            if (!Application.isPlaying) return;

            if (!initialized) Initialize();
            if (!initialized) return;

            UpdateVisibility();

            if (visibility <= 0.001f) return;

            // Keep the viewmodel responsive to the Hand Pose Editor even when
            // the game is paused (timeScale 0). Normal gameplay still uses
            // scaled time.
            float deltaTime = Time.deltaTime > 0f ? Time.deltaTime : Time.unscaledDeltaTime;
            UpdateRig(deltaTime, false);
        }

        private void UpdateVisibility()
        {
            bool target = TargetVisible;

            float deltaTime = Time.deltaTime > 0f ? Time.deltaTime : Time.unscaledDeltaTime;
            visibility = Mathf.MoveTowards(visibility, target ? 1f : 0f, deltaTime * visibilitySpeed);

            float eased = Mathf.SmoothStep(0f, 1f, visibility);
            transform.localPosition = Vector3.down * (1f - eased) * hideDistance;

            bool armsActive = visibility > 0.001f;
            SetArmsActive(armsActive);

            if (!target && visibility <= 0.001f)
            {
                rightArm.HasSmoothed = false;
                leftArm.HasSmoothed = false;
                actionOffset = Vector3.zero;
                actionVelocity = Vector3.zero;
                actionRotation = Vector3.zero;
                actionRotationVelocity = Vector3.zero;
                lookSway = Vector3.zero;
                RestoreHandSlotBase();
            }
        }

        /// <summary>
        /// Shared solver for gameplay and the editor preview. Reads the active
        /// weapon's grip points, adds procedural motion, applies event-driven
        /// impulses and smooths the wrists before the two-bone IK solve.
        /// </summary>
        private void UpdateRig(float deltaTime, bool preview)
        {
            if (deltaTime <= 0f) return;
            proceduralTime += deltaTime;

            int slot = weaponManager != null ? weaponManager.ActiveSlot : 0;
            if (slot < 0 || slot >= grips.Length) slot = 0;

            GripSet grip = grips[slot];
            if (grip.Weapon == null || !grip.Weapon.gameObject.activeInHierarchy)
            {
                RestoreHandSlotBase();
                return;
            }

            UpdateProceduralState(deltaTime, preview);

            // The common sway/bob is applied to the HandSlot so the weapon and
            // both hands travel together. Per-hand residuals are added after
            // the grip targets are sampled.
            viewmodelOffset = Vector3.zero;
            ApplyProceduralMotion(deltaTime, out Vector3 rightResidual, out Vector3 leftResidual);
            viewmodelOffset += lookSway;
            if (!preview && equipDipBlend > 0.001f)
            {
                float dip = Mathf.Sin(equipDipBlend * Mathf.PI * 0.5f);
                viewmodelOffset += Vector3.down * (dip * equipDip);
            }

            ApplyViewmodelOffset();
            SetArmsObstructed(!preview && clearance.Apply(head, handSlot, grip.Weapon, grip.Renderers, deltaTime));

            Vector3 rightTargetWorld = grip.Weapon.TransformPoint(grip.RightHandLocal);
            Quaternion rightTargetRotationWorld = grip.Weapon.rotation * grip.RightHandRotation;
            Vector3 leftTargetWorld = grip.Weapon.TransformPoint(grip.LeftHandLocal);
            Quaternion leftTargetRotationWorld = grip.Weapon.rotation * grip.LeftHandRotation;

            Vector3 rightTarget = head.InverseTransformPoint(rightTargetWorld) + rightResidual;
            Quaternion rightRotation = Quaternion.Inverse(head.rotation) * rightTargetRotationWorld;
            Vector3 leftTarget = head.InverseTransformPoint(leftTargetWorld) + leftResidual;
            Quaternion leftRotation = Quaternion.Inverse(head.rotation) * leftTargetRotationWorld;

            // Live bowstring draw tracking: pull the drawing hand back toward the cheek
            // in sync with PlayerBow.DrawAmount instead of gluing it to the riser.
            if (slot == PlayerWeaponManager.SlotBow && weaponManager != null && weaponManager.Bow != null)
            {
                float drawAmt = weaponManager.Bow.DrawAmount;
                if (drawAmt > 0.001f)
                {
                    rightTarget += new Vector3(0.025f, 0.028f, -0.19f) * drawAmt;
                    rightRotation *= Quaternion.Euler(-6f * drawAmt, 12f * drawAmt, -10f * drawAmt);
                }
            }

            // Natural sprint cant across the chest while running.
            if (sprintBlend > 0.001f && aimBlend < 0.25f)
            {
                float s = sprintBlend * (1f - aimBlend * 4f);
                rightRotation *= Quaternion.Euler(10f * s, -12f * s, 14f * s);
                leftRotation *= Quaternion.Euler(8f * s, -8f * s, 10f * s);
            }

            ApplyActionSpring(deltaTime, ref rightTarget, ref leftTarget, ref rightRotation, ref leftRotation);

            // A touch of wrist roll sells the weight of walking without
            // moving the grip point off the weapon.
            float rollAmount = Mathf.Sin(bobPhase) * Mathf.Lerp(walkHandRoll, sprintHandRoll, sprintBlend) * moveBlend;
            if (Mathf.Abs(rollAmount) > 0.001f)
            {
                rightRotation *= Quaternion.AngleAxis(rollAmount, Vector3.forward);
                leftRotation *= Quaternion.AngleAxis(-rollAmount * 0.7f, Vector3.forward);
            }

            // A gently damped follow keeps the arms from feeling rigid while
            // still planting the hands on the weapon. Using SmoothDamp for
            // position avoids the overshoot of a naive spring.
            float smoothTime = Mathf.Max(0.001f, 1f / Mathf.Max(1f, handFollowSharpness));
            if (!rightArm.HasSmoothed)
            {
                rightArm.SmoothedHand = rightTarget;
                rightArm.SmoothedRotation = rightRotation;
                rightArm.SmoothVelocity = Vector3.zero;
                leftArm.SmoothedHand = leftTarget;
                leftArm.SmoothedRotation = leftRotation;
                leftArm.SmoothVelocity = Vector3.zero;
                rightArm.HasSmoothed = true;
                leftArm.HasSmoothed = true;
            }
            else
            {
                rightArm.SmoothedHand = Vector3.SmoothDamp(rightArm.SmoothedHand, rightTarget,
                    ref rightArm.SmoothVelocity, smoothTime, 40f, deltaTime);
                leftArm.SmoothedHand = Vector3.SmoothDamp(leftArm.SmoothedHand, leftTarget,
                    ref leftArm.SmoothVelocity, smoothTime, 40f, deltaTime);

                float follow = 1f - Mathf.Exp(-handFollowSharpness * deltaTime);
                rightArm.SmoothedRotation = Quaternion.Slerp(rightArm.SmoothedRotation, rightRotation, follow);
                leftArm.SmoothedRotation = Quaternion.Slerp(leftArm.SmoothedRotation, leftRotation, follow);
            }

            SolveArm(rightArm, rightShoulder, rightArm.SmoothedHand, rightArm.SmoothedRotation);
            SolveArm(leftArm, leftShoulder, leftArm.SmoothedHand, leftArm.SmoothedRotation);
        }

        private void ApplyViewmodelOffset()
        {
            if (handSlot == null) return;
            handSlot.SetLocalPositionAndRotation(handSlotBaseLocalPosition + viewmodelOffset, handSlotBaseLocalRotation);
        }

        private void RestoreHandSlotBase()
        {
            clearance.Reset();
            SetArmsObstructed(false);
            if (handSlot != null)
            {
                handSlot.SetLocalPositionAndRotation(handSlotBaseLocalPosition, handSlotBaseLocalRotation);
            }

            viewmodelOffset = Vector3.zero;
        }

        private void SetArmsObstructed(bool value)
        {
            if (armsObstructed == value) return;
            armsObstructed = value;
            foreach (Renderer renderer in armRenderers)
                if (renderer != null) renderer.forceRenderingOff = value;
        }

        private void UpdateProceduralState(float deltaTime, bool preview)
        {
            bool moving;
            bool sprinting;
            bool swimming;

            if (preview)
            {
                moving = previewMotion == MotionPreview.Walk || previewMotion == MotionPreview.Sprint;
                sprinting = previewMotion == MotionPreview.Sprint;
                swimming = previewMotion == MotionPreview.Swim;
            }
            else
            {
                moving = playerController != null && playerController.IsMoving;
                sprinting = playerController != null && playerController.IsSprinting;
                swimming = playerController != null && playerController.IsSwimming;
                if (playerController != null && playerController.IsClimbing) moving = false;
            }

            float speed = 6f;
            moveBlend = Mathf.MoveTowards(moveBlend, moving ? 1f : 0f, deltaTime * speed);
            sprintBlend = Mathf.MoveTowards(sprintBlend, sprinting ? 1f : 0f, deltaTime * speed);
            swimBlend = Mathf.MoveTowards(swimBlend, swimming ? 1f : 0f, deltaTime * 3.5f);

            bool aiming = weaponManager != null && weaponManager.Rifle != null && weaponManager.Rifle.IsAiming;
            bool drawingBow = weaponManager != null && weaponManager.Bow != null && weaponManager.Bow.IsDrawing;
            bool reloadingCrossbow = weaponManager != null && weaponManager.Crossbow != null &&
                                     weaponManager.Crossbow.IsReloading;
            float targetAim = aiming ? 1f : drawingBow ? 0.45f : 0f;
            aimBlend = Mathf.MoveTowards(aimBlend, targetAim, deltaTime * 5f);

            if (!preview)
            {
                equipDipBlend = Mathf.MoveTowards(equipDipBlend, 0f, deltaTime * equipSpeed);
            }

            // Footstep-synced bob phase. The phase accelerates smoothly so
            // starting and stopping never pops.
            float targetFrequency = Mathf.Lerp(1.35f, 7.0f + sprintBlend * 2.2f, moveBlend);
            if (swimBlend > 0.1f) targetFrequency = Mathf.Lerp(targetFrequency, 3.4f, swimBlend);
            bobPhase += deltaTime * targetFrequency;

            // Look sway is an impulse in head-local space that settles back to
            // zero. It gives the arms weight when the camera snaps around.
            if (preview)
            {
                lookSway = Vector3.Lerp(lookSway, Vector3.zero, 1f - Mathf.Exp(-lookSwayReturn * deltaTime));
            }
            else if (head != null)
            {
                if (hasLastHeadRotation && deltaTime > 0.0001f)
                {
                    Quaternion headDelta = Quaternion.Inverse(lastHeadRotation) * head.rotation;
                    Vector3 deltaEuler = headDelta.eulerAngles;
                    float yaw = Mathf.DeltaAngle(0f, deltaEuler.y);
                    float pitch = Mathf.DeltaAngle(0f, deltaEuler.x);
                    Vector3 angular = new Vector3(-pitch, yaw, 0f) / deltaTime * Mathf.Deg2Rad;
                    lookSway += new Vector3(-angular.y, angular.x, 0f) * lookSwayGain * deltaTime;
                    lookSway = Vector3.ClampMagnitude(lookSway, lookSwayLimit);
                }

                lastHeadRotation = head.rotation;
                hasLastHeadRotation = true;
                lookSway = Vector3.Lerp(lookSway, Vector3.zero, 1f - Mathf.Exp(-lookSwayReturn * deltaTime));
            }
        }

        private void ApplyProceduralMotion(float deltaTime, out Vector3 rightResidual, out Vector3 leftResidual)
        {
            // Idle breathing is deliberately slow and asymmetric so the two
            // hands never move like a single rigid prop.
            float breath =
                Mathf.Sin(proceduralTime * breathSpeed) * 0.55f +
                Mathf.Sin(proceduralTime * breathSpeed * 1.73f + 1.3f) * 0.30f +
                Mathf.Sin(proceduralTime * breathSpeed * 0.57f + 0.7f) * 0.15f;

            float calm = 1f - aimBlend * 0.72f;
            float breathStrength = breathAmount * calm;

            float idleWeight = 1f - moveBlend;
            float bob = idleSway * idleWeight + walkSway * moveBlend;
            bob += sprintSway * sprintBlend;
            bob = Mathf.Lerp(bob, 0.045f, swimBlend);
            bob *= calm;

            float phase = bobPhase;
            float sidePhase = phase * 2f;

            // Figure-8 walk/sprint carry motion (smooth horizontal arc + footstep dip).
            Vector3 rightBob = new Vector3(
                Mathf.Sin(phase) * bob * 0.85f,
                (-Mathf.Abs(Mathf.Cos(phase)) * 0.65f + Mathf.Sin(sidePhase) * 0.45f) * bob,
                Mathf.Cos(phase * 0.5f) * bob * 0.50f);

            Vector3 leftBob = new Vector3(
                Mathf.Sin(phase + Mathf.PI * 0.85f) * bob * 0.72f,
                (-Mathf.Abs(Mathf.Cos(phase)) * 0.55f + Mathf.Sin(sidePhase + Mathf.PI) * 0.40f) * bob,
                Mathf.Cos(phase * 0.5f + Mathf.PI) * bob * 0.45f);

            // A tiny per-hand drift stops the idle pose from looking frozen.
            float drift = proceduralTime;
            rightBob += new Vector3(
                Mathf.PerlinNoise(drift * 0.61f, 4.2f) - 0.5f,
                Mathf.PerlinNoise(drift * 0.47f, 8.7f) - 0.5f,
                Mathf.PerlinNoise(drift * 0.39f, 1.9f) - 0.5f) * 0.0016f;
            leftBob += new Vector3(
                Mathf.PerlinNoise(drift * 0.55f, 19.2f) - 0.5f,
                Mathf.PerlinNoise(drift * 0.43f, 27.1f) - 0.5f,
                Mathf.PerlinNoise(drift * 0.36f, 11.4f) - 0.5f) * 0.0016f;

            rightBob.y += breath * breathStrength;
            leftBob.y += breath * breathStrength * 0.85f;
            rightBob.x += breath * breathStrength * 0.22f;
            leftBob.x -= breath * breathStrength * 0.22f;

            if (swimBlend > 0.001f)
            {
                float stroke = Mathf.Sin(proceduralTime * 3.4f);
                rightBob.z += stroke * 0.075f * swimBlend;
                leftBob.z -= stroke * 0.075f * swimBlend;
                rightBob.y += Mathf.Cos(proceduralTime * 3.4f) * 0.025f * swimBlend;
                leftBob.y -= Mathf.Cos(proceduralTime * 3.4f) * 0.025f * swimBlend;
            }

            // Most of the motion moves the weapon and both hands together so
            // the grip never separates. The difference between the hands is
            // kept as a small residual.
            Vector3 common = (rightBob + leftBob) * 0.5f;
            rightResidual = rightBob - common;
            leftResidual = leftBob - common;
            viewmodelOffset += common;

            // Aiming pulls the viewmodel slightly toward the centre line and
            // makes it steadier. Sprinting tucks the weapon down and inward.
            if (aimBlend > 0.001f)
            {
                viewmodelOffset.x -= aimBlend * 0.010f;
            }
            if (sprintBlend > 0.001f && aimBlend < 0.25f)
            {
                float s = sprintBlend * (1f - aimBlend * 4f);
                viewmodelOffset += new Vector3(-0.022f, -0.024f, 0.012f) * s;
            }
        }
        private void ApplyActionSpring(float deltaTime, ref Vector3 rightTarget, ref Vector3 leftTarget,
            ref Quaternion rightRotation, ref Quaternion leftRotation)
        {
            // Critically damped spring shared by all viewmodel impulses.
            Vector3 acceleration = -actionOffset * actionSpringStiffness -
                                   actionVelocity * actionSpringDamping;
            actionVelocity += acceleration * deltaTime;
            actionOffset += actionVelocity * deltaTime;

            Vector3 rotAcceleration = -actionRotation * actionSpringStiffness -
                                      actionRotationVelocity * actionSpringDamping;
            actionRotationVelocity += rotAcceleration * deltaTime;
            actionRotation += actionRotationVelocity * deltaTime;

            rightTarget += actionOffset * 0.62f;
            leftTarget += actionOffset * 0.38f;

            if (actionRotation.sqrMagnitude > 0.000001f)
            {
                rightRotation = Quaternion.Euler(actionRotation) * rightRotation;
                leftRotation = Quaternion.Euler(actionRotation * 0.65f) * leftRotation;
            }
        }

        private void HandleWeaponChanged(int slot, string displayName)
        {
            if (slot == lastWeaponSlot) return;
            lastWeaponSlot = slot;
            equipDipBlend = 1f;
        }

        private void HandleWeaponAction(WeaponAction action, float intensity)
        {
            intensity = Mathf.Clamp(intensity, 0f, 2f) * Mathf.Max(0f, actionKickScale);
            if (intensity <= 0.0001f) return;

            Vector3 positionImpulse = Vector3.zero;
            Vector3 rotationImpulse = Vector3.zero;

            switch (action)
            {
                case WeaponAction.AxeWindup:
                    positionImpulse = new Vector3(0.048f, 0.072f, -0.115f);
                    rotationImpulse = new Vector3(-16f, -10f, 12f);
                    break;
                case WeaponAction.AxeStrike:
                    positionImpulse = new Vector3(-0.055f, -0.095f, 0.165f);
                    rotationImpulse = new Vector3(24f, 14f, -15f);
                    break;
                case WeaponAction.RifleShot:
                    positionImpulse = new Vector3(0f, 0.024f, -0.150f);
                    rotationImpulse = new Vector3(-13f, 2f, 0f);
                    break;
                case WeaponAction.BowDraw:
                    positionImpulse = new Vector3(0f, 0.008f, -0.024f);
                    rotationImpulse = new Vector3(-2.5f, 0f, 0f);
                    break;
                case WeaponAction.BowRelease:
                    positionImpulse = new Vector3(0f, 0.012f, 0.085f);
                    rotationImpulse = new Vector3(6.5f, 0f, 0f);
                    break;
                case WeaponAction.CrossbowFire:
                    positionImpulse = new Vector3(0f, 0.032f, -0.125f);
                    rotationImpulse = new Vector3(-11f, 1.5f, 0f);
                    break;
                case WeaponAction.CrossbowReload:
                    positionImpulse = new Vector3(0.008f, -0.028f, -0.040f);
                    rotationImpulse = new Vector3(4f, -2f, 1.5f);
                    break;
                case WeaponAction.FishingCast:
                    positionImpulse = new Vector3(0f, 0.045f, 0.110f);
                    rotationImpulse = new Vector3(-8f, 2f, 0f);
                    break;
                case WeaponAction.FishingCatch:
                    positionImpulse = new Vector3(0f, 0.070f, 0.030f);
                    rotationImpulse = new Vector3(-6f, 0f, 2f);
                    break;
            }

            actionVelocity += positionImpulse * intensity;
            actionRotationVelocity += rotationImpulse * intensity;
            actionVelocity = Vector3.ClampMagnitude(actionVelocity, 0.9f);
            actionRotationVelocity = Vector3.ClampMagnitude(actionRotationVelocity, 90f);
        }

        private void HandlePlayerLanded(float impactSpeed)
        {
            float intensity = Mathf.Clamp01(impactSpeed / 12f);
            actionVelocity += Vector3.down * (0.18f * intensity);
            actionRotationVelocity += new Vector3(5f * intensity, 0f, 0f);
        }

        private void HandlePlayerJumped()
        {
            actionVelocity += Vector3.up * 0.06f;
            actionRotationVelocity += new Vector3(-2f, 0f, 0f);
        }

        private bool HasActiveWeapon()
        {
            if (weaponManager == null) return false;
            Transform weapon = GetWeaponTransform(weaponManager.ActiveSlot);
            return weapon != null && weapon.gameObject.activeInHierarchy;
        }

        private Transform GetWeaponTransform(int slot)
        {
            if (weaponManager == null) return null;

            switch (slot)
            {
                case PlayerWeaponManager.SlotAxe: return weaponManager.Axe != null ? weaponManager.Axe.transform : null;
                case PlayerWeaponManager.SlotRifle: return weaponManager.Rifle != null ? weaponManager.Rifle.transform : null;
                case PlayerWeaponManager.SlotBow: return weaponManager.Bow != null ? weaponManager.Bow.transform : null;
                case PlayerWeaponManager.SlotCrossbow: return weaponManager.Crossbow != null ? weaponManager.Crossbow.transform : null;
                case PlayerWeaponManager.SlotFishingRod: return weaponManager.FishingRod != null ? weaponManager.FishingRod.transform : null;
                default: return null;
            }
        }

        private void SolveArm(ArmRig arm, Vector3 shoulder, Vector3 gripTarget, Quaternion handRotation)
        {
            if (arm == null) return;

            // The authored pose is the grip point on the weapon. The hand model
            // reaches that point from its wrist, so pull the IK endpoint back
            // by the grip offset inside the hand.
            Vector3 wrist = gripTarget;
            if (arm.UsesCustomHand)
            {
                Vector3 gripInPivot = Quaternion.Euler(handMeshEuler) * (handGripLocal * handVisualScale);
                wrist = gripTarget - handRotation * gripInPivot;
            }

            Vector3 toTarget = wrist - shoulder;
            float distance = toTarget.magnitude;
            float maxReach = Mathf.Max(0.05f, upperArmLength + forearmLength - 0.002f);
            if (distance > maxReach)
            {
                wrist = shoulder + toTarget.normalized * maxReach;
                toTarget = wrist - shoulder;
                distance = maxReach;
            }

            if (distance < 0.02f)
            {
                wrist = shoulder + Vector3.forward * 0.02f;
                toTarget = wrist - shoulder;
                distance = 0.02f;
            }

            Vector3 direction = toTarget / distance;
            float cosAngle = Mathf.Clamp(
                (upperArmLength * upperArmLength + distance * distance - forearmLength * forearmLength) /
                (2f * upperArmLength * distance), -1f, 1f);
            float sinAngle = Mathf.Sqrt(Mathf.Max(0f, 1f - cosAngle * cosAngle));

            Vector3 bendHint = Vector3.down * elbowDown + Vector3.right * (arm.IsRight ? elbowOut : -elbowOut);
            bendHint -= direction * Vector3.Dot(bendHint, direction);
            if (bendHint.sqrMagnitude < 0.0001f) bendHint = Vector3.down;
            bendHint.Normalize();

            Vector3 elbow = shoulder + direction * (upperArmLength * cosAngle) + bendHint * (upperArmLength * sinAngle);

            arm.UpperArm.localPosition = shoulder;
            arm.UpperArm.localRotation = Quaternion.LookRotation(elbow - shoulder, bendHint);
            arm.UpperArm.localScale = new Vector3(1f, 1f, upperArmLength);

            arm.Forearm.localPosition = elbow;
            arm.Forearm.localRotation = Quaternion.LookRotation(wrist - elbow, bendHint);
            arm.Forearm.localScale = new Vector3(1f, 1f, forearmLength);

            arm.Hand.localPosition = wrist;
            arm.Hand.localRotation = handRotation;
            arm.Hand.localScale = Vector3.one * handScale;
        }

        private ArmRig BuildArm(string name, bool isRight, Mesh upperMesh, Mesh forearmMesh, Mesh handMesh)
        {
            ArmRig arm = new ArmRig { IsRight = isRight };
            arm.UpperArm = CreateMeshObject(name + "_Upper", upperMesh, transform);
            arm.Forearm = CreateMeshObject(name + "_Fore", forearmMesh, transform);

            GameObject handPivot = new GameObject(name + "_Hand");
            handPivot.transform.SetParent(transform, false);
            arm.Hand = handPivot.transform;

            GameObject handModel = isRight ? rightHandModel : leftHandModel;
            if (!mirrorRightHandForBoth && !isRight) handModel = leftHandModel;
            else if (mirrorRightHandForBoth) handModel = rightHandModel;

            if (useProceduralFist)
            {
                arm.UsesCustomHand = true;
                GameObject visual = new GameObject("HandVisual", typeof(MeshFilter), typeof(MeshRenderer));
                visual.transform.SetParent(arm.Hand, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.Euler(handMeshEuler);
                rightHandBaseScale = Vector3.one * 100f;
                leftHandBaseScale = Vector3.one * 100f;
                visual.transform.localScale = Vector3.one * 100f * handVisualScale;

                MeshFilter filter = visual.GetComponent<MeshFilter>();
                filter.sharedMesh = BuildFistMesh(isRight);

                Renderer renderer = visual.GetComponent<Renderer>();
                renderer.sharedMaterial = handModelMaterial != null ? handModelMaterial : handMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                if (!armRenderers.Contains(renderer)) armRenderers.Add(renderer);
            }
            else if (handModel != null)
            {
                arm.UsesCustomHand = true;
                GameObject visual = Instantiate(handModel, arm.Hand);
                visual.name = "HandVisual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.Euler(handMeshEuler);
                if (isRight) rightHandBaseScale = visual.transform.localScale;
                else leftHandBaseScale = visual.transform.localScale;
                visual.transform.localScale = visual.transform.localScale * handVisualScale;

                if (!isRight && mirrorRightHandForBoth)
                {
                    MirrorHandMesh(visual.transform);
                }

                ApplyFistCurl(visual.transform, isRight);

                foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.sharedMaterial = handModelMaterial != null ? handModelMaterial : handMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    if (!armRenderers.Contains(renderer)) armRenderers.Add(renderer);
                }
            }
            else
            {
                CreateMeshObject(name + "_HandMesh", handMesh, arm.Hand);
            }

            return arm;
        }

        private Transform CreateMeshObject(string name, Mesh mesh, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;

            MeshFilter filter = go.GetComponent<MeshFilter>();
            filter.sharedMesh = mesh;

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = handMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            armRenderers.Add(renderer);

            return go.transform;
        }

        /// <summary>
        /// Mirrors the right-hand mesh on X so both hands use the closed,
        /// properly curled fingers of the right-hand source. The shipped left
        /// mesh has noticeably longer, open fingers and reads as a splayed
        /// hand in first person.
        /// </summary>
        private void MirrorHandMesh(Transform visual)
        {
            if (visual == null) return;

            MeshFilter meshFilter = visual.GetComponentInChildren<MeshFilter>(true);
            SkinnedMeshRenderer skinned = visual.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Mesh source = meshFilter != null && meshFilter.sharedMesh != null
                ? meshFilter.sharedMesh
                : skinned != null ? skinned.sharedMesh : null;
            if (source == null || !source.isReadable) return;

            Mesh mirrored = Instantiate(source);
            mirrored.name = source.name + "_Mirrored";
            mirrored.hideFlags = HideFlags.DontSave;

            Vector3[] vertices = mirrored.vertices;
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i].x = -vertices[i].x;
            }
            mirrored.vertices = vertices;

            int[] triangles = mirrored.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int temp = triangles[i + 1];
                triangles[i + 1] = triangles[i + 2];
                triangles[i + 2] = temp;
            }
            mirrored.triangles = triangles;
            mirrored.RecalculateNormals();
            mirrored.RecalculateBounds();

            if (meshFilter != null) meshFilter.sharedMesh = mirrored;
            else if (skinned != null) skinned.sharedMesh = mirrored;

            if (!mirroredHandMeshes.Contains(mirrored))
            {
                mirroredHandMeshes.Add(mirrored);
            }
        }

        /// <summary>
        /// The downloaded Low Poly Hands mesh is an open hand. Curling its
        /// finger vertices around the handle axis turns it into a real fist,
        /// so the fingers visibly wrap the weapon instead of splaying in the
        /// air. The original mesh is cloned, so the shared asset is untouched.
        /// </summary>
        private void ApplyFistCurl(Transform visual, bool isRight)
        {
            if (visual == null) return;

            MeshFilter meshFilter = visual.GetComponentInChildren<MeshFilter>(true);
            SkinnedMeshRenderer skinned = visual.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Mesh current = meshFilter != null && meshFilter.sharedMesh != null
                ? meshFilter.sharedMesh
                : skinned != null ? skinned.sharedMesh : null;

            if (!handSourceMeshes.TryGetValue(visual, out Mesh source))
            {
                source = current;
                if (source != null) handSourceMeshes[visual] = source;
            }

            if (source == null) return;

            if (!curlHandsIntoFists)
            {
                RestoreHandMesh(visual, source, meshFilter, skinned);
                return;
            }

            // Runtime vertex access requires Read/Write enabled on the model.
            // The FBX importer setting is enabled for the hand assets; if a
            // different model is missing it, fall back to the open hand.
            if (!source.isReadable) return;

            if (handFistMeshes.TryGetValue(visual, out Mesh previous) && previous != null)
            {
                DestroyMesh(previous);
            }

            Mesh fist = Instantiate(source);
            fist.name = source.name + "_Fist";
            fist.hideFlags = HideFlags.DontSave;

            Vector3[] vertices = fist.vertices;
            Bounds bounds = source.bounds;
            float width = Mathf.Max(0.00001f, bounds.size.x);
            float yMin = bounds.min.y;
            float yKnuckle = bounds.max.y - 0.22f * width;
            float zPivot = bounds.min.z + 0.55f * bounds.size.z;
            float fingerLength = Mathf.Max(0.00001f, yKnuckle - yMin);
            float thumbCut = 0.28f * width;
            float thumbMin = bounds.min.x + thumbCut;
            float thumbMax = bounds.max.x - thumbCut;

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 vertex = vertices[i];
                bool isThumb = isRight ? vertex.x < thumbMin : vertex.x > thumbMax;
                if (isThumb) continue;
                if (vertex.y >= yKnuckle) continue;

                float t = Mathf.Clamp01((yKnuckle - vertex.y) / fingerLength);
                float angle = fingerCurlAngle * Mathf.SmoothStep(0f, 1f, t) * Mathf.Deg2Rad;
                float dy = vertex.y - yKnuckle;
                float dz = vertex.z - zPivot;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                // Rotate the finger in the Y/Z plane. Positive X rotation
                // curls the fingertips toward the palm side of the fist.
                vertex.y = yKnuckle + cos * dy - sin * dz;
                vertex.z = zPivot + sin * dy + cos * dz;
                vertices[i] = vertex;
            }

            if (curlThumbs)
            {
                CurlThumb(vertices, bounds, isRight, thumbMin, thumbMax, zPivot);
            }

            fist.vertices = vertices;
            fist.RecalculateNormals();
            fist.RecalculateBounds();

            if (meshFilter != null)
            {
                meshFilter.sharedMesh = fist;
            }
            else if (skinned != null)
            {
                skinned.sharedMesh = fist;
            }

            handFistMeshes[visual] = fist;
        }

        private void RestoreHandMesh(Transform visual, Mesh source, MeshFilter meshFilter,
            SkinnedMeshRenderer skinned)
        {
            if (handFistMeshes.TryGetValue(visual, out Mesh previous) && previous != null)
            {
                DestroyMesh(previous);
                handFistMeshes.Remove(visual);
            }

            if (meshFilter != null) meshFilter.sharedMesh = source;
            else if (skinned != null) skinned.sharedMesh = source;
        }

        private static void DestroyMesh(Mesh mesh)
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }

        /// <summary>
        /// Folds the thumb across the curled fingers. The thumb is the large
        /// block on the outside of each hand; rotating it around its base
        /// keeps it out of the palm while closing the silhouette.
        /// </summary>
        private void CurlThumb(Vector3[] vertices, Bounds bounds, bool isRight,
            float thumbMin, float thumbMax, float zPivot)
        {
            if (Mathf.Abs(thumbCurlAngle) < 0.1f) return;

            // Thumb base sits just inside the side edge and around the
            // knuckle line; the tip is the furthest point on that side.
            float width = Mathf.Max(0.00001f, bounds.size.x);
            float baseX = isRight ? bounds.min.x + 0.38f * width : bounds.max.x - 0.38f * width;
            float baseY = bounds.max.y - 0.38f * width;
            float angle = thumbCurlAngle * Mathf.Deg2Rad * (isRight ? 1f : -1f);
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 vertex = vertices[i];
                bool isThumb = isRight ? vertex.x < thumbMin : vertex.x > thumbMax;
                if (!isThumb) continue;

                float dx = vertex.x - baseX;
                float dy = vertex.y - baseY;
                float dz = vertex.z - zPivot;

                // Fold the thumb across the palm (X/Y plane) and lift it
                // slightly so it rests on the curled index finger.
                float foldedX = cos * dx - sin * dy;
                float foldedY = sin * dx + cos * dy;
                vertex.x = baseX + foldedX;
                vertex.y = baseY + foldedY;
                vertex.z = zPivot + dz * 0.82f + 0.012f * width / 0.18f;
                vertices[i] = vertex;
            }
        }

        private void SetArmsActive(bool active)
        {
            if (rightArm != null)
            {
                if (rightArm.UpperArm != null) rightArm.UpperArm.gameObject.SetActive(active);
                if (rightArm.Forearm != null) rightArm.Forearm.gameObject.SetActive(active);
                if (rightArm.Hand != null) rightArm.Hand.gameObject.SetActive(active);
            }

            if (leftArm != null)
            {
                if (leftArm.UpperArm != null) leftArm.UpperArm.gameObject.SetActive(active);
                if (leftArm.Forearm != null) leftArm.Forearm.gameObject.SetActive(active);
                if (leftArm.Hand != null) leftArm.Hand.gameObject.SetActive(active);
            }
        }

        private void BuildMaterials()
        {
            Shader shader = Shader.Find("Custom/VertexColorLit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            handMaterial = new Material(shader)
            {
                name = "M_FPHands_Runtime",
                hideFlags = HideFlags.HideAndDontSave
            };

            if (handMaterial.HasProperty("_Color")) handMaterial.SetColor("_Color", Color.white);
            if (handMaterial.HasProperty("_BaseColor")) handMaterial.SetColor("_BaseColor", Color.white);
            if (handMaterial.HasProperty("_Smoothness")) handMaterial.SetFloat("_Smoothness", 0.18f);
            if (handMaterial.HasProperty("_Metallic")) handMaterial.SetFloat("_Metallic", 0.02f);
        }

        private void BuildGripTargets()
        {
            if (handSlot == null) return;

            EnsurePoseArray();
            for (int slot = 0; slot < PlayerWeaponManager.SlotCount; slot++)
            {
                grips[slot] = BuildGrip(GetWeaponTransform(slot), weaponPoses[slot]);
            }
        }

        private GripSet BuildGrip(Transform weapon, WeaponHandPose pose)
        {
            if (weapon == null || handSlot == null) return default;

            Vector3 rightWorld = handSlot.TransformPoint(pose.rightPosition);
            Vector3 leftWorld = handSlot.TransformPoint(pose.leftPosition);
            Quaternion rightLocalRotation = Quaternion.Euler(pose.rightRotation) *
                                            Quaternion.AngleAxis(rightHandRoll + pose.rightRoll, Vector3.forward);
            Quaternion leftLocalRotation = Quaternion.Euler(pose.leftRotation) *
                                           Quaternion.AngleAxis(leftHandRoll + pose.leftRoll, Vector3.forward);
            Quaternion rightWorldRotation = handSlot.rotation * rightLocalRotation;
            Quaternion leftWorldRotation = handSlot.rotation * leftLocalRotation;

            return new GripSet
            {
                Weapon = weapon,
                Renderers = weapon.GetComponentsInChildren<Renderer>(true),
                RightHandLocal = weapon.InverseTransformPoint(rightWorld),
                LeftHandLocal = weapon.InverseTransformPoint(leftWorld),
                RightHandRotation = Quaternion.Inverse(weapon.rotation) * rightWorldRotation,
                LeftHandRotation = Quaternion.Inverse(weapon.rotation) * leftWorldRotation
            };
        }

        /// <summary>
        /// Writes the built-in defaults into the serialized pose array. The
        /// values are expressed in HandSlot local space and are the starting
        /// point for tuning in the Hand Pose Editor.
        /// </summary>
        public void InitializeDefaultPoses()
        {
            ResolveReferences();
            EnsurePoseArray();

            Vector3 slotForward = handSlot != null ? handSlot.forward : Vector3.forward;
            Vector3 slotUp = handSlot != null ? handSlot.up : Vector3.up;
            Vector3 slotRight = handSlot != null ? handSlot.right : Vector3.right;

            Transform axe = GetWeaponTransform(PlayerWeaponManager.SlotAxe);
            Transform rifle = GetWeaponTransform(PlayerWeaponManager.SlotRifle);
            Transform bow = GetWeaponTransform(PlayerWeaponManager.SlotBow);
            Transform crossbow = GetWeaponTransform(PlayerWeaponManager.SlotCrossbow);
            Transform rod = GetWeaponTransform(PlayerWeaponManager.SlotFishingRod);

            Vector3 axeRight = WeaponPoint(axe, new Vector3(0f, -0.04f, 0f));
            Vector3 axeLeft = WeaponPoint(axe, new Vector3(0f, 0.14f, 0f));

            SetDefaultPose(
                PlayerWeaponManager.SlotAxe,
                axeRight,
                BuildGripRotation(axe != null ? axe.up : slotUp, slotForward, 0f),
                axeLeft,
                BuildGripRotation(axe != null ? axe.up : slotUp, slotForward, 0f));

            SetDefaultPose(
                PlayerWeaponManager.SlotRifle,
                WeaponPoint(rifle, new Vector3(-0.020f, -0.050f, 0.020f)),
                BuildGripRotation(slotUp, -slotForward, 8f),
                WeaponPoint(rifle, new Vector3(-0.060f, -0.060f, 0.280f)),
                BuildGripRotation(rifle != null ? rifle.forward : slotForward, -slotUp, 0f));

            SetDefaultPose(
                PlayerWeaponManager.SlotBow,
                WeaponPoint(bow, new Vector3(0f, 0f, -0.114f)),
                BuildGripRotation(GetVisualAxis(bow, Vector3.up), slotRight, 0f),
                WeaponPoint(bow, new Vector3(0f, 0f, -0.006f)),
                BuildGripRotation(GetVisualAxis(bow, Vector3.up), slotRight, 0f));

            SetDefaultPose(
                PlayerWeaponManager.SlotCrossbow,
                WeaponPoint(crossbow, new Vector3(-0.020f, -0.080f, 0.015f)),
                BuildGripRotation(slotUp, slotForward, 8f),
                WeaponPoint(crossbow, new Vector3(-0.100f, -0.050f, 0.40f)),
                BuildGripRotation(crossbow != null ? crossbow.forward : slotForward, -slotUp, 0f));

            SetDefaultPose(
                PlayerWeaponManager.SlotFishingRod,
                new Vector3(0.22f, 0.034f, 0.198f),
                BuildGripRotation(GetVisualAxis(rod, Vector3.forward), slotUp, 0f),
                new Vector3(0.22f, 0.094f, 0.410f),
                BuildGripRotation(GetVisualAxis(rod, Vector3.forward), slotUp, 0f));

            for (int slot = 0; slot < weaponPoses.Length; slot++)
            {
                weaponPoses[slot].rightRoll = GetDefaultRightRoll(slot);
                weaponPoses[slot].leftRoll = GetDefaultLeftRoll(slot);
            }

            poseRollVersion = CurrentPoseRollVersion;
            posesInitialized = true;
        }

        private void SetDefaultPose(int slot, Vector3 rightPosition, Quaternion rightWorldRotation,
            Vector3 leftPosition, Quaternion leftWorldRotation)
        {
            Quaternion slotRotation = handSlot != null ? handSlot.rotation : Quaternion.identity;
            Quaternion inverse = Quaternion.Inverse(slotRotation);

            weaponPoses[slot] = new WeaponHandPose
            {
                rightPosition = rightPosition,
                rightRotation = (inverse * rightWorldRotation).eulerAngles,
                leftPosition = leftPosition,
                leftRotation = (inverse * leftWorldRotation).eulerAngles
            };
        }

        /// <summary>Converts a point in a weapon's local space into HandSlot space.</summary>
        private Vector3 WeaponPoint(Transform weapon, Vector3 weaponLocalPoint)
        {
            if (weapon == null || handSlot == null) return Vector3.zero;
            return handSlot.InverseTransformPoint(weapon.TransformPoint(weaponLocalPoint));
        }

        private void OnValidate()
        {
            EnsurePoseArray();
            if (!Application.isPlaying && posesInitialized) MigratePoseRolls();
        }

        private static Quaternion BuildGripRotation(Vector3 axisWorld, Vector3 upWorld, float roll)
        {
            Vector3 axis = axisWorld.sqrMagnitude > 0.0001f ? axisWorld.normalized : Vector3.forward;
            Vector3 up = upWorld - axis * Vector3.Dot(upWorld, axis);
            if (up.sqrMagnitude < 0.0001f) up = Vector3.up - axis * Vector3.Dot(Vector3.up, axis);
            if (up.sqrMagnitude < 0.0001f) up = Vector3.right;
            up.Normalize();

            Quaternion rotation = Quaternion.LookRotation(axis, up);
            if (Mathf.Abs(roll) > 0.01f) rotation *= Quaternion.Euler(0f, 0f, roll);
            return rotation;
        }

        private Vector3 GetVisualAxis(Transform weapon, Vector3 localAxis)
        {
            if (weapon == null) return localAxis;

            Transform visual = weapon.Find("Visual");
            return visual != null ? visual.TransformDirection(localAxis) : weapon.TransformDirection(localAxis);
        }

        #region Procedural meshes

        private sealed class MeshData
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<int> Triangles = new List<int>();

            public int Add(Vector3 vertex, Color color)
            {
                Vertices.Add(vertex);
                Colors.Add(color);
                return Vertices.Count - 1;
            }

            public void Tri(int a, int b, int c)
            {
                Triangles.Add(a);
                Triangles.Add(b);
                Triangles.Add(c);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
            {
                int i0 = Add(a, color);
                int i1 = Add(b, color);
                int i2 = Add(c, color);
                int i3 = Add(d, color);
                Tri(i0, i1, i2);
                Tri(i0, i2, i3);
            }
        }

        private Mesh BuildArmTubeMesh(string name, float startRadius, float endRadius,
            Color startColor, Color endColor, bool cuff)
        {
            MeshData data = new MeshData();
            const int sides = 8;
            Vector3[] rings = { Vector3.zero, new Vector3(0f, 0f, 0.42f), new Vector3(0f, 0f, 0.72f), new Vector3(0f, 0f, 1f) };
            Color[] colors = cuff
                ? new[] { startColor, startColor, endColor, endColor }
                : new[] { startColor, startColor, endColor, endColor };
            float[] radii = cuff
                ? new[] { startRadius, Mathf.Lerp(startRadius, endRadius, 0.5f), endRadius * 1.05f, endRadius * 0.88f }
                : new[] { startRadius, Mathf.Lerp(startRadius, endRadius, 0.5f), Mathf.Lerp(startRadius, endRadius, 0.8f), endRadius };

            for (int r = 0; r < rings.Length; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    float angle = (s / (float)sides) * Mathf.PI * 2f;
                    Vector3 offset = new Vector3(Mathf.Cos(angle) * radii[r], Mathf.Sin(angle) * radii[r], 0f);
                    data.Add(rings[r] + offset, colors[r]);
                }
            }

            for (int r = 0; r < rings.Length - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int next = (s + 1) % sides;
                    int a = r * sides + s;
                    int b = r * sides + next;
                    int c = (r + 1) * sides + next;
                    int d = (r + 1) * sides + s;
                    data.Tri(a, b, c);
                    data.Tri(a, c, d);
                }
            }

            // Caps.
            for (int s = 1; s < sides - 1; s++)
            {
                data.Tri(0, s + 1, s);
                int last = (rings.Length - 1) * sides;
                data.Tri(last, last + s, last + s + 1);
            }

            return BuildMesh(name, data);
        }

        private Mesh BuildHandMesh(string name, bool mirror)
        {
            MeshData data = new MeshData();
            float sign = mirror ? -1f : 1f;

            // A compact gloved mitten. Rounded sections read as a hand from
            // any angle and avoid the spiky look of separate finger boxes.
            AddTubeSection(data, 0.000f, 0.030f, 0.048f, 0.052f, cuffColor, cuffColor);
            AddTubeSection(data, 0.030f, 0.112f, 0.052f, 0.046f, gloveColor, gloveColor);
            AddTubeSection(data, 0.112f, 0.158f, 0.046f, 0.036f, skinColor, skinColor);

            // Thumb wrapped around the grip.
            AddBox(data, new Vector3(-0.052f * sign, 0.0f, 0.070f),
                new Vector3(0.030f, 0.036f, 0.055f), gloveColor, sign);
            AddBox(data, new Vector3(-0.052f * sign, 0.0f, 0.104f),
                new Vector3(0.028f, 0.030f, 0.026f), skinColor, sign);

            return BuildMesh(name, data);
        }

        /// <summary>
        /// Builds a clean low-poly fist. The source Low Poly Hands mesh is an
        /// open hand with large knuckle triangles, so curling its vertices
        /// stretches those triangles into spikes. A dedicated fist made of
        /// finger tubes wrapped around the handle reads correctly from every
        /// angle and matches the blocky arms.
        /// </summary>
        private Mesh BuildFistMesh(bool isRight)
        {
            MeshData right = BuildRightFistData();
            if (!isRight)
            {
                for (int i = 0; i < right.Vertices.Count; i++)
                {
                    Vector3 vertex = right.Vertices[i];
                    right.Vertices[i] = new Vector3(-vertex.x, vertex.y, vertex.z);
                }

                for (int i = 0; i < right.Triangles.Count; i += 3)
                {
                    int a = right.Triangles[i];
                    int b = right.Triangles[i + 1];
                    int c = right.Triangles[i + 2];
                    right.Triangles[i + 1] = c;
                    right.Triangles[i + 2] = b;
                }
            }

            // The imported mesh stores raw FBX units at 1/100 scale. Keeping
            // the same convention lets the existing grip offsets and visual
            // scale continue to work.
            for (int i = 0; i < right.Vertices.Count; i++)
            {
                right.Vertices[i] *= 0.01f;
            }

            return BuildMesh(isRight ? "FP_Fist_R" : "FP_Fist_L", right);
        }

        private MeshData BuildRightFistData()
        {
            MeshData data = new MeshData();
            Color skin = skinColor;
            Color glove = gloveColor;
            Color cuff = cuffColor;

            // 1. Wrist cuff bridge: starts right at visual origin (0,0,0) where FP_Forearm ends
            //    and flows cleanly into the leather glove palm at (0, 0.018, 0.078).
            AddTube(data, new[]
            {
                new Vector3(0f, 0.000f, 0.000f),
                new Vector3(0f, 0.008f, 0.036f),
                new Vector3(0f, 0.016f, 0.072f)
            }, 0.032f, 8, cuff);

            // 2. Fingerless leather glove body (back of hand + palm heel)
            AddBox(data, new Vector3(0f, 0.018f, 0.088f),
                new Vector3(0.132f, 0.068f, 0.052f), glove, 1f);
            AddBox(data, new Vector3(0f, -0.002f, 0.084f),
                new Vector3(0.120f, 0.038f, 0.038f), glove, 1f);

            // 3. Four sleek wrapped fingers hugging the handle at (Y=-0.015, Z=0.060)
            //    without bulbous joint cubes: leather knuckle cap + skin finger wraps.
            float[] fingerX = { -0.046f, -0.016f, 0.014f, 0.044f };
            for (int finger = 0; finger < fingerX.Length; finger++)
            {
                // Knuckle base in glove leather
                AddBox(data, new Vector3(fingerX[finger], -0.006f, 0.092f),
                    new Vector3(0.027f, 0.024f, 0.022f), glove, 1f);

                Vector3[] arc = new Vector3[5];
                for (int i = 0; i < arc.Length; i++)
                {
                    float angle = Mathf.Lerp(65f, 290f, i / (float)(arc.Length - 1)) * Mathf.Deg2Rad;
                    arc[i] = new Vector3(
                        fingerX[finger],
                        -0.015f + Mathf.Cos(angle) * 0.030f,
                        0.060f + Mathf.Sin(angle) * 0.030f);
                }
                AddTube(data, arc, 0.0125f, 6, skin);
            }

            // 4. Thumb resting cleanly along the upper edge of the index finger
            Vector3[] thumb =
            {
                new Vector3(-0.066f, 0.020f, 0.076f),
                new Vector3(-0.056f, 0.000f, 0.052f),
                new Vector3(-0.030f, -0.022f, 0.040f),
                new Vector3(-0.006f, -0.014f, 0.046f)
            };
            AddTube(data, thumb, 0.014f, 6, skin);
            AddBox(data, new Vector3(-0.064f, 0.018f, 0.076f),
                new Vector3(0.026f, 0.030f, 0.026f), glove, 1f);

            return data;
        }

        private static void AddTube(MeshData data, Vector3[] points, float radius, int sides, Color color)
        {
            if (points == null || points.Length < 2) return;

            int start = data.Vertices.Count;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 tangent;
                if (i == 0) tangent = points[1] - points[0];
                else if (i == points.Length - 1) tangent = points[i] - points[i - 1];
                else tangent = points[i + 1] - points[i - 1];
                if (tangent.sqrMagnitude < 0.0000001f) tangent = Vector3.forward;
                tangent.Normalize();

                Vector3 side = Vector3.right - tangent * Vector3.Dot(Vector3.right, tangent);
                if (side.sqrMagnitude < 0.000001f)
                {
                    side = Vector3.up - tangent * Vector3.Dot(Vector3.up, tangent);
                }
                side.Normalize();
                Vector3 perp = Vector3.Cross(tangent, side).normalized;

                for (int s = 0; s < sides; s++)
                {
                    float angle = s / (float)sides * Mathf.PI * 2f;
                    Vector3 offset = side * (Mathf.Cos(angle) * radius) +
                                     perp * (Mathf.Sin(angle) * radius);
                    data.Add(points[i] + offset, color);
                }
            }

            for (int i = 0; i < points.Length - 1; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int next = (s + 1) % sides;
                    int a = start + i * sides + s;
                    int b = start + i * sides + next;
                    int c = start + (i + 1) * sides + next;
                    int d = start + (i + 1) * sides + s;
                    data.Tri(a, b, c);
                    data.Tri(a, c, d);
                }
            }

            // Caps. Small boxes at the finger/thumb ends hide most of them,
            // but the wrist and arc ends stay closed as well.
            int firstCenter = data.Add(points[0], color);
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                data.Tri(firstCenter, start + next, start + s);
            }

            int lastRing = start + (points.Length - 1) * sides;
            int lastCenter = data.Add(points[points.Length - 1], color);
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                data.Tri(lastCenter, lastRing + s, lastRing + next);
            }
        }

        private static void AddTubeSection(MeshData data, float z0, float z1, float r0, float r1,
            Color color0, Color color1)
        {
            const int sides = 8;
            int start = data.Vertices.Count;

            for (int ring = 0; ring < 2; ring++)
            {
                float z = ring == 0 ? z0 : z1;
                float radius = ring == 0 ? r0 : r1;
                Color color = ring == 0 ? color0 : color1;
                for (int s = 0; s < sides; s++)
                {
                    float angle = s / (float)sides * Mathf.PI * 2f;
                    data.Add(new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, z), color);
                }
            }

            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                int a = start + s;
                int b = start + next;
                int c = start + sides + next;
                int d = start + sides + s;
                data.Tri(a, b, c);
                data.Tri(a, c, d);
            }

            for (int s = 1; s < sides - 1; s++)
            {
                data.Tri(start, start + s + 1, start + s);
                int last = start + sides;
                data.Tri(last, last + s, last + s + 1);
            }
        }

        private static void AddBox(MeshData data, Vector3 center, Vector3 size, Color color, float sign)
        {
            Vector3 half = size * 0.5f;
            Vector3 p000 = center + new Vector3(-half.x * sign, -half.y, -half.z);
            Vector3 p100 = center + new Vector3(half.x * sign, -half.y, -half.z);
            Vector3 p110 = center + new Vector3(half.x * sign, half.y, -half.z);
            Vector3 p010 = center + new Vector3(-half.x * sign, half.y, -half.z);
            Vector3 p001 = center + new Vector3(-half.x * sign, -half.y, half.z);
            Vector3 p101 = center + new Vector3(half.x * sign, -half.y, half.z);
            Vector3 p111 = center + new Vector3(half.x * sign, half.y, half.z);
            Vector3 p011 = center + new Vector3(-half.x * sign, half.y, half.z);

            if (sign > 0f)
            {
                data.Quad(p000, p100, p110, p010, color);
                data.Quad(p001, p011, p111, p101, color);
                data.Quad(p000, p001, p101, p100, color);
                data.Quad(p010, p110, p111, p011, color);
                data.Quad(p000, p010, p011, p001, color);
                data.Quad(p100, p101, p111, p110, color);
            }
            else
            {
                // Mirrored winding keeps the left hand's normals facing out.
                data.Quad(p010, p110, p100, p000, color);
                data.Quad(p101, p111, p011, p001, color);
                data.Quad(p100, p101, p001, p000, color);
                data.Quad(p011, p111, p110, p010, color);
                data.Quad(p001, p011, p010, p000, color);
                data.Quad(p110, p111, p101, p100, color);
            }
        }

        private static Mesh BuildMesh(string name, MeshData data)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.SetVertices(data.Vertices);
            mesh.SetColors(data.Colors);
            mesh.SetTriangles(data.Triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        #endregion
    }
}
