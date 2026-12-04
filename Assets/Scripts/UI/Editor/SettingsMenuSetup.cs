using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using Perimeter.Core;
using Perimeter.UI;

namespace Perimeter.Editor
{
    /// <summary>
    /// Builds the shared Settings UI (audio sliders, mouse sensitivity, graphics toggles)
    /// and wires it into the Pause Menu / Main Menu. Safe to run repeatedly.
    /// </summary>
    public static class SettingsMenuSetup
    {
        private const float PanelWidth = 560f;
        private const float PanelHeight = 640f;

        private static Font defaultFont;

        [MenuItem("Perimeter/UI/Setup Settings Menu (Active Scene)")]
        public static void SetupActiveScene()
        {
            GameObject canvas = GameObject.Find("Canvas");
            if (canvas == null)
            {
                Debug.LogError("[SettingsMenuSetup] No Canvas found in the active scene.");
                return;
            }

            PauseMenu pauseMenu = canvas.GetComponentInChildren<PauseMenu>(true);
            MainMenu mainMenu = canvas.GetComponentInChildren<MainMenu>(true);
            SetupForCanvas(canvas.transform, pauseMenu, mainMenu);
        }

        /// <summary>
        /// Builds the settings panel under <paramref name="canvas"/> and wires the
        /// supplied menus to it. Pass null for menus that do not exist in the scene.
        /// </summary>
        public static SettingsMenu SetupForCanvas(Transform canvas, PauseMenu pauseMenu, MainMenu mainMenu)
        {
            defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (defaultFont == null) defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            EnsureSettingsManager(canvas.gameObject.scene);

            SettingsMenu settingsMenu = BuildSettingsPanel(canvas);

            if (pauseMenu != null)
            {
                WirePauseMenu(pauseMenu, settingsMenu);
            }

            if (mainMenu != null)
            {
                WireMainMenu(mainMenu, settingsMenu);
            }

            EditorUtility.SetDirty(canvas.gameObject);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            Debug.Log($"[SettingsMenuSetup] Settings UI configured for scene '{canvas.gameObject.scene.name}'.");
            return settingsMenu;
        }

        #region Managers

        private static void EnsureSettingsManager(Scene scene)
        {
            SettingsManager[] managers = Object.FindObjectsByType<SettingsManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (SettingsManager manager in managers)
            {
                if (manager != null && manager.gameObject.scene == scene) return;
            }

            GameObject go = new GameObject("SettingsManager");
            go.AddComponent<SettingsManager>();
            SceneManager.MoveGameObjectToScene(go, scene);
            Debug.Log("[SettingsMenuSetup] Added SettingsManager to scene '" + scene.name + "'.");
        }

        #endregion

        #region Panel Construction

        private static SettingsMenu BuildSettingsPanel(Transform canvas)
        {
            Transform existing = canvas.Find("SettingsMenu");
            if (existing != null)
            {
                SettingsMenu existingMenu = existing.GetComponent<SettingsMenu>();
                if (existingMenu != null) return existingMenu;
            }

            GameObject root = new GameObject("SettingsMenu", typeof(RectTransform), typeof(SettingsMenu));
            root.transform.SetParent(canvas, false);
            root.transform.SetAsLastSibling();
            SetStretchFull(root.GetComponent<RectTransform>());

            Image dim = root.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.03f, 0.04f, 0.82f);
            dim.raycastTarget = true;

            GameObject panel = new GameObject("SettingsPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(root.transform, false);
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            panel.GetComponent<Image>().color = new Color(0.08f, 0.10f, 0.13f, 0.98f);

            CreateText(panel.transform, "Title", "НАСТРОЙКИ", 24, TextAnchor.MiddleCenter,
                new Color(0.95f, 0.88f, 0.62f), new Vector2(0f, -30f), new Vector2(PanelWidth - 60f, 42f), TextAnchor.UpperCenter);

            Slider master = CreateSliderRow(panel.transform, "MasterVolume", "ОБЩАЯ ГРОМКОСТЬ", 0f, 1f, 1f, -90f);
            Slider music = CreateSliderRow(panel.transform, "MusicVolume", "МУЗЫКА", 0f, 1f, 0.8f, -162f);
            Slider sfx = CreateSliderRow(panel.transform, "SFXVolume", "ЗВУКОВЫЕ ЭФФЕКТЫ", 0f, 1f, 1f, -234f);
            Slider mouse = CreateSliderRow(panel.transform, "MouseSensitivity", "ЧУВСТВИТЕЛЬНОСТЬ МЫШИ", 0.5f, 10f, 2f, -306f);

            Toggle fullscreen = CreateToggleRow(panel.transform, "Fullscreen", "ПОЛНЫЙ ЭКРАН", true, -378f);
            Toggle vsync = CreateToggleRow(panel.transform, "VSync", "ВЕРТИКАЛЬНАЯ СИНХРОНИЗАЦИЯ", true, -426f);

            Button close = CreateButton(panel.transform, "CloseButton", "НАЗАД", new Vector2(0f, 34f),
                new Vector2(220f, 44f), new Color(0.55f, 0.2f, 0.2f, 1f));

            SettingsMenu menu = root.GetComponent<SettingsMenu>();
            SerializedObject so = new SerializedObject(menu);
            so.FindProperty("masterVolumeSlider").objectReferenceValue = master;
            so.FindProperty("musicVolumeSlider").objectReferenceValue = music;
            so.FindProperty("sfxVolumeSlider").objectReferenceValue = sfx;
            so.FindProperty("mouseSensSlider").objectReferenceValue = mouse;
            so.FindProperty("fullscreenToggle").objectReferenceValue = fullscreen;
            so.FindProperty("vsyncToggle").objectReferenceValue = vsync;
            so.FindProperty("closeButton").objectReferenceValue = close;
            so.ApplyModifiedProperties();

            root.SetActive(false);
            return menu;
        }

