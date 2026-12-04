using System;
using UnityEngine;

namespace Perimeter.Mobile
{
    public enum ControlScheme
    {
        Desktop,
        Mobile
    }

    /// <summary>
    /// Single source of truth for the active control scheme. Desktop builds use
    /// keyboard/mouse only; Android and touch WebGL use the touch HUD only.
    /// Gameplay code never branches on "is the touch UI currently visible" —
    /// it asks this router for the active scheme.
    /// </summary>
    public static class PerimeterInput
    {
        public static ControlScheme Scheme { get; private set; } = ControlScheme.Desktop;

        public static bool IsMobile => Scheme == ControlScheme.Mobile;
        public static bool IsDesktop => Scheme == ControlScheme.Desktop;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            RefreshScheme();
            MobileInput.ResetAll();
        }

        public static void RefreshScheme()
        {
            bool preview = PlayerPrefs.GetInt("Perimeter.MobilePreview", 0) == 1;

            // On WebGL, Unity does not mark mobile browsers as mobile platforms.
            // Use the browser OS string rather than touch support alone so a
            // Windows touchscreen laptop still gets the desktop controls.
            string os = SystemInfo.operatingSystem ?? string.Empty;
            bool mobileOs =
                os.IndexOf("Android", StringComparison.OrdinalIgnoreCase) >= 0 ||
                os.IndexOf("iOS", StringComparison.OrdinalIgnoreCase) >= 0 ||
                os.IndexOf("iPhone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                os.IndexOf("iPad", StringComparison.OrdinalIgnoreCase) >= 0;

            bool touchBrowser =
                Application.platform == RuntimePlatform.WebGLPlayer &&
                (SystemInfo.deviceType == DeviceType.Handheld || mobileOs);

            Scheme = (preview || Application.isMobilePlatform || touchBrowser)
                ? ControlScheme.Mobile
                : ControlScheme.Desktop;
        }

        #region Movement / camera

        public static Vector2 Move
        {
            get
            {
                if (IsMobile)
                {
                    return MobileInput.Enabled ? MobileInput.Move : Vector2.zero;
                }

                return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            }
        }

        public static Vector2 ConsumeLook()
        {
            if (IsMobile)
            {
                if (!MobileInput.Enabled) return Vector2.zero;

                // Touch drags are in pixels; scale to the same range as the
                // desktop mouse axes before sensitivity is applied.
                return MobileInput.ConsumeLook() * 0.05f;
            }

            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
        }

        public static bool SprintHeld
        {
            get
            {
                if (IsMobile) return MobileInput.Enabled && MobileInput.SprintHeld;
                return Input.GetKey(KeyCode.LeftShift);
            }
        }

        public static bool ConsumeJump()
        {
            if (IsMobile) return MobileInput.Enabled && MobileInput.ConsumeJump();
            return Input.GetButtonDown("Jump");
        }

        #endregion

        #region Interaction

        public static bool ConsumeInteract()
        {
            if (IsMobile) return MobileInput.Enabled && MobileInput.ConsumeInteract();
            return Input.GetKeyDown(KeyCode.E);
        }

        public static bool ConsumeDropLog()
        {
            if (IsMobile) return MobileInput.Enabled && MobileInput.ConsumeDropLog();
            return Input.GetKeyDown(KeyCode.G);
        }

        public static bool ConsumeEat()
        {
            if (IsMobile) return MobileInput.Enabled && MobileInput.ConsumeEat();
            return Input.GetKeyDown(KeyCode.H);
        }

        #endregion

        #region Weapons

        public static int ConsumeWeaponSlot()
        {
            if (IsMobile)
            {
                return MobileInput.Enabled ? MobileInput.ConsumeWeaponSlot() : -1;
            }

            if (Input.GetKeyDown(KeyCode.Alpha1)) return 0;
            if (Input.GetKeyDown(KeyCode.Alpha2)) return 1;
            if (Input.GetKeyDown(KeyCode.Alpha3)) return 2;
            if (Input.GetKeyDown(KeyCode.Alpha4)) return 3;
            if (Input.GetKeyDown(KeyCode.Alpha5)) return 4;
            return -1;
        }

        public static bool ConsumeAttackPressed()
        {
            if (IsMobile) return MobileInput.Enabled && MobileInput.ConsumeAttackPressed();
            return Input.GetMouseButtonDown(0);
        }

        public static bool ConsumeAttackReleased()
        {
            if (IsMobile) return MobileInput.Enabled && MobileInput.ConsumeAttackReleased();
            return Input.GetMouseButtonUp(0);
        }

        public static bool AttackHeld
        {
            get
            {
                if (IsMobile) return MobileInput.Enabled && MobileInput.AttackHeld;
                return Input.GetMouseButton(0);
            }
        }

        public static bool AimHeld
        {
            get
            {
                if (IsMobile) return MobileInput.Enabled && MobileInput.AimHeld;
                return Input.GetMouseButton(1);
            }
        }

        public static bool ConsumeReload()
        {
            if (IsMobile) return MobileInput.Enabled && MobileInput.ConsumeReload();
            return Input.GetKeyDown(KeyCode.R);
        }

        #endregion
    }
}
