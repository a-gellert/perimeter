using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Perimeter.Core;
using Perimeter.Mobile;

namespace Perimeter.UI
{
    /// <summary>
    /// Builds the run-level UI at runtime: progression, chapter cards, level-up
    /// notifications, death screen and story ending. Keeping this separate from
    /// the existing HUD prevents fragile serialized references from breaking the
    /// rest of the interface.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class GameUIRoot : MonoBehaviour
    {
        public static GameUIRoot Instance { get; private set; }

        private static readonly Color PanelColor = new Color(0.035f, 0.075f, 0.09f, 0.86f);
        private static readonly Color PanelEdgeColor = new Color(0.45f, 0.68f, 0.58f, 0.9f);
        private static readonly Color Amber = new Color(0.95f, 0.72f, 0.30f, 1f);
        private static readonly Color SoftText = new Color(0.82f, 0.88f, 0.84f, 1f);

        private Font font;
        private GameObject progressionPanel;
        private Image xpFill;
        private Text levelText;
        private Text perkText;
        private GameObject chapterPanel;
        private Text chapterTitle;
        private Text chapterBody;
        private Text chapterHint;
        private GameObject notificationPanel;
        private Text notificationText;
        private GameObject deathPanel;
        private Text deathStats;
        private GameObject endingPanel;
        private Text endingTitle;
        private Text endingBody;
        private Text endingStats;
        private GameObject controlsPanel;

        private Coroutine chapterRoutine;
        private Coroutine notificationRoutine;
        private StoryChapter pendingChapter;

        public bool IsModalOpen =>
            (deathPanel != null && deathPanel.activeSelf) ||
            (endingPanel != null && endingPanel.activeSelf);

        public bool IsChapterVisible => chapterPanel != null && chapterPanel.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            ProgressionManager.OnExperienceChanged += HandleExperienceChanged;
            ProgressionManager.OnLevelUp += HandleLevelUp;
            StoryDirector.OnChapterStarted += HandleChapterStarted;
            StoryDirector.OnEndingReached += HandleEndingReached;
            StoryDirector.OnLoreNote += HandleLoreNote;
            GameEvents.OnNotification += HandleNotification;
            GameEvents.OnCameraModeChanged += HandleCameraModeChanged;
        }

        private void OnDisable()
        {
            ProgressionManager.OnExperienceChanged -= HandleExperienceChanged;
            ProgressionManager.OnLevelUp -= HandleLevelUp;
            StoryDirector.OnChapterStarted -= HandleChapterStarted;
            StoryDirector.OnEndingReached -= HandleEndingReached;
            StoryDirector.OnLoreNote -= HandleLoreNote;
            GameEvents.OnNotification -= HandleNotification;
            GameEvents.OnCameraModeChanged -= HandleCameraModeChanged;
        }

        private void Start()
        {
            BuildUI();
            RefreshProgression();

            if (pendingChapter != null)
            {
                StoryChapter chapter = pendingChapter;
                pendingChapter = null;
                ShowChapter(chapter);
            }
            else if (StoryDirector.Instance != null && StoryDirector.Instance.HasStarted)
            {
                ShowChapter(StoryDirector.Instance.CurrentChapter);
            }
        }

        #region Construction

        private void BuildUI()
        {
            if (progressionPanel != null) return;

            font = ResolveFont();

            BuildProgressionPanel();
            BuildChapterPanel();
            BuildNotificationPanel();
            BuildDeathPanel();
            BuildEndingPanel();
            BuildControlsPanel();
        }

