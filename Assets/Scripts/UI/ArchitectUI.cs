using UnityEngine;
using UnityEngine.UI;
using Perimeter.Core;
using Perimeter.Building;

namespace Perimeter.UI
{
    /// <summary>
    /// UI overlay for Architect Mode (Warden's Tablet).
    /// Provides hotkey-aware blueprint selection, live resource/cost feedback,
    /// placement status, and a compact bottom-docked build bar.
    /// Ported directly from Godot's ArchitectUI.
    /// </summary>
    public class ArchitectUI : MonoBehaviour
    {
        [Header("Root Panel")]
        [SerializeField] private GameObject tabletRootPanel;

        [Header("Selection Buttons")]
        [SerializeField] private Button[] blueprintButtons;
        [SerializeField] private Text costDescriptionText;
        [SerializeField] private Text blueprintDescriptionText;
        [SerializeField] private Button returnToFpvButton;

        [Header("Status")]
        [SerializeField] private Text resourcesText;
        [SerializeField] private Text placementStatusText;
        [SerializeField] private Text controlsText;

        [Header("Rotation Controls")]
        [SerializeField] private GameObject rotateControlsRoot;
        [SerializeField] private ArchitectRotateButton rotateLeftButton;
        [SerializeField] private ArchitectRotateButton rotateRightButton;

        [Header("References")]
        [SerializeField] private ArchitectBuilder builder;

        private static readonly Color SelectedButtonColor = new Color(0.16f, 0.48f, 0.62f, 1f);
        private static readonly Color NormalButtonColor = new Color(0.16f, 0.22f, 0.26f, 1f);
        private static readonly Color AffordableColor = new Color(1f, 0.85f, 0.35f, 1f);
        private static readonly Color UnaffordableColor = new Color(1f, 0.42f, 0.35f, 1f);
        private static readonly Color ValidStatusColor = new Color(0.45f, 0.95f, 0.55f, 1f);
        private static readonly Color InvalidStatusColor = new Color(1f, 0.45f, 0.38f, 1f);

        private int selectedIndex = 0;
        private Image[] buttonImages;

        public GameObject RotateControlsRoot => rotateControlsRoot;
        public ArchitectRotateButton RotateLeftButton => rotateLeftButton;
        public ArchitectRotateButton RotateRightButton => rotateRightButton;

        private void OnEnable()
        {
            GameEvents.OnCameraModeChanged += HandleCameraModeChanged;
            GameEvents.OnResourceChanged += HandleResourceChanged;
            GameEvents.OnLogsCarriedChanged += HandleLogsCarriedChanged;
            ProgressionManager.OnLevelUp += HandleLevelUp;
        }

        private void OnDisable()
        {
            GameEvents.OnCameraModeChanged -= HandleCameraModeChanged;
            GameEvents.OnResourceChanged -= HandleResourceChanged;
            GameEvents.OnLogsCarriedChanged -= HandleLogsCarriedChanged;
            ProgressionManager.OnLevelUp -= HandleLevelUp;
        }

        private void HandleLevelUp(int newLevel)
        {
            RefreshSelection();
            UpdateCostDescription(selectedIndex);
        }

        private void Start()
        {
            if (tabletRootPanel != null) tabletRootPanel.SetActive(false);

            if (returnToFpvButton != null)
            {
                returnToFpvButton.onClick.AddListener(OnReturnToFpvClicked);
            }

            CacheButtonImages();

            if (blueprintButtons != null)
            {
                for (int i = 0; i < blueprintButtons.Length; i++)
                {
                    int index = i;
                    if (blueprintButtons[i] != null)
                    {
                        blueprintButtons[i].onClick.AddListener(() => OnSelectBlueprint(index));
                    }
                }
            }

            EnsureRotationControls();
            if (rotateControlsRoot != null) rotateControlsRoot.SetActive(false);

            selectedIndex = builder != null ? builder.SelectedIndex : 0;
            if (controlsText != null)
            {
                controlsText.text = "ЛКМ — поставить · Q/E или кнопки — поворот · WASD — камера · 1–6 — выбор · ПКМ — выйти";
            }

            RefreshSelection();
            UpdateCostDescription(selectedIndex);
            UpdateResources();
            UpdatePlacementStatus();
        }

