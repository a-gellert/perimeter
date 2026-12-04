using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Perimeter.Building;
using Perimeter.Core;
using Perimeter.Player;
using Perimeter.UI;

namespace Perimeter.Mobile
{
    /// <summary>
    /// Runtime touch HUD: left stick, right look area, action cluster, weapon
    /// slots, pause and the mobile Architect place button.
    /// </summary>
    public class MobileControlsUI : MonoBehaviour
    {
        private sealed class SafePanel
        {
            public RectTransform Rect;
            public Vector2 OriginalPosition;
        }

        private Canvas canvas;
        private RectTransform safeRoot;
        private GameObject fpvRoot;
        private GameObject architectRoot;
        private bool isArchitectMode;
        private bool built;

        private readonly List<SafePanel> safePanels = new List<SafePanel>();
        private bool hudPanelsCached;
        private int lastScreenWidth;
        private int lastScreenHeight;
        private Rect lastSafeArea;
        private float mobileLayoutWarmupUntil;

        private static Sprite circleSprite;

        public void Initialize(Canvas targetCanvas)
        {
            canvas = targetCanvas;
            Build();
        }

        private void OnEnable()
        {
            GameEvents.OnCameraModeChanged += HandleCameraModeChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnCameraModeChanged -= HandleCameraModeChanged;
            ResetTouchState();
        }

        private void Start()
        {
            if (!built) Build();

            if (canvas == null) canvas = GetComponentInParent<Canvas>();

            mobileLayoutWarmupUntil = Time.time + 5f;
            StartCoroutine(InitializeSafeAreaAfterLayout());

            if (PerimeterInput.IsMobile)
            {
                Application.targetFrameRate = 60;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
                Input.simulateMouseWithTouches = false;

                AdaptiveUIScale adaptive = canvas != null ? canvas.GetComponent<AdaptiveUIScale>() : null;
                if (adaptive != null) adaptive.SetMinimumScale(0.8f);
            }
        }

        private void OnDestroy()
        {
            if (!PerimeterInput.IsMobile)
            {
                Input.simulateMouseWithTouches = true;
            }
        }

        private void HandleCameraModeChanged(CameraMode mode)
        {
            isArchitectMode = mode == CameraMode.ARCHITECT;
            RefreshVisibility();
            if (isArchitectMode) ApplyArchitectText();
        }

        private void Update()
        {
            if (MobileInput.ConsumePause())
            {
                PauseMenu pauseMenu = FindFirstObjectByType<PauseMenu>();
                if (pauseMenu != null) pauseMenu.TogglePause();
            }

            RefreshVisibility();

            if (Time.time < mobileLayoutWarmupUntil && Time.frameCount % 15 == 0)
            {
                // HUDController and GameUIRoot create/reposition panels during
                // their own Start calls; keep reasserting the mobile layout for
                // the first few seconds so script execution order cannot win.
                ApplyHudLayout();
                ApplySafeArea();
            }
            else if (!hudPanelsCached && Time.frameCount % 30 == 0)
            {
                ApplyHudLayout();
                ApplySafeArea();
            }

            if (Screen.width != lastScreenWidth ||
                Screen.height != lastScreenHeight ||
                Screen.safeArea != lastSafeArea)
            {
                ApplySafeArea();
            }
        }

        private void LateUpdate()
        {
            MobileInput.LookDelta = Vector2.zero;
            MobileInput.ClearFrameEdges();
        }

        private void RefreshVisibility()
        {
            bool modal = (GameUIRoot.Instance != null && GameUIRoot.Instance.IsModalOpen) ||
                         Time.timeScale <= 0f ||
                         SleepDialog.IsOpen;

            bool active = !modal;
            MobileInput.Enabled = active;

            if (!active)
            {
                ResetTouchState();
            }

            if (fpvRoot != null) fpvRoot.SetActive(active && !isArchitectMode);
            if (architectRoot != null) architectRoot.SetActive(active && isArchitectMode);
        }

        private static void ResetTouchState()
        {
            MobileInput.ResetAll();
        }