        private void BuildControlsPanel()
        {
            // Mobile uses the touch HUD instead of the desktop key legend.
            if (PerimeterInput.IsMobile) return;

            RectTransform panel = CreateRect("ControlsPanel", transform, typeof(Image));
            SetRect(panel, Vector2.zero, Vector2.zero, Vector2.zero,
                new Vector2(18f, 42f), new Vector2(318f, 122f));

            Image bg = panel.GetComponent<Image>();
            bg.color = new Color(0.03f, 0.06f, 0.07f, 0.72f);
            bg.raycastTarget = false;
            controlsPanel = panel.gameObject;

            Text hint = CreateText(panel, "Hint",
                "<b>УПРАВЛЕНИЕ</b>\n" +
                "WASD — движение · Shift — бег\n" +
                "E — действие · H — поесть на кордоне\n" +
                "1–5 — оружие · ЛКМ — применить\n" +
                "ПКМ — прицел · R — перезарядка\n" +
                "Tab/B — планшет · G — бросить бревно",
                13, TextAnchor.UpperLeft);
            SetRect(hint.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero);
            hint.rectTransform.offsetMin = new Vector2(12f, 8f);
            hint.rectTransform.offsetMax = new Vector2(-10f, -6f);
            hint.color = new Color(0.78f, 0.86f, 0.80f, 0.92f);
            hint.lineSpacing = 1.08f;
        }

        private void HandleCameraModeChanged(CameraMode mode)
        {
            if (controlsPanel != null)
            {
                controlsPanel.SetActive(mode == CameraMode.FPV);
            }
        }

        private void HandleNotification(string message)
        {
            ShowNotification(message);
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

        private void BuildProgressionPanel()
        {
            RectTransform panel = CreateRect("ProgressionPanel", transform, typeof(Image));
            SetRect(panel, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-25f, -25f), new Vector2(360f, 68f));
            Image bg = panel.GetComponent<Image>();
            bg.color = PanelColor;
            bg.raycastTarget = false;
            progressionPanel = panel.gameObject;

            RectTransform accent = CreateRect("Accent", panel);
            SetRect(accent, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0f), new Vector2(4f, 0f));
            Image accentImage = accent.gameObject.AddComponent<Image>();
            accentImage.color = PanelEdgeColor;
            accentImage.raycastTarget = false;

            levelText = CreateText(panel, "LevelText", string.Empty, 17, TextAnchor.MiddleLeft);
            levelText.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            levelText.rectTransform.anchorMax = new Vector2(1f, 1f);
            levelText.rectTransform.offsetMin = new Vector2(16f, 0f);
            levelText.rectTransform.offsetMax = new Vector2(-12f, -5f);
            levelText.color = SoftText;

            perkText = CreateText(panel, "PerkText", string.Empty, 13, TextAnchor.MiddleLeft);
            perkText.rectTransform.anchorMin = new Vector2(0f, 0.20f);
            perkText.rectTransform.anchorMax = new Vector2(1f, 0.52f);
            perkText.rectTransform.offsetMin = new Vector2(16f, 0f);
            perkText.rectTransform.offsetMax = new Vector2(-12f, 0f);
            perkText.color = new Color(0.62f, 0.82f, 0.71f, 1f);

            RectTransform bar = CreateRect("XPBar", panel, typeof(Image));
            SetRect(bar, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, Vector2.zero);
            bar.offsetMin = new Vector2(16f, 6f);
            bar.offsetMax = new Vector2(-12f, 13f);
            Image barBg = bar.GetComponent<Image>();
            barBg.color = new Color(0.10f, 0.13f, 0.14f, 1f);
            barBg.raycastTarget = false;

            RectTransform fill = CreateRect("Fill", bar, typeof(Image));
            SetRect(fill, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            xpFill = fill.GetComponent<Image>();
            xpFill.color = Amber;
            xpFill.raycastTarget = false;
            xpFill.type = Image.Type.Filled;
            xpFill.fillMethod = Image.FillMethod.Horizontal;
            xpFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        }

        private void BuildChapterPanel()
        {
            RectTransform panel = CreateRect("ChapterPanel", transform, typeof(Image));
            SetRect(panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -180f), new Vector2(720f, 158f));
            Image bg = panel.GetComponent<Image>();
            bg.color = new Color(0.035f, 0.075f, 0.09f, 0.97f);
            bg.raycastTarget = false;
            chapterPanel = panel.gameObject;