        private void Update()
        {
            if (tabletRootPanel == null || !tabletRootPanel.activeSelf) return;

            if (builder != null && builder.SelectedIndex != selectedIndex)
            {
                selectedIndex = builder.SelectedIndex;
                RefreshSelection();
                UpdateCostDescription(selectedIndex);
            }

            UpdatePlacementStatus();
        }

        private void HandleCameraModeChanged(CameraMode mode)
        {
            bool isArchitect = (mode == CameraMode.ARCHITECT);
            if (tabletRootPanel != null) tabletRootPanel.SetActive(isArchitect);
            if (rotateControlsRoot != null) rotateControlsRoot.SetActive(isArchitect);

            if (isArchitect)
            {
                selectedIndex = builder != null ? builder.SelectedIndex : selectedIndex;
                RefreshSelection();
                UpdateCostDescription(selectedIndex);
                UpdateResources();
                UpdatePlacementStatus();
            }
        }

        private void HandleResourceChanged(ResourceType type, int newAmount)
        {
            if (tabletRootPanel == null || !tabletRootPanel.activeSelf) return;
            UpdateResources();
            UpdateCostDescription(selectedIndex);
        }

        private void HandleLogsCarriedChanged(int count, int maxCapacity)
        {
            if (tabletRootPanel == null || !tabletRootPanel.activeSelf) return;
            UpdateResources();
            UpdateCostDescription(selectedIndex);
        }

        private void CacheButtonImages()
        {
            if (blueprintButtons == null)
            {
                buttonImages = null;
                return;
            }

            buttonImages = new Image[blueprintButtons.Length];
            for (int i = 0; i < blueprintButtons.Length; i++)
            {
                if (blueprintButtons[i] == null) continue;

                buttonImages[i] = blueprintButtons[i].targetGraphic as Image;
                if (buttonImages[i] == null)
                {
                    buttonImages[i] = blueprintButtons[i].GetComponent<Image>();
                }
            }
        }

        private void EnsureRotationControls()
        {
            if (rotateControlsRoot != null) return;
            if (builder == null) builder = FindFirstObjectByType<ArchitectBuilder>();

            Transform parent = tabletRootPanel != null ? tabletRootPanel.transform : transform;
            rotateControlsRoot = CreateRotationControls(parent, builder,
                out ArchitectRotateButton left, out ArchitectRotateButton right);
            rotateLeftButton = left;
            rotateRightButton = right;
        }

        /// <summary>
        /// Builds the floating mobile rotate buttons. Also used by the editor
        /// setup so the scene contains the buttons before entering play mode.
        /// </summary>
        public static GameObject CreateRotationControls(Transform parent, ArchitectBuilder targetBuilder,
            out ArchitectRotateButton left, out ArchitectRotateButton right)
        {
            GameObject root = new GameObject("RotationControls", typeof(RectTransform));
            root.transform.SetParent(parent, false);

            RectTransform rootRect = (RectTransform)root.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            left = CreateRotateButton(root.transform, "RotateLeft", -1, "◀", "Q",
                new Vector2(-124f, -8f), targetBuilder);
            right = CreateRotateButton(root.transform, "RotateRight", 1, "▶", "E",
                new Vector2(-62f, -8f), targetBuilder);

            return root;
        }

        private static ArchitectRotateButton CreateRotateButton(Transform parent, string name, int direction,
            string glyph, string hotkey, Vector2 anchoredPosition, ArchitectBuilder targetBuilder)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(54f, 44f);

            Image image = go.GetComponent<Image>();
            image.color = new Color(0.16f, 0.30f, 0.34f, 0.96f);
            image.raycastTarget = true;

