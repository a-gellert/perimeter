using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using Perimeter.Core;
using Perimeter.Mobile;

namespace Perimeter.UI
{
    /// <summary>
    /// Main Menu controller with Save detection, New Game, Settings, Credits, and Quit.
    /// Ported directly from Godot's MainMenu.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [Header("Menu Buttons")]
        [SerializeField] private Button continueButton;
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        [Header("Submenus")]
        [SerializeField] private GameObject settingsPanel;

        private GameObject creditsPanel;
        private GameObject savesPanel;
        private RectTransform savesList;
        private RectTransform creditsButtonRect;
        private RectTransform saveSlotsButtonRect;
        private Canvas menuCanvas;
        private Rect lastSafeArea;
        private int lastSafeWidth;
        private int lastSafeHeight;
        private readonly List<GameObject> saveRows = new List<GameObject>();

        [System.Serializable]
        private class ProgressionPreview
        {
            public int level;
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            menuCanvas = GetComponentInParent<Canvas>();
            if (menuCanvas == null) menuCanvas = FindFirstObjectByType<Canvas>();

            // The main menu scene has no gameplay managers, so create the
            // persistent SaveManager here before checking for saves.
            SaveManager.EnsureInstance();

            bool hasSave = SaveManager.GetNewestSaveSlot() >= 0;
            if (continueButton != null)
            {
                continueButton.interactable = hasSave;
                continueButton.onClick.AddListener(OnContinueClicked);
            }