        #region Construction

        private void Build()
        {
            if (built) return;
            built = true;

            if (canvas == null) canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                Debug.LogWarning("[MobileControlsUI] No Canvas found; mobile controls disabled.");
                enabled = false;
                return;
            }

            Font font = PerimeterFonts.Cyrillic;

            RectTransform root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            root.SetAsLastSibling();

            safeRoot = CreateRect("SafeArea", root);
            safeRoot.anchorMin = Vector2.zero;
            safeRoot.anchorMax = Vector2.one;
            safeRoot.offsetMin = Vector2.zero;
            safeRoot.offsetMax = Vector2.zero;

            fpvRoot = CreateRect("FPV", safeRoot).gameObject;
            Stretch((RectTransform)fpvRoot.transform);

            RectTransform look = CreateRect("LookArea", fpvRoot.transform, typeof(Image));
            look.anchorMin = new Vector2(0.24f, 0.28f);
            look.anchorMax = Vector2.one;
            look.offsetMin = Vector2.zero;
            look.offsetMax = Vector2.zero;
            Image lookImage = look.GetComponent<Image>();
            lookImage.color = new Color(0f, 0f, 0f, 0f);
            lookImage.raycastTarget = true;
            look.gameObject.AddComponent<MobileLookArea>();

            BuildJoystick(fpvRoot.transform);
            BuildActionButtons(fpvRoot.transform, font);
            BuildWeaponSlots(fpvRoot.transform, font);
            BuildPauseButton(fpvRoot.transform, font);

            architectRoot = CreateRect("Architect", safeRoot).gameObject;
            Stretch((RectTransform)architectRoot.transform);
            BuildArchitectPlaceButton(architectRoot.transform, font);
            architectRoot.SetActive(false);

            RefreshVisibility();
        }

        private void BuildJoystick(Transform parent)
        {
            RectTransform joy = CreateRect("Joystick", parent, typeof(Image));
            joy.anchorMin = joy.anchorMax = new Vector2(0f, 0f);
            joy.pivot = new Vector2(0f, 0f);
            joy.anchoredPosition = new Vector2(28f, 28f);
            joy.sizeDelta = new Vector2(180f, 180f);

            Image background = joy.GetComponent<Image>();
            background.sprite = GetCircleSprite();
            background.color = new Color(0.05f, 0.09f, 0.10f, 0.58f);
            background.raycastTarget = true;

            RectTransform knob = CreateRect("Knob", joy, typeof(Image));
            knob.anchorMin = knob.anchorMax = new Vector2(0.5f, 0.5f);
            knob.pivot = new Vector2(0.5f, 0.5f);
            knob.anchoredPosition = Vector2.zero;
            knob.sizeDelta = new Vector2(82f, 82f);

            Image knobImage = knob.GetComponent<Image>();
            knobImage.sprite = GetCircleSprite();
            knobImage.color = new Color(0.78f, 0.88f, 0.82f, 0.92f);
            knobImage.raycastTarget = false;

            VirtualJoystick stick = joy.gameObject.AddComponent<VirtualJoystick>();
            stick.Configure(knob, 72f);
        }

