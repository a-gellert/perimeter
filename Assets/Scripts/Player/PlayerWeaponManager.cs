using UnityEngine;
using Perimeter.Core;
using Perimeter.Mobile;

namespace Perimeter.Player
{
    /// <summary>
    /// Manages the player's quick slots (1 axe, 2 rifle, 3 bow, 4 crossbow,
    /// 5 fishing rod), scroll-wheel cycling and routing of mouse input to the
    /// active tool. Weapon input is suspended while the Warden's tablet
    /// (Architect Mode) is open.
    /// </summary>
    public class PlayerWeaponManager : MonoBehaviour
    {
        public const int SlotAxe = 0;
        public const int SlotRifle = 1;
        public const int SlotBow = 2;
        public const int SlotCrossbow = 3;
        public const int SlotFishingRod = 4;
        public const int SlotCount = 5;

        [Header("Weapons")]
        [SerializeField] private PlayerAxe axe;
        [SerializeField] private PlayerRifle rifle;
        [SerializeField] private PlayerBow bow;
        [SerializeField] private PlayerCrossbow crossbow;
        [SerializeField] private PlayerFishingRod fishingRod;

        private int activeSlot = SlotAxe;
        private bool isArchitectMode = false;
        private bool isCarryingLogs = false;

        public int ActiveSlot => activeSlot;
        public bool IsCarryingLogs => isCarryingLogs;
        public PlayerAxe Axe => axe;
        public PlayerRifle Rifle => rifle;
        public PlayerBow Bow => bow;
        public PlayerCrossbow Crossbow => crossbow;
        public PlayerFishingRod FishingRod => fishingRod;
        public bool IsArchitectMode => isArchitectMode;

        private void Start()
        {
            SelectWeapon(SlotAxe);
            if (EconomyManager.Instance != null)
            {
                HandleLogsCarriedChanged(EconomyManager.Instance.PlayerLogs,
                    EconomyManager.Instance.MaxShoulderLogs);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnCameraModeChanged += HandleCameraModeChanged;
            GameEvents.OnLogsCarriedChanged += HandleLogsCarriedChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnCameraModeChanged -= HandleCameraModeChanged;
            GameEvents.OnLogsCarriedChanged -= HandleLogsCarriedChanged;
            if (rifle != null) rifle.SetAiming(false);
            if (bow != null) bow.CancelDraw();
        }

        private void HandleLogsCarriedChanged(int count, int maxCapacity)
        {
            bool carrying = count > 0;
            if (carrying == isCarryingLogs) return;

            isCarryingLogs = carrying;

            if (carrying)
            {
                if (rifle != null) rifle.SetAiming(false);
                if (bow != null) bow.CancelDraw();
                if (crossbow != null) crossbow.StopAllCoroutines();
                SetWeaponsVisible(false);
            }
            else if (!isArchitectMode)
            {
                SetWeaponsVisible(true);
            }
        }

        private void HandleCameraModeChanged(CameraMode mode)
        {
            isArchitectMode = (mode == CameraMode.ARCHITECT);

            if (isArchitectMode)
            {
                if (rifle != null) rifle.SetAiming(false);
                if (bow != null) bow.CancelDraw();
                SetWeaponsVisible(false);
            }
            else
            {
                SetWeaponsVisible(true);
            }
        }

        private void Update()
        {
            // The tablet owns all combat input while it is open.
            if (isArchitectMode) return;

            int requested = PerimeterInput.ConsumeWeaponSlot();
            if (requested >= 0) SelectWeapon(requested);

            if (PerimeterInput.IsDesktop)
            {
                float scroll = Input.GetAxis("Mouse ScrollWheel");
                if (scroll > 0.05f) CycleWeapon(-1);
                else if (scroll < -0.05f) CycleWeapon(1);
            }

            if (PerimeterInput.ConsumeAttackPressed()) TriggerPrimaryDown();
            if (PerimeterInput.ConsumeAttackReleased()) TriggerPrimaryUp();

            bool primaryHeld = PerimeterInput.AttackHeld;
            bool aimHeld = PerimeterInput.AimHeld;

            if (activeSlot == SlotFishingRod && fishingRod != null)
            {
                fishingRod.PrimaryHold(primaryHeld);
            }

            if (rifle != null && activeSlot == SlotRifle)
            {
                rifle.SetAiming(aimHeld);
            }

            bool reload = PerimeterInput.ConsumeReload();
            if (activeSlot == SlotCrossbow && crossbow != null && reload)
            {
                crossbow.StartReload();
            }
        }

        public void CycleWeapon(int direction)
        {
            if (direction == 0) return;
            int next = (activeSlot + (direction > 0 ? 1 : -1) + SlotCount) % SlotCount;
            SelectWeapon(next);
        }

        public void SelectWeapon(int slot)
        {
            activeSlot = Mathf.Clamp(slot, 0, SlotCount - 1);

            if (bow != null) bow.CancelDraw();
            if (rifle != null) rifle.SetAiming(false);

            if (!isArchitectMode)
            {
                SetWeaponsVisible(true);
            }

            GameEvents.TriggerWeaponChanged(activeSlot, GetWeaponDisplayName(activeSlot));
        }

        public static string GetWeaponDisplayName(int slot)
        {
            switch (slot)
            {
                case SlotAxe: return "ТОПОР";
                case SlotRifle: return "ТОЗ-16";
                case SlotBow: return "ЛУК";
                case SlotCrossbow: return "АРБАЛЕТ";
                case SlotFishingRod: return "УДОЧКА";
                default: return "ОРУЖИЕ";
            }
        }

        private void SetWeaponsVisible(bool visible)
        {
            bool show = visible && !isCarryingLogs;
            if (axe != null) axe.gameObject.SetActive(show && activeSlot == SlotAxe);
            if (rifle != null) rifle.gameObject.SetActive(show && activeSlot == SlotRifle);
            if (bow != null) bow.gameObject.SetActive(show && activeSlot == SlotBow);
            if (crossbow != null) crossbow.gameObject.SetActive(show && activeSlot == SlotCrossbow);
            if (fishingRod != null) fishingRod.gameObject.SetActive(show && activeSlot == SlotFishingRod);
        }

        /// <summary>Kept for callers that only know "attack".</summary>
        public void TriggerPrimaryAttack()
        {
            TriggerPrimaryDown();
        }

        public void TriggerPrimaryDown()
        {
            if (isArchitectMode || isCarryingLogs) return;

            switch (activeSlot)
            {
                case SlotAxe:
                    if (axe != null && axe.gameObject.activeSelf) axe.SwingAxe();
                    break;
                case SlotRifle:
                    if (rifle != null && rifle.gameObject.activeSelf) rifle.Shoot();
                    break;
                case SlotBow:
                    if (bow != null && bow.gameObject.activeSelf) bow.BeginDraw();
                    break;
                case SlotCrossbow:
                    if (crossbow != null && crossbow.gameObject.activeSelf)
                    {
                        if (!crossbow.Fire())
                        {
                            crossbow.StartReload();
                        }
                    }
                    break;
                case SlotFishingRod:
                    if (fishingRod != null && fishingRod.gameObject.activeSelf) fishingRod.PrimaryDown();
                    break;
            }
        }

        public void TriggerPrimaryUp()
        {
            if (isArchitectMode || isCarryingLogs) return;

            switch (activeSlot)
            {
                case SlotBow:
                    if (bow != null && bow.gameObject.activeSelf) bow.ReleaseShot();
                    break;
                case SlotFishingRod:
                    if (fishingRod != null && fishingRod.gameObject.activeSelf) fishingRod.PrimaryUp();
                    break;
            }
        }
    }
}