        private static Slider CreateSliderRow(Transform parent, string name, string label, float min, float max, float value, float y)
        {
            GameObject row = new GameObject(name + "Row", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            RectTransform rowRect = row.GetComponent<RectTransform>();
            rowRect.anchorMin = rowRect.anchorMax = new Vector2(0.5f, 1f);
            rowRect.pivot = new Vector2(0.5f, 1f);
            rowRect.anchoredPosition = new Vector2(0f, y);
            rowRect.sizeDelta = new Vector2(PanelWidth - 60f, 66f);

            CreateText(row.transform, "Label", label, 15, TextAnchor.MiddleLeft,
                new Color(0.82f, 0.86f, 0.9f), new Vector2(0f, -8f), new Vector2(PanelWidth - 60f, 20f), TextAnchor.UpperLeft);

            GameObject sliderGo = new GameObject(name + "Slider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(row.transform, false);
            RectTransform sliderRect = sliderGo.GetComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0f, 0f);
            sliderRect.anchorMax = new Vector2(1f, 0f);
            sliderRect.pivot = new Vector2(0.5f, 0f);
            sliderRect.anchoredPosition = new Vector2(0f, 4f);
            sliderRect.sizeDelta = new Vector2(0f, 20f);

            Slider slider = sliderGo.GetComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            slider.direction = Slider.Direction.LeftToRight;

            GameObject background = CreateUIObject("Background", sliderGo.transform);
            SetStretchFull(background.GetComponent<RectTransform>());
            Image bgImage = background.AddComponent<Image>();
            bgImage.color = new Color(0.16f, 0.19f, 0.22f, 1f);

            GameObject fillArea = CreateUIObject("Fill Area", sliderGo.transform);
            RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
            SetStretchFull(fillAreaRect);
            fillAreaRect.offsetMin = new Vector2(5f, 5f);
            fillAreaRect.offsetMax = new Vector2(-5f, -5f);

            GameObject fill = CreateUIObject("Fill", fillArea.transform);
            SetStretchFull(fill.GetComponent<RectTransform>());
            Image fillImage = fill.AddComponent<Image>();
            fillImage.color = new Color(0.35f, 0.72f, 0.85f, 1f);

            GameObject handleArea = CreateUIObject("Handle Slide Area", sliderGo.transform);
            SetStretchFull(handleArea.GetComponent<RectTransform>());

            GameObject handle = CreateUIObject("Handle", handleArea.transform);
            RectTransform handleRect = handle.GetComponent<RectTransform>();
            handleRect.anchorMin = handleRect.anchorMax = new Vector2(0f, 0.5f);
            handleRect.sizeDelta = new Vector2(16f, 22f);
            Image handleImage = handle.AddComponent<Image>();
            handleImage.color = Color.white;

            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;
            slider.SetValueWithoutNotify(value);

            return slider;
        }

        private static Toggle CreateToggleRow(Transform parent, string name, string label, bool value, float y)
        {
            GameObject row = new GameObject(name + "Row", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            RectTransform rowRect = row.GetComponent<RectTransform>();
            rowRect.anchorMin = rowRect.anchorMax = new Vector2(0.5f, 1f);
            rowRect.pivot = new Vector2(0.5f, 1f);
            rowRect.anchoredPosition = new Vector2(0f, y);
            rowRect.sizeDelta = new Vector2(PanelWidth - 60f, 40f);

            CreateText(row.transform, "Label", label, 15, TextAnchor.MiddleLeft,
                new Color(0.82f, 0.86f, 0.9f), Vector2.zero, new Vector2(PanelWidth - 120f, 40f), TextAnchor.MiddleLeft);

            GameObject toggleGo = new GameObject(name + "Toggle", typeof(RectTransform), typeof(Image), typeof(Toggle));
            toggleGo.transform.SetParent(row.transform, false);
            RectTransform toggleRect = toggleGo.GetComponent<RectTransform>();
            toggleRect.anchorMin = toggleRect.anchorMax = new Vector2(1f, 0.5f);
            toggleRect.pivot = new Vector2(1f, 0.5f);
            toggleRect.anchoredPosition = Vector2.zero;
            toggleRect.sizeDelta = new Vector2(28f, 28f);

            Image toggleBg = toggleGo.GetComponent<Image>();
            toggleBg.color = new Color(0.16f, 0.19f, 0.22f, 1f);

            GameObject checkmark = CreateUIObject("Checkmark", toggleGo.transform);
            RectTransform checkRect = checkmark.GetComponent<RectTransform>();
            SetStretchFull(checkRect);
            checkRect.offsetMin = new Vector2(5f, 5f);
            checkRect.offsetMax = new Vector2(-5f, -5f);
            Image checkImage = checkmark.AddComponent<Image>();
            checkImage.color = new Color(0.35f, 0.85f, 0.5f, 1f);

            Toggle toggle = toggleGo.GetComponent<Toggle>();
            toggle.targetGraphic = toggleBg;
            toggle.graphic = checkImage;
            toggle.SetIsOnWithoutNotify(value);

            return toggle;
        }

        private static Button CreateButton(Transform parent, string name, string label, Vector2 anchoredPosition, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            go.GetComponent<Image>().color = color;

            CreateText(go.transform, "Text", label, 16, TextAnchor.MiddleCenter, Color.white, Vector2.zero, size, TextAnchor.MiddleCenter);

            return go.GetComponent<Button>();
        }

        #endregion

        #region Menu Wiring

        private static void WirePauseMenu(PauseMenu pauseMenu, SettingsMenu settingsMenu)
        {
            SerializedObject so = new SerializedObject(pauseMenu);
            so.FindProperty("settingsPanel").objectReferenceValue = settingsMenu.gameObject;

            SerializedProperty buttonProp = so.FindProperty("settingsButton");
            if (buttonProp.objectReferenceValue == null)
            {
                Button settingsButton = FindButtonByName(pauseMenu.transform, "SettingsButton");
                if (settingsButton != null) buttonProp.objectReferenceValue = settingsButton;
            }

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(pauseMenu);
        }

        private static void WireMainMenu(MainMenu mainMenu, SettingsMenu settingsMenu)
        {
            Button settingsButton = EnsureMainMenuSettingsButton(mainMenu);

            SerializedObject so = new SerializedObject(mainMenu);
            so.FindProperty("settingsButton").objectReferenceValue = settingsButton;
            so.FindProperty("settingsPanel").objectReferenceValue = settingsMenu.gameObject;
            so.ApplyModifiedProperties();

            RepositionMainMenuButtons(mainMenu, settingsButton);
            EditorUtility.SetDirty(mainMenu);
        }

        private static Button EnsureMainMenuSettingsButton(MainMenu mainMenu)
        {
            Transform root = mainMenu.transform;
            Transform existing = root.Find("SettingsButton");
            if (existing != null)
            {
                Button existingButton = existing.GetComponent<Button>();
                if (existingButton != null) return existingButton;
            }

            GameObject go = new GameObject("SettingsButton", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(root, false);

            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(240f, 45f);

            go.GetComponent<Image>().color = new Color(0.2f, 0.25f, 0.35f, 0.9f);
            CreateText(go.transform, "Text", "НАСТРОЙКИ", 18, TextAnchor.MiddleCenter, Color.white,
                Vector2.zero, new Vector2(240f, 45f), TextAnchor.MiddleCenter);

            Debug.Log("[SettingsMenuSetup] Added 'НАСТРОЙКИ' button to the main menu.");
            return go.GetComponent<Button>();
        }

        private static void RepositionMainMenuButtons(MainMenu mainMenu, Button settingsButton)
        {
            SerializedObject so = new SerializedObject(mainMenu);
            Button continueButton = so.FindProperty("continueButton").objectReferenceValue as Button;
            Button newGameButton = so.FindProperty("newGameButton").objectReferenceValue as Button;
            Button quitButton = so.FindProperty("quitButton").objectReferenceValue as Button;

            SetAnchoredY(continueButton, 20f);
            SetAnchoredY(newGameButton, -40f);
            SetAnchoredY(settingsButton, -100f);
            SetAnchoredY(quitButton, -160f);
        }

        private static void SetAnchoredY(Button button, float y)
        {
            if (button == null) return;

            RectTransform rect = button.GetComponent<RectTransform>();
            Vector2 pos = rect.anchoredPosition;
            pos.y = y;
            rect.anchoredPosition = pos;
            EditorUtility.SetDirty(button);
        }

        private static Button FindButtonByName(Transform root, string name)
        {
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (button.name == name) return button;
            }
            return null;
        }

        #endregion

        #region Helpers

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void SetStretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
        }

        private static Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor alignment,
            Color color, Vector2 anchoredPosition, Vector2 size, TextAnchor textAnchor)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rect = go.GetComponent<RectTransform>();

            if (textAnchor == TextAnchor.UpperLeft || textAnchor == TextAnchor.UpperCenter || textAnchor == TextAnchor.UpperRight)
            {
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
            }
            else if (textAnchor == TextAnchor.LowerLeft || textAnchor == TextAnchor.LowerCenter || textAnchor == TextAnchor.LowerRight)
            {
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
            }
            else
            {
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
            }

            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;

            Text text = go.AddComponent<Text>();
            text.font = defaultFont;
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        #endregion
    }
}