            Font font = PerimeterFonts.Cyrillic;
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            Text glyphText = CreateLabel(go.transform, "Glyph", glyph, font, 20, TextAnchor.MiddleCenter);
            RectTransform glyphRect = glyphText.rectTransform;
            glyphRect.anchorMin = Vector2.zero;
            glyphRect.anchorMax = Vector2.one;
            glyphRect.offsetMin = new Vector2(0f, 8f);
            glyphRect.offsetMax = new Vector2(0f, -1f);
            glyphText.color = Color.white;

            Text hotkeyText = CreateLabel(go.transform, "Hotkey", hotkey, font, 9, TextAnchor.LowerCenter);
            RectTransform hotkeyRect = hotkeyText.rectTransform;
            hotkeyRect.anchorMin = Vector2.zero;
            hotkeyRect.anchorMax = Vector2.one;
            hotkeyRect.offsetMin = new Vector2(0f, 2f);
            hotkeyRect.offsetMax = new Vector2(0f, -2f);
            hotkeyText.color = new Color(0.72f, 0.86f, 0.9f, 1f);

            ArchitectRotateButton button = go.AddComponent<ArchitectRotateButton>();
            button.Configure(targetBuilder, direction);
            return button;
        }

        private static Text CreateLabel(Transform parent, string name, string content, Font font,
            int fontSize, TextAnchor anchor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);

            Text text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.text = content;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        public void OnSelectBlueprint(int index)
        {
            selectedIndex = index;

            if (builder != null)
            {
                builder.SelectBlueprint(index);
            }

            RefreshSelection();
            UpdateCostDescription(index);
            UpdateResources();
            UpdatePlacementStatus();
        }

        public void OnReturnToFpvClicked()
        {
            GameEvents.TriggerRequestModeSwitch(CameraMode.FPV);
        }

        private void RefreshSelection()
        {
            if (buttonImages == null) return;

            for (int i = 0; i < buttonImages.Length; i++)
            {
                if (buttonImages[i] == null) continue;
                buttonImages[i].color = (i == selectedIndex) ? SelectedButtonColor : NormalButtonColor;
            }
        }

        private void UpdateCostDescription(int index)
        {
            if (builder == null) return;

            if (!builder.IsBlueprintUnlocked(index))
            {
                if (costDescriptionText != null)
                {
                    costDescriptionText.text =
                        $"ЗАБЛОКИРОВАНО · нужен уровень {ProgressionManager.GetBlueprintUnlockLevel(index)}";
                    costDescriptionText.color = UnaffordableColor;
                }

                if (blueprintDescriptionText != null)
                {
                    blueprintDescriptionText.text = builder.GetBlueprintDescription(index);
                }
                return;
            }

            if (costDescriptionText != null)
            {
                costDescriptionText.text = builder.GetBlueprintCostDescription(index);
                costDescriptionText.color = builder.CanAffordBlueprint(index) ? AffordableColor : UnaffordableColor;
            }

            if (blueprintDescriptionText != null)
            {
                blueprintDescriptionText.text = builder.GetBlueprintDescription(index);
            }
        }

        private void UpdateResources()
        {
            if (resourcesText == null || EconomyManager.Instance == null) return;

            EconomyManager economy = EconomyManager.Instance;
            resourcesText.text =
                $"Брёвна: {economy.BaseLogs} (+{economy.PlayerLogs})   " +
                $"Металл: {economy.BaseScrap}   " +
                $"Янтарь: {economy.BaseAmber}";
        }

        private void UpdatePlacementStatus()
        {
            if (placementStatusText == null) return;

            if (builder == null)
            {
                placementStatusText.text = string.Empty;
                return;
            }

            placementStatusText.text = builder.PlacementStatus;
            placementStatusText.color = builder.IsPlacementValid ? ValidStatusColor : InvalidStatusColor;
        }
    }
}