        private void BuildActionButtons(Transform parent, Font font)
        {
            CreateActionButton(parent, font, "Attack", "УДАР",
                new Vector2(28f, 70f), new Vector2(100f, 100f),
                new Color(0.62f, 0.22f, 0.18f, 0.72f),
                () => MobileInput.AttackPressed = true,
                MobileHoldAction.Attack);

            CreateActionButton(parent, font, "Interact", "ДЕЙСТВ.",
                new Vector2(145f, 150f), new Vector2(82f, 82f),
                new Color(0.16f, 0.38f, 0.32f, 0.78f),
                () => MobileInput.InteractPressed = true);

            CreateActionButton(parent, font, "Jump", "ПРЫГ",
                new Vector2(145f, 55f), new Vector2(74f, 74f),
                new Color(0.16f, 0.30f, 0.38f, 0.78f),
                () => MobileInput.JumpPressed = true);

            CreateActionButton(parent, font, "Sprint", "БЕГ",
                new Vector2(235f, 160f), new Vector2(76f, 76f),
                new Color(0.18f, 0.30f, 0.22f, 0.78f),
                null, MobileHoldAction.Sprint);

            CreateActionButton(parent, font, "Aim", "ПРИЦЕЛ",
                new Vector2(28f, 185f), new Vector2(76f, 76f),
                new Color(0.20f, 0.26f, 0.34f, 0.78f),
                null, MobileHoldAction.Aim);

            CreateActionButton(parent, font, "Reload", "ПЕРЕЗ.",
                new Vector2(235f, 75f), new Vector2(66f, 66f),
                new Color(0.22f, 0.22f, 0.26f, 0.78f),
                () => MobileInput.ReloadPressed = true);

            CreateActionButton(parent, font, "Eat", "ЕДА",
                new Vector2(315f, 160f), new Vector2(66f, 66f),
                new Color(0.30f, 0.24f, 0.12f, 0.78f),
                () => MobileInput.EatPressed = true);

            CreateActionButton(parent, font, "DropLog", "БРЁВ.",
                new Vector2(315f, 88f), new Vector2(66f, 66f),
                new Color(0.26f, 0.22f, 0.16f, 0.78f),
                () => MobileInput.DropLogPressed = true);
        }

        private void BuildWeaponSlots(Transform parent, Font font)
        {
            RectTransform row = CreateRect("WeaponSlots", parent);
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 0f);
            row.pivot = new Vector2(0.5f, 0f);
            row.anchoredPosition = new Vector2(0f, 24f);
            row.sizeDelta = new Vector2(322f, 56f);