            if (newGameButton != null) newGameButton.onClick.AddListener(OnNewGameClicked);
            if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsClicked);
            if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);
            if (settingsPanel != null)
            {
                settingsPanel.SetActive(false);
                if (PerimeterInput.IsMobile)
                {
                    settingsPanel.transform.localScale = Vector3.one * 0.85f;
                }
            }

            FixMenuLayout();
            BuildCreditsUI();
            BuildSaveSlotsUI();
            ApplyMenuSafeArea();
        }

        private void Update()
        {
            if (Screen.width != lastSafeWidth ||
                Screen.height != lastSafeHeight ||
                Screen.safeArea != lastSafeArea)
            {
                ApplyMenuSafeArea();
            }
        }

        private void ApplyMenuSafeArea()
        {
            lastSafeWidth = Screen.width;
            lastSafeHeight = Screen.height;
            lastSafeArea = Screen.safeArea;

            float scale = menuCanvas != null ? Mathf.Max(0.01f, menuCanvas.scaleFactor) : 1f;
            float left = lastSafeArea.xMin / scale;
            float right = (Screen.width - lastSafeArea.xMax) / scale;
            float bottom = lastSafeArea.yMin / scale;

            if (creditsButtonRect != null)
            {
                creditsButtonRect.anchoredPosition = new Vector2(-24f - right, 24f + bottom);
            }

            if (saveSlotsButtonRect != null)
            {
                saveSlotsButtonRect.anchoredPosition = new Vector2(24f + left, 24f + bottom);
            }
        }

        /// <summary>
        /// The scene was authored with Arial metrics: several labels have a
        /// 100x100 rect and wrap once a wider Cyrillic font is applied. Stretch
        /// them to their button/background boxes and give the title room.
        /// </summary>
        private void FixMenuLayout()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            Text[] texts = canvas.GetComponentsInChildren<Text>(true);
            foreach (Text text in texts)
            {
                if (text.name == "TitleText")
                {
                    RectTransform rect = text.rectTransform;
                    rect.anchoredPosition = new Vector2(0f, 170f);
                    rect.sizeDelta = new Vector2(700f, 100f);
                    text.horizontalOverflow = HorizontalWrapMode.Overflow;
                    text.verticalOverflow = VerticalWrapMode.Overflow;
                }
                else if (text.name == "SubTitleText")
                {
                    RectTransform rect = text.rectTransform;
                    rect.anchoredPosition = new Vector2(0f, 105f);
                    rect.sizeDelta = new Vector2(760f, 40f);
                    text.horizontalOverflow = HorizontalWrapMode.Overflow;
                    text.verticalOverflow = VerticalWrapMode.Overflow;
                }
            }

            Button[] buttons = canvas.GetComponentsInChildren<Button>(true);
            foreach (Button button in buttons)
            {
                if (button.name != "Btn_0" &&
                    button.name != "Btn_1" &&
                    button.name != "Btn_2" &&
                    button.name != "SettingsButton")
                {
                    continue;
                }

                Text label = button.GetComponentInChildren<Text>(true);
                if (label == null) continue;

                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;

                RectTransform rect = label.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(8f, 4f);
                rect.offsetMax = new Vector2(-8f, -4f);
            }
        }

        public void OnContinueClicked()
        {
            int slot = SaveManager.GetNewestSaveSlot();
            if (slot < 0)
            {
                Debug.LogWarning("[MainMenu] Continue pressed but no save files were found.");
                return;
            }

            SaveManager.RequestLoad(slot);
            SceneManager.LoadScene(1); // Main Scene
        }

        public void OnNewGameClicked()
        {
            SaveManager.StartNewRun();
            SceneManager.LoadScene(1); // Main Scene
        }

        public void OnSettingsClicked()
        {
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        public void OnQuitClicked()
        {
            Application.Quit();
        }

        #region Save slots

        private void BuildSaveSlotsUI()
        {
            if (savesPanel != null) return;

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            Font font = ResolveFont();

            RectTransform panel = CreateRect("SaveSlotsPanel", canvas.transform, typeof(Image));
            SetRect(panel, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            panel.offsetMin = Vector2.zero;
            panel.offsetMax = Vector2.zero;

            Image background = panel.GetComponent<Image>();
            background.color = new Color(0.02f, 0.035f, 0.04f, 0.97f);
            background.raycastTarget = true;

            Text title = CreateText(panel, font, "Title", "СОХРАНЕНИЯ", 34, TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(0.95f, 0.72f, 0.30f, 1f);
            SetRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -42f), new Vector2(-80f, 50f));

            RectTransform list = CreateRect("List", panel.transform);
            SetRect(list, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 8f), new Vector2(780f, 380f));
            savesList = list;

            Button back = CreateButton(panel, font, "BackButton", "НАЗАД", new Vector2(0f, 26f),
                new Vector2(240f, 48f), new Color(0.18f, 0.22f, 0.23f, 1f),
                () => savesPanel.SetActive(false));
            SetRect(back.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(240f, 48f));

            savesPanel = panel.gameObject;
            savesPanel.SetActive(false);

            Button open = CreateButton(canvas.transform, font, "SaveSlotsButton", "СОХРАНЕНИЯ",
                Vector2.zero, new Vector2(200f, 42f), new Color(0.12f, 0.16f, 0.17f, 0.9f),
                () => { RebuildSaveRows(); savesPanel.SetActive(true); });
            RectTransform openRect = open.GetComponent<RectTransform>();
            SetRect(openRect, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(24f, 24f), new Vector2(200f, 42f));
            saveSlotsButtonRect = openRect;

            savesPanel.transform.SetAsLastSibling();
        }

        private void RebuildSaveRows()
        {
            if (savesList == null) return;

            foreach (GameObject row in saveRows)
            {
                if (row != null) Destroy(row);
            }
            saveRows.Clear();

            Font font = ResolveFont();
            for (int slot = 0; slot < SaveManager.MaxSlots; slot++)
            {
                BuildSaveRow(font, slot);
            }

            if (continueButton != null)
            {
                continueButton.interactable = SaveManager.GetNewestSaveSlot() >= 0;
            }
        }

        private void BuildSaveRow(Font font, int slot)
        {
            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.PeekSave(slot) : null;
            bool hasSave = data != null;

            RectTransform row = CreateRect($"Slot{slot}", savesList, typeof(Image));
            SetRect(row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 145f - slot * 96f), new Vector2(760f, 86f));
            row.GetComponent<Image>().color = new Color(0.055f, 0.085f, 0.10f, 0.94f);
            saveRows.Add(row.gameObject);

            string slotName = slot == 0 ? "АВТОСОХРАНЕНИЕ" : slot == 1 ? "РУЧНОЕ" : "СЛОТ";
            Text header = CreateText(row, font, "Header", $"СЛОТ {slot} · {slotName}", 16, TextAnchor.MiddleLeft);
            header.fontStyle = FontStyle.Bold;
            header.color = new Color(0.82f, 0.88f, 0.84f, 1f);
            SetRect(header.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.55f, 1f),
                new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(-18f, -8f));

            string detailsText = "Пусто";
            if (hasSave)
            {
                ProgressionPreview progression = null;
                if (!string.IsNullOrWhiteSpace(data.ProgressionStateJson))
                {
                    progression = JsonUtility.FromJson<ProgressionPreview>(data.ProgressionStateJson);
                }

                int level = progression != null ? progression.level : 1;
                System.DateTime savedAt = new System.DateTime(data.SavedAtUtcTicks).ToLocalTime();
                detailsText = $"День {data.Day} · {data.Hour:00.0} ч · Ур. {level} · {savedAt:dd.MM HH:mm}";
            }

            Text details = CreateText(row, font, "Details", detailsText, 14, TextAnchor.MiddleLeft);
            details.color = hasSave
                ? new Color(0.68f, 0.78f, 0.72f, 1f)
                : new Color(0.48f, 0.54f, 0.52f, 1f);
            SetRect(details.rectTransform, new Vector2(0f, 0f), new Vector2(0.55f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(-18f, 4f));

            if (!hasSave) return;

            Button load = CreateButton(row, font, "Load", "ЗАГРУЗИТЬ",
                new Vector2(-118f, 0f), new Vector2(160f, 44f),
                new Color(0.16f, 0.40f, 0.32f, 1f),
                () =>
                {
                    SaveManager.RequestLoad(slot);
                    SceneManager.LoadScene(1);
                });
            SetRect(load.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f), new Vector2(-122f, 0f), new Vector2(160f, 44f));

            Button delete = CreateButton(row, font, "Delete", "УДАЛИТЬ",
                new Vector2(-20f, 0f), new Vector2(96f, 44f),
                new Color(0.38f, 0.16f, 0.14f, 1f),
                () =>
                {
                    if (SaveManager.Instance != null) SaveManager.Instance.DeleteSave(slot);
                    RebuildSaveRows();
                });
            SetRect(delete.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(96f, 44f));
        }

        #endregion

        #region Credits

        private void BuildCreditsUI()
        {
            if (creditsPanel != null) return;

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                Debug.LogWarning("[MainMenu] Credits UI skipped: no Canvas in the scene.");
                return;
            }

            Font font = ResolveFont();

            RectTransform panel = CreateRect("CreditsPanel", canvas.transform, typeof(Image));
            SetRect(panel, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            panel.offsetMin = Vector2.zero;
            panel.offsetMax = Vector2.zero;

            Image background = panel.GetComponent<Image>();
            background.color = new Color(0.02f, 0.035f, 0.04f, 0.97f);
            background.raycastTarget = true;

            Text title = CreateText(panel, font, "Title", "LICENSES / ЛИЦЕНЗИИ", 34, TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(0.95f, 0.72f, 0.30f, 1f);
            SetRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -60f), new Vector2(-80f, 50f));

            Text body = CreateText(panel, font, "Body",
                "Perimeter: Warden\n\n" +
                "ИГРА\nКоманда Perimeter\n\n" +
                "3D-АССЕТЫ\n" +
                "Quaternius — Animated Men Pack, Animated Animal Pack (CC0)\n" +
                "https://quaternius.com\n\n" +
                "Craftpix — Medieval 3D People, Farming Crops, Wild Animals\n" +
                "Craftpix Free License · https://craftpix.net\n\n" +
                "Anastasiia Ku — Low Poly Hands (CC-BY 3.0)\n" +
                "https://creativecommons.org/licenses/by/3.0/\n\n" +
                "ЗВУК\nПроцедурный синтез Perimeter\n\n" +
                "ТЕХНОЛОГИИ\nUnity 6 · URP · Input System",
                16, TextAnchor.UpperLeft);
            body.color = new Color(0.82f, 0.88f, 0.84f, 1f);
            body.lineSpacing = 1.12f;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            SetRect(body.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            body.rectTransform.offsetMin = new Vector2(90f, 90f);
            body.rectTransform.offsetMax = new Vector2(-90f, -130f);

            Button back = CreateButton(panel, font, "BackButton", "НАЗАД", new Vector2(0f, 26f),
                new Vector2(240f, 48f), new Color(0.18f, 0.22f, 0.23f, 1f),
                () => creditsPanel.SetActive(false));
            SetRect(back.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(240f, 48f));

            creditsPanel = panel.gameObject;
            creditsPanel.SetActive(false);

            Button open = CreateButton(canvas.transform, font, "CreditsButton", "ЛИЦЕНЗИИ",
                Vector2.zero, new Vector2(200f, 42f), new Color(0.12f, 0.16f, 0.17f, 0.9f),
                () => creditsPanel.SetActive(true));
            RectTransform openRect = open.GetComponent<RectTransform>();
            SetRect(openRect, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-24f, 24f), new Vector2(200f, 42f));
            creditsButtonRect = openRect;

            creditsPanel.transform.SetAsLastSibling();
        }

        private Font ResolveFont()
        {
            Font bundled = PerimeterFonts.Cyrillic;
            if (bundled != null) return bundled;

            Text existing = GetComponentInChildren<Text>(true);
            if (existing != null && existing.font != null) return existing.font;

            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtin == null) builtin = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return builtin;
        }

        private static Text CreateText(Transform parent, Font font, string name, string content,
            int fontSize, TextAnchor anchor)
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
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static Button CreateButton(Transform parent, Font font, string name, string label,
            Vector2 position, Vector2 size, Color color, UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)go.transform;
            SetRect(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);

            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = true;

            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            Text text = CreateText(go.transform, font, "Label", label, 17, TextAnchor.MiddleCenter);
            SetRect(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            text.rectTransform.offsetMin = new Vector2(8f, 4f);
            text.rectTransform.offsetMax = new Vector2(-8f, -4f);
            text.color = Color.white;
            text.fontStyle = FontStyle.Bold;

            return button;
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

        private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
        }

        #endregion
    }
}
