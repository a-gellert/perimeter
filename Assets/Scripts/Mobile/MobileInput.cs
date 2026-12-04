using UnityEngine;

namespace Perimeter.Mobile
{
    /// <summary>
    /// Touch input state shared by the runtime mobile HUD and gameplay
    /// components. On desktop the same components fall back to the legacy
    /// Input Manager, so both control schemes remain available.
    /// </summary>
    public static class MobileInput
    {
        public static bool Enabled;

        public static Vector2 Move;
        public static Vector2 LookDelta;

        public static bool SprintHeld;
        public static bool AimHeld;
        public static bool AttackHeld;
        public static bool DiveHeld;

        public static bool AttackPressed;
        public static bool AttackReleased;
        public static bool JumpPressed;
        public static bool InteractPressed;
        public static bool ReloadPressed;
        public static bool EatPressed;
        public static bool DropLogPressed;
        public static bool PausePressed;

        public static int WeaponSlotPressed = -1;

        /// <summary>
        /// Kept for callers that only need a device check. The actual control
        /// routing lives in <see cref="PerimeterInput"/>.
        /// </summary>
        public static bool IsMobileDevice => PerimeterInput.IsMobile;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Enabled = false;
            ResetAll();
        }

        public static void AddLook(Vector2 delta)
        {
            if (Enabled) LookDelta += delta;
        }

        public static Vector2 ConsumeLook()
        {
            Vector2 delta = LookDelta;
            LookDelta = Vector2.zero;
            return delta;
        }

        public static bool ConsumeAttackPressed()
        {
            bool value = AttackPressed;
            AttackPressed = false;
            return value;
        }

        public static bool ConsumeAttackReleased()
        {
            bool value = AttackReleased;
            AttackReleased = false;
            return value;
        }

        public static bool ConsumeJump()
        {
            bool value = JumpPressed;
            JumpPressed = false;
            return value;
        }

        public static bool ConsumeInteract()
        {
            bool value = InteractPressed;
            InteractPressed = false;
            return value;
        }

        public static bool ConsumeReload()
        {
            bool value = ReloadPressed;
            ReloadPressed = false;
            return value;
        }

        public static bool ConsumeEat()
        {
            bool value = EatPressed;
            EatPressed = false;
            return value;
        }

        public static bool ConsumeDropLog()
        {
            bool value = DropLogPressed;
            DropLogPressed = false;
            return value;
        }

        public static bool ConsumePause()
        {
            bool value = PausePressed;
            PausePressed = false;
            return value;
        }

        public static void RequestWeaponSlot(int slot)
        {
            WeaponSlotPressed = slot;
        }

        public static int ConsumeWeaponSlot()
        {
            int value = WeaponSlotPressed;
            WeaponSlotPressed = -1;
            return value;
        }

        public static void SetHold(MobileHoldAction action, bool held)
        {
            switch (action)
            {
                case MobileHoldAction.Sprint: SprintHeld = held; break;
                case MobileHoldAction.Aim: AimHeld = held; break;
                case MobileHoldAction.Dive: DiveHeld = held; break;
                case MobileHoldAction.Attack:
                    if (held && !AttackHeld) AttackPressed = true;
                    if (!held && AttackHeld) AttackReleased = true;
                    AttackHeld = held;
                    break;
            }
        }

        public static void ResetAll()
        {
            Move = Vector2.zero;
            LookDelta = Vector2.zero;
            SprintHeld = false;
            AimHeld = false;
            AttackHeld = false;
            DiveHeld = false;
            AttackPressed = false;
            AttackReleased = false;
            JumpPressed = false;
            InteractPressed = false;
            ReloadPressed = false;
            EatPressed = false;
            DropLogPressed = false;
            PausePressed = false;
            WeaponSlotPressed = -1;
        }

        /// <summary>Clears one-shot edges after gameplay Update has run.</summary>
        public static void ClearFrameEdges()
        {
            AttackPressed = false;
            AttackReleased = false;
            JumpPressed = false;
            InteractPressed = false;
            ReloadPressed = false;
            EatPressed = false;
            DropLogPressed = false;
            PausePressed = false;
            WeaponSlotPressed = -1;
        }
    }

    public enum MobileHoldAction
    {
        Sprint,
        Aim,
        Attack,
        Dive
    }
}