            for (int i = 0; i < PlayerWeaponManager.SlotCount; i++)
            {
                int slot = i;
                RectTransform cell = CreateRect($"Slot{i + 1}", row, typeof(Image), typeof(Button));
                cell.anchorMin = cell.anchorMax = new Vector2(0f, 0.5f);
                cell.pivot = new Vector2(0f, 0.5f);
                cell.anchoredPosition = new Vector2(2f + i * 64f, 0f);
                cell.sizeDelta = new Vector2(58f, 52f);

                Image image = cell.GetComponent<Image>();
                image.sprite = GetCircleSprite();
                image.color = new Color(0.12f, 0.17f, 0.18f, 0.78f);
                image.raycastTarget = true;

                Button button = cell.GetComponent<Button>();
                button.targetGraphic = image;
                Navigation navigation = button.navigation;
                navigation.mode = Navigation.Mode.None;
                button.navigation = navigation;
                button.onClick.AddListener(() => MobileInput.RequestWeaponSlot(slot));

                Text label = CreateText(cell, font, "Label", (i + 1).ToString(), 18,
                    TextAnchor.MiddleCenter);
                Stretch(label.rectTransform);
            }
        }

        private void BuildPauseButton(Transform parent, Font font)
        {
            RectTransform pause = CreateActionButton(parent, font, "Pause", "II",
                new Vector2(28f, 238f), new Vector2(56f, 56f),
                new Color(0.14f, 0.18f, 0.19f, 0.82f),
                () => MobileInput.PausePressed = true);
            pause.anchorMin = pause.anchorMax = new Vector2(0f, 0f);
            pause.pivot = new Vector2(0f, 0f);
            pause.anchoredPosition = new Vector2(230f, 28f);
        }

        private void BuildArchitectPlaceButton(Transform parent, Font font)
        {
            RectTransform buttonRect = CreateActionButton(parent, font, "Place", "ПОСТАВИТЬ",
                new Vector2(0f, 280f), new Vector2(250f, 58f),
                new Color(0.16f, 0.44f, 0.34f, 0.94f),
                () =>
                {
                    ArchitectBuilder builder = FindFirstObjectByType<ArchitectBuilder>();
                    if (builder != null) builder.TryPlaceAtScreenCenter();
                });

            buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0f);
            buttonRect.pivot = new Vector2(0.5f, 0f);
        }

        private RectTransform CreateActionButton(Transform parent, Font font, string name,
            string label, Vector2 offsetFromRightBottom, Vector2 size, Color color,
            UnityAction onClick, MobileHoldAction? holdAction = null)
        {
            RectTransform rect = CreateRect(name, parent, typeof(Image));
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-offsetFromRightBottom.x, offsetFromRightBottom.y);
            rect.sizeDelta = size;

            Image image = rect.GetComponent<Image>();
            image.sprite = GetCircleSprite();
            image.color = color;
            image.raycastTarget = true;

            if (holdAction.HasValue)
            {
                MobileHoldButton hold = rect.gameObject.AddComponent<MobileHoldButton>();
                hold.Configure(holdAction.Value, image);
            }
            else
            {
                Button button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                Navigation navigation = button.navigation;
                navigation.mode = Navigation.Mode.None;
                button.navigation = navigation;
                button.onClick.AddListener(onClick);
            }

            Text text = CreateText(rect, font, "Label", label,
                size.x >= 90f ? 19 : 14, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(4f, 2f);
            text.rectTransform.offsetMax = new Vector2(-4f, -2f);
            return rect;
        }

        #endregion

        #region Safe area

        private IEnumerator InitializeSafeAreaAfterLayout()
        {
            // GameUIRoot creates its progression/chapter/death panels in Start
            // with execution order 200. Wait two frames before caching positions.
            yield return null;
            yield return null;

            ApplyHudLayout();
            ApplySafeArea();
            ApplyArchitectText();
        }

        private void ApplyArchitectText()
        {
            if (!PerimeterInput.IsMobile) return;

            RectTransform controls = FindPanel("ControlsText");
            if (controls != null)
            {
                Text text = controls.GetComponent<Text>();
                if (text != null)
                {
                    text.text = "Проведите пальцем — камера · Щипок — масштаб · ПОСТАВИТЬ — построить";
                }
            }

            RectTransform returnButton = FindPanel("ReturnButton");
            if (returnButton != null)
            {
                Text label = returnButton.GetComponentInChildren<Text>(true);
                if (label != null) label.text = "ЗАКРЫТЬ";
            }
        }

        private void ApplySafeArea()
        {
            if (canvas == null || safeRoot == null) return;

            lastScreenWidth = Screen.width;
            lastScreenHeight = Screen.height;
            lastSafeArea = Screen.safeArea;

            float width = Mathf.Max(1f, Screen.width);
            float height = Mathf.Max(1f, Screen.height);

            safeRoot.anchorMin = new Vector2(lastSafeArea.xMin / width, lastSafeArea.yMin / height);
            safeRoot.anchorMax = new Vector2(lastSafeArea.xMax / width, lastSafeArea.yMax / height);
            safeRoot.offsetMin = Vector2.zero;
            safeRoot.offsetMax = Vector2.zero;

            float scale = Mathf.Max(0.01f, canvas.scaleFactor);
            float left = lastSafeArea.xMin / scale;
            float right = (Screen.width - lastSafeArea.xMax) / scale;
            float top = (Screen.height - lastSafeArea.yMax) / scale;
            float bottom = lastSafeArea.yMin / scale;

            foreach (SafePanel panel in safePanels)
            {
                if (panel.Rect == null) continue;

                Vector2 position = panel.OriginalPosition;
                float anchorX = (panel.Rect.anchorMin.x + panel.Rect.anchorMax.x) * 0.5f;
                float anchorY = (panel.Rect.anchorMin.y + panel.Rect.anchorMax.y) * 0.5f;

                if (anchorX < 0.25f) position.x += left;
                else if (anchorX > 0.75f) position.x -= right;

                if (anchorY > 0.75f) position.y -= top;
                else if (anchorY < 0.25f) position.y += bottom;

                panel.Rect.anchoredPosition = position;
            }
        }

        private void ApplyHudLayout()
        {
            if (canvas == null) return;

            // Desktop hint panel is replaced by the touch controls.
            RectTransform hints = FindPanel("ControlsPanel");
            if (hints != null) hints.gameObject.SetActive(false);

            // The weapon readout and tablet pill would sit under the action
            // cluster on a phone; move them into the free top-left column.
            RectTransform weaponPanel = FindPanel("WeaponPanel");
            if (weaponPanel != null)
            {
                weaponPanel.anchorMin = weaponPanel.anchorMax = new Vector2(0f, 1f);
                weaponPanel.pivot = new Vector2(0f, 1f);
                weaponPanel.anchoredPosition = new Vector2(25f, -190f);
            }

            RectTransform tabletPill = FindPanel("ArchitectPillButton");
            if (tabletPill != null)
            {
                tabletPill.anchorMin = tabletPill.anchorMax = new Vector2(0f, 1f);
                tabletPill.pivot = new Vector2(0f, 1f);
                tabletPill.anchoredPosition = new Vector2(25f, -282f);

                Text pillLabel = tabletPill.GetComponentInChildren<Text>(true);
                if (pillLabel != null) pillLabel.text = "ПЛАНШЕТ";
            }

            RectTransform notification = FindPanel("NotificationPanel");
            if (notification != null)
            {
                notification.anchorMin = notification.anchorMax = new Vector2(0.5f, 0f);
                notification.pivot = new Vector2(0.5f, 0f);
                notification.anchoredPosition = new Vector2(0f, 100f);
            }

            safePanels.Clear();
            CachePanel("VitalsPanel");
            CachePanel("TopCenterPanel");
            CachePanel("WeaponPanel");
            CachePanel("QuestTrackerPanel");
            CachePanel("ArchitectPillButton");
            CachePanel("ProgressionPanel");
            CachePanel("ChapterPanel");
            CachePanel("NotificationPanel");
            CachePanel("TabletPanel");
            CachePanel("EventToastPanel");

            hudPanelsCached = safePanels.Count > 0;
        }

        private void CachePanel(string name)
        {
            RectTransform rect = FindPanel(name);
            if (rect == null) return;

            safePanels.Add(new SafePanel
            {
                Rect = rect,
                OriginalPosition = rect.anchoredPosition
            });
        }

        private RectTransform FindPanel(string name)
        {
            if (canvas == null) return null;

            RectTransform[] all = canvas.GetComponentsInChildren<RectTransform>(true);
            foreach (RectTransform rect in all)
            {
                if (rect != null && rect.name == name) return rect;
            }

            return null;
        }

        #endregion

        #region UI helpers

        private static Sprite GetCircleSprite()
        {
            if (circleSprite != null) return circleSprite;

            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "MobileCircle",
                hideFlags = HideFlags.DontSave
            };

            float center = (size - 1) * 0.5f;
            float radius = size * 0.5f - 1f;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((radius - distance) * 0.75f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            circleSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f), 100f);
            circleSprite.name = "MobileCircle";
            circleSprite.hideFlags = HideFlags.DontSave;
            return circleSprite;
        }

        private static RectTransform CreateRect(string name, Transform parent, params System.Type[] components)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            foreach (System.Type type in components)
            {
                if (go.GetComponent(type) == null) go.AddComponent(type);
            }

            return (RectTransform)go.transform;
        }

        private static Text CreateText(Transform parent, Font font, string name,
            string content, int fontSize, TextAnchor anchor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);

            Text text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.text = content;
            text.alignment = anchor;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        #endregion
    }

    public static class MobileControlsBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            CreateIfNeeded();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CreateIfNeeded();
        }

        private static void CreateIfNeeded()
        {
            if (!PerimeterInput.IsMobile) return;
            if (Object.FindFirstObjectByType<PlayerController>() == null) return;
            if (Object.FindFirstObjectByType<MobileControlsUI>() != null) return;

            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            GameObject root = new GameObject("MobileControls", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            root.transform.SetAsLastSibling();

            MobileControlsUI controls = root.AddComponent<MobileControlsUI>();
            controls.Initialize(canvas);
        }
    }
}