            RectTransform accent = CreateRect("Accent", panel, typeof(Image));
            SetRect(accent, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, Vector2.zero);
            accent.offsetMin = new Vector2(0f, 0f);
            accent.offsetMax = new Vector2(0f, 3f);
            accent.GetComponent<Image>().color = Amber;
            accent.GetComponent<Image>().raycastTarget = false;

            chapterTitle = CreateText(panel, "Title", string.Empty, 23, TextAnchor.MiddleLeft);
            chapterTitle.fontStyle = FontStyle.Bold;
            SetRect(chapterTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -10f), new Vector2(-44f, 34f));
            chapterTitle.color = Amber;

            chapterBody = CreateText(panel, "Body", string.Empty, 17, TextAnchor.UpperLeft);
            SetRect(chapterBody.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            chapterBody.rectTransform.offsetMin = new Vector2(22f, 30f);
            chapterBody.rectTransform.offsetMax = new Vector2(-22f, -48f);
            chapterBody.color = SoftText;

            chapterHint = CreateText(panel, "Hint", string.Empty, 15, TextAnchor.MiddleLeft);
            chapterHint.fontStyle = FontStyle.Italic;
            SetRect(chapterHint.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 9f), new Vector2(-44f, 24f));
            chapterHint.color = new Color(0.68f, 0.78f, 0.70f, 1f);

            chapterPanel.SetActive(false);
        }

        private void BuildNotificationPanel()
        {
            RectTransform panel = CreateRect("NotificationPanel", transform, typeof(Image));
            SetRect(panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 150f), new Vector2(620f, 52f));
            Image bg = panel.GetComponent<Image>();
            bg.color = new Color(0.055f, 0.10f, 0.09f, 0.94f);
            bg.raycastTarget = false;
            notificationPanel = panel.gameObject;

            notificationText = CreateText(panel, "Text", string.Empty, 18, TextAnchor.MiddleCenter);
            SetRect(notificationText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            notificationText.rectTransform.offsetMin = new Vector2(12f, 4f);
            notificationText.rectTransform.offsetMax = new Vector2(-12f, -4f);
            notificationText.color = Amber;

            notificationPanel.SetActive(false);
        }

        private void BuildDeathPanel()
        {
            RectTransform panel = CreateRect("DeathPanel", transform, typeof(Image));
            SetRect(panel, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            panel.offsetMin = Vector2.zero;
            panel.offsetMax = Vector2.zero;
            Image bg = panel.GetComponent<Image>();
            bg.color = new Color(0.015f, 0.02f, 0.025f, 0.93f);
            bg.raycastTarget = true;
            deathPanel = panel.gameObject;

            Text title = CreateText(panel, "Title", "ВЫ ПОГИБЛИ", 48, TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(0.86f, 0.28f, 0.22f, 1f);
            SetRect(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 150f), new Vector2(900f, 70f));

            Text subtitle = CreateText(panel, "Subtitle", "Кордон остался без хозяина. Тайга не прощает ошибок.", 21, TextAnchor.MiddleCenter);
            SetRect(subtitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 80f), new Vector2(900f, 40f));
            subtitle.color = SoftText;

            deathStats = CreateText(panel, "Stats", string.Empty, 18, TextAnchor.MiddleCenter);
            SetRect(deathStats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 20f), new Vector2(900f, 60f));
            deathStats.color = Amber;

            Button loadButton = CreateButton(panel, "LoadButton", "ЗАГРУЗИТЬ ПОСЛЕДНЕЕ СОХРАНЕНИЕ",
                new Vector2(-170f, -80f), new Vector2(320f, 52f), new Color(0.16f, 0.40f, 0.32f, 1f),
                () => GameFlowController.Instance?.LoadLastSave());

            Button menuButton = CreateButton(panel, "MenuButton", "В ГЛАВНОЕ МЕНЮ",
                new Vector2(170f, -80f), new Vector2(240f, 52f), new Color(0.18f, 0.22f, 0.23f, 1f),
                () => GameFlowController.Instance?.ReturnToMainMenu());

            if (GameFlowController.Instance != null) { /* keeps callbacks alive through the controller */ }

            deathPanel.SetActive(false);
        }

        private void BuildEndingPanel()
        {
            RectTransform panel = CreateRect("EndingPanel", transform, typeof(Image));
            SetRect(panel, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            panel.offsetMin = Vector2.zero;
            panel.offsetMax = Vector2.zero;
            Image bg = panel.GetComponent<Image>();
            bg.color = new Color(0.02f, 0.035f, 0.04f, 0.94f);
            bg.raycastTarget = true;
            endingPanel = panel.gameObject;

            endingTitle = CreateText(panel, "Title", string.Empty, 40, TextAnchor.MiddleCenter);
            endingTitle.fontStyle = FontStyle.Bold;
            endingTitle.color = Amber;
            SetRect(endingTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 190f), new Vector2(1000f, 80f));

            endingBody = CreateText(panel, "Body", string.Empty, 21, TextAnchor.UpperCenter);
            SetRect(endingBody.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 55f), new Vector2(980f, 190f));
            endingBody.color = SoftText;

            endingStats = CreateText(panel, "Stats", string.Empty, 18, TextAnchor.MiddleCenter);
            SetRect(endingStats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -65f), new Vector2(1000f, 50f));
            endingStats.color = Amber;

            CreateButton(panel, "ContinueButton", "ПРОДОЛЖИТЬ ИССЛЕДОВАНИЕ",
                new Vector2(-180f, -150f), new Vector2(330f, 52f), new Color(0.16f, 0.40f, 0.32f, 1f),
                () => GameFlowController.Instance?.ContinueAfterEnding());

            CreateButton(panel, "MenuButton", "В ГЛАВНОЕ МЕНЮ",
                new Vector2(180f, -150f), new Vector2(240f, 52f), new Color(0.18f, 0.22f, 0.23f, 1f),
                () => GameFlowController.Instance?.ReturnToMainMenu());

            endingPanel.SetActive(false);
        }

        #endregion

        #region Runtime updates

        private void RefreshProgression()
        {
            if (levelText == null) return;

            ProgressionManager progression = ProgressionManager.Instance;
            if (progression == null)
            {
                levelText.text = "УРОВЕНЬ 1   0/100 XP";
                if (perkText != null) perkText.text = "Ур. 2: +10 HP · чертёж смотровой вышки";
                if (xpFill != null)
                {
                    xpFill.rectTransform.anchorMax = new Vector2(0f, 1f);
                    xpFill.rectTransform.offsetMin = Vector2.zero;
                    xpFill.rectTransform.offsetMax = Vector2.zero;
                }
                return;
            }

            int level = progression.Level;
            int xp = progression.Experience;
            int next = progression.ExperienceToNextLevel;

            levelText.text =
                $"<b>УРОВЕНЬ {level}</b>   {xp}/{next} XP";

            if (perkText != null)
            {
                perkText.text = progression.GetNextPerkText();
            }

            if (xpFill != null)
            {
                float progress = next > 0 ? Mathf.Clamp01((float)xp / next) : 0f;
                xpFill.rectTransform.anchorMax = new Vector2(progress, 1f);
                xpFill.rectTransform.offsetMin = Vector2.zero;
                xpFill.rectTransform.offsetMax = Vector2.zero;
            }
        }

        private void HandleExperienceChanged(int level, int xp, int xpToNext)
        {
            RefreshProgression();
        }

        private void HandleLevelUp(int newLevel)
        {
            string perk = ProgressionManager.GetPerkForLevel(newLevel);
            ShowNotification($"НОВЫЙ УРОВЕНЬ {newLevel}" + (string.IsNullOrEmpty(perk) ? string.Empty : $" — {perk}"));
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX2D("alarm_bell", 0.35f);
            }
        }

        private void HandleChapterStarted(StoryChapter chapter)
        {
            if (chapter == null) return;
            if (chapterPanel == null)
            {
                pendingChapter = chapter;
                return;
            }

            ShowChapter(chapter);
        }

        private void HandleLoreNote(string title, string text)
        {
            if (chapterPanel == null) return;

            chapterTitle.text = $"ЗАПИСЬ · {title}";
            chapterBody.text = text;
            if (chapterHint != null) chapterHint.text = "Запись сохранена в архиве кордона.";

            chapterPanel.SetActive(true);
            if (chapterRoutine != null) StopCoroutine(chapterRoutine);
            chapterRoutine = StartCoroutine(HideChapterAfter(12f));
        }

        private void ShowChapter(StoryChapter chapter)
        {
            if (chapter == null || chapterPanel == null) return;

            chapterTitle.text = chapter.title;
            chapterBody.text = chapter.text;

            if (chapterHint != null)
            {
                chapterHint.text = string.IsNullOrWhiteSpace(chapter.objectiveHint)
                    ? string.Empty
                    : $"Цель: {chapter.objectiveHint}";
            }

            chapterPanel.SetActive(true);
            if (chapterRoutine != null) StopCoroutine(chapterRoutine);
            chapterRoutine = StartCoroutine(HideChapterAfter(10f));
        }

        private IEnumerator HideChapterAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            if (chapterPanel != null) chapterPanel.SetActive(false);
            chapterRoutine = null;
        }

        private void ShowNotification(string message)
        {
            if (notificationPanel == null || string.IsNullOrWhiteSpace(message)) return;

            notificationText.text = message;
            notificationPanel.SetActive(true);
            if (notificationRoutine != null) StopCoroutine(notificationRoutine);
            notificationRoutine = StartCoroutine(HideNotificationAfter(5f));
        }

        private IEnumerator HideNotificationAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            if (notificationPanel != null) notificationPanel.SetActive(false);
            notificationRoutine = null;
        }

        public void ShowDeathScreen()
        {
            if (deathPanel == null) return;

            int day = TimeManager.Instance != null ? TimeManager.Instance.CurrentDay : 1;
            int level = ProgressionManager.Instance != null ? ProgressionManager.Instance.Level : 1;
            if (deathStats != null)
            {
                deathStats.text = $"День {day} · Уровень {level} · Погиб в тайге";
            }

            deathPanel.SetActive(true);
            if (chapterPanel != null) chapterPanel.SetActive(false);
            if (notificationPanel != null) notificationPanel.SetActive(false);
        }

        public void HideDeathScreen()
        {
            if (deathPanel != null) deathPanel.SetActive(false);
        }

        private void HandleEndingReached(StoryEndingInfo info)
        {
            ShowEndingScreen(info);
        }

        public void ShowEndingScreen(StoryEndingInfo info)
        {
            if (endingPanel == null || info == null) return;

            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            endingTitle.text = info.title;
            endingBody.text = info.epilogue;
            endingStats.text =
                $"День {info.day} · Уровень {info.level} · " +
                $"Заданий выполнено: {info.completedQuests} · Глав: {info.chaptersCompleted}";

            endingPanel.SetActive(true);
            if (chapterPanel != null) chapterPanel.SetActive(false);
        }

        public void HideEndingScreen()
        {
            if (endingPanel != null) endingPanel.SetActive(false);
        }

        #endregion

        #region UI helpers

        private RectTransform CreateRect(string name, Transform parent, params System.Type[] extraComponents)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            if (extraComponents != null)
            {
                foreach (System.Type type in extraComponents)
                {
                    if (go.GetComponent(type) == null) go.AddComponent(type);
                }
            }

            return (RectTransform)go.transform;
        }

        private Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor anchor)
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

        private Button CreateButton(Transform parent, string name, string label, Vector2 position, Vector2 size, Color color, UnityEngine.Events.UnityAction onClick)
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

            Text text = CreateText(go.transform, "Label", label, 17, TextAnchor.MiddleCenter);
            SetRect(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            text.rectTransform.offsetMin = new Vector2(8f, 4f);
            text.rectTransform.offsetMax = new Vector2(-8f, -4f);
            text.color = Color.white;
            text.fontStyle = FontStyle.Bold;

            return button;
        }

        private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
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
