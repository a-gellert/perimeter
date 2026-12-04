using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using Perimeter.UI;
using Perimeter.Building;

namespace Perimeter.Editor
{
    public static class FullUISetup
    {
        private static Font defaultFont;

        public static void Setup()
        {
            defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (defaultFont == null) defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            GameObject canvasGo = GameObject.Find("Canvas");
            if (canvasGo == null)
            {
                Debug.LogError("No Canvas found!");
                return;
            }

            Undo.RegisterFullObjectHierarchyUndo(canvasGo, "Setup Perimeter Full GUI");

            // 1. Setup Canvas Scaler
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = 1.0f;
            }

            var adaptive = canvasGo.GetComponent<AdaptiveUIScale>();
            if (adaptive == null) adaptive = canvasGo.AddComponent<AdaptiveUIScale>();

            // 2. Setup HUD
            SetupHUD(canvasGo);

            // 3. Setup Architect UI (Tablet)
            SetupArchitectUI(canvasGo);

            // 4. Setup Quest tracker and event toast
            SetupQuestHUD(canvasGo);

            // 5. Setup Sleep Dialog
            SetupSleepDialog(canvasGo);

            // 6. Setup Pause Menu
            SetupPauseMenu(canvasGo);

            EditorUtility.SetDirty(canvasGo);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(canvasGo.scene);
            Debug.Log("[FullUISetup] Complete UI rebuilt and styled with clean military survival aesthetic!");
        }

        #region HUD SETUP
        private static void SetupHUD(GameObject canvasGo)
        {
            Transform hudT = canvasGo.transform.Find("HUD");
            if (hudT == null)
            {
                GameObject hudGo = new GameObject("HUD", typeof(RectTransform), typeof(HUDController));
                hudT = hudGo.transform;
                hudT.SetParent(canvasGo.transform, false);
            }

            RectTransform hudRect = hudT.GetComponent<RectTransform>();
            SetStretchFull(hudRect);

            HUDController hudCtrl = hudT.GetComponent<HUDController>();

            // --- Crosshair ---
            Transform crosshairT = hudT.Find("Crosshair");
            if (crosshairT == null)
            {
                var ch = CreateUIObject("Crosshair", hudT);
                var img = ch.AddComponent<Image>();
                img.color = new Color(1f, 1f, 1f, 0.45f);
                var rt = ch.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(4, 4);
            }

            // --- Top Left / Vitals Panel ---
            Transform vitalsT = hudT.Find("VitalsPanel");
            if (vitalsT == null)
            {
                var vGo = CreateUIObject("VitalsPanel", hudT);
                vitalsT = vGo.transform;
            }
            RectTransform vitalsRect = vitalsT.GetComponent<RectTransform>();
            vitalsRect.anchorMin = vitalsRect.anchorMax = new Vector2(0f, 1f);
            vitalsRect.pivot = new Vector2(0f, 1f);
            vitalsRect.anchoredPosition = new Vector2(25, -25);
            vitalsRect.sizeDelta = new Vector2(320, 150);

            // Background panel for vitals
            var vitalsBg = vitalsT.GetComponent<Image>();
            if (vitalsBg == null) vitalsBg = vitalsT.gameObject.AddComponent<Image>();
            vitalsBg.color = new Color(0.06f, 0.08f, 0.09f, 0.85f);

            // HP Bar
            var (hpSlider, hpText) = CreateStatBar(vitalsT, "HP_Bar", "ЗДОРОВЬЕ", new Color(0.85f, 0.22f, 0.22f, 1f), 0);
            
            // Stamina Bar
            var (staminaSlider, staminaText) = CreateStatBar(vitalsT, "Stamina_Bar", "СТАМИНА", new Color(0.25f, 0.70f, 0.90f, 1f), 1);

            // Hunger Bar
            var (hungerSlider, _) = CreateStatBar(vitalsT, "Hunger_Bar", "СЫТОСТЬ", new Color(0.85f, 0.65f, 0.20f, 1f), 2);

            // Logs Carried Text (attached below vitals)
            Transform logsT = vitalsT.Find("LogsCarried_Text");
            Text logsText;
            if (logsT == null)
            {
                var lGo = CreateUIObject("LogsCarried_Text", vitalsT);
                logsText = lGo.AddComponent<Text>();
                logsT = lGo.transform;
            }
            else
            {
                logsText = logsT.GetComponent<Text>();
            }
            RectTransform logsRect = logsT.GetComponent<RectTransform>();
            logsRect.anchorMin = logsRect.anchorMax = new Vector2(0f, 0f);
            logsRect.pivot = new Vector2(0f, 0f);
            logsRect.anchoredPosition = new Vector2(12, 10);
            logsRect.sizeDelta = new Vector2(296, 22);
            FormatText(logsText, "Брёвна на плече: 0 / 3", 14, FontStyle.Bold, new Color(0.9f, 0.85f, 0.7f, 1f), TextAnchor.MiddleLeft);

            // Clean up old loose HP_Text / Stamina_Text if they were direct children
            Transform oldHp = vitalsT.Find("HP_Text");
            if (oldHp != null && oldHp != hpText.transform) Object.DestroyImmediate(oldHp.gameObject);
            Transform oldStamina = vitalsT.Find("Stamina_Text");
            if (oldStamina != null && oldStamina != staminaText.transform) Object.DestroyImmediate(oldStamina.gameObject);

            // --- Top Center Panel (Time, Day, Zone) ---
            Transform topCenterT = hudT.Find("TopCenterPanel");
            if (topCenterT == null)
            {
                var tcGo = CreateUIObject("TopCenterPanel", hudT);
                topCenterT = tcGo.transform;
            }
            RectTransform topCenterRect = topCenterT.GetComponent<RectTransform>();
            topCenterRect.anchorMin = topCenterRect.anchorMax = new Vector2(0.5f, 1f);
            topCenterRect.pivot = new Vector2(0.5f, 1f);
            topCenterRect.anchoredPosition = new Vector2(0, -20);
            topCenterRect.sizeDelta = new Vector2(400, 65);

            var tcBg = topCenterT.GetComponent<Image>();
            if (tcBg == null) tcBg = topCenterT.gameObject.AddComponent<Image>();
            tcBg.color = new Color(0.06f, 0.08f, 0.09f, 0.82f);

            // Time & Day Text
            Transform timeT = topCenterT.Find("TimeText");
            Text timeText;
            if (timeT == null)
            {
                var tGo = CreateUIObject("TimeText", topCenterT);
                timeText = tGo.AddComponent<Text>();
                timeT = tGo.transform;
            }
            else
            {
                timeText = timeT.GetComponent<Text>();
            }
            RectTransform timeRect = timeT.GetComponent<RectTransform>();
            timeRect.anchorMin = new Vector2(0, 0.5f);
            timeRect.anchorMax = new Vector2(1, 1f);
            timeRect.offsetMin = new Vector2(10, 0);
            timeRect.offsetMax = new Vector2(-10, -5);
            FormatText(timeText, "День 1 — 08:00 [День]", 17, FontStyle.Bold, new Color(1f, 0.9f, 0.6f, 1f), TextAnchor.MiddleCenter);

            // Zone Name Text
            Transform zoneT = topCenterT.Find("ZoneText");
            Text zoneText;
            if (zoneT == null)
            {
                var zGo = CreateUIObject("ZoneText", topCenterT);
                zoneText = zGo.AddComponent<Text>();
                zoneT = zGo.transform;
            }
            else
            {
                zoneText = zoneT.GetComponent<Text>();
            }
            RectTransform zoneRect = zoneT.GetComponent<RectTransform>();
            zoneRect.anchorMin = new Vector2(0, 0f);
            zoneRect.anchorMax = new Vector2(1, 0.5f);
            zoneRect.offsetMin = new Vector2(10, 4);
            zoneRect.offsetMax = new Vector2(-10, 0);
            FormatText(zoneText, "БАЗОВЫЙ ЛАГЕРЬ", 14, FontStyle.Normal, new Color(0.75f, 0.85f, 0.75f, 1f), TextAnchor.MiddleCenter);

            // --- Bottom Right / Ammo & Weapon ---
            Transform weaponPanelT = hudT.Find("WeaponPanel");
            if (weaponPanelT == null)
            {
                var wpGo = CreateUIObject("WeaponPanel", hudT);
                weaponPanelT = wpGo.transform;
            }
            RectTransform wpRect = weaponPanelT.GetComponent<RectTransform>();
            wpRect.anchorMin = wpRect.anchorMax = new Vector2(1f, 0f);
            wpRect.pivot = new Vector2(1f, 0f);
            wpRect.anchoredPosition = new Vector2(-25, 25);
            wpRect.sizeDelta = new Vector2(220, 55);

            var wpBg = weaponPanelT.GetComponent<Image>();
            if (wpBg == null) wpBg = weaponPanelT.gameObject.AddComponent<Image>();
            wpBg.color = new Color(0.06f, 0.08f, 0.09f, 0.82f);

            Transform ammoT = weaponPanelT.Find("AmmoText");
            Text ammoText;
            if (ammoT == null)
            {
                var aGo = CreateUIObject("AmmoText", weaponPanelT);
                ammoText = aGo.AddComponent<Text>();
                ammoT = aGo.transform;
            }
            else
            {
                ammoText = ammoT.GetComponent<Text>();
            }
            RectTransform ammoRect = ammoT.GetComponent<RectTransform>();
            ammoRect.anchorMin = Vector2.zero;
            ammoRect.anchorMax = Vector2.one;
            ammoRect.offsetMin = new Vector2(10, 5);
            ammoRect.offsetMax = new Vector2(-10, -5);
            FormatText(ammoText, "ОРУЖИЕ: В РУКАХ\nБОЕПРИПАСЫ: ∞", 14, FontStyle.Bold, new Color(0.9f, 0.9f, 0.9f, 1f), TextAnchor.MiddleCenter);

            // --- Interaction Prompt (Center-Bottom) ---
            Transform promptT = hudT.Find("InteractionPrompt");
            Text promptText;
            if (promptT == null)
            {
                var pGo = CreateUIObject("InteractionPrompt", hudT);
                promptText = pGo.AddComponent<Text>();
                promptT = pGo.transform;
            }
            else
            {
                promptText = promptT.GetComponent<Text>();
            }
            RectTransform promptRect = promptT.GetComponent<RectTransform>();
            promptRect.anchorMin = promptRect.anchorMax = new Vector2(0.5f, 0.35f);
            promptRect.pivot = new Vector2(0.5f, 0.5f);
            promptRect.anchoredPosition = Vector2.zero;
            promptRect.sizeDelta = new Vector2(500, 45);
            FormatText(promptText, "[E] ВЗАИМОДЕЙСТВОВАТЬ", 18, FontStyle.Bold, new Color(1f, 0.92f, 0.3f, 1f), TextAnchor.MiddleCenter);

            // Outline for interaction prompt
            var outline = promptT.GetComponent<Outline>();
            if (outline == null) outline = promptT.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, 0.8f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            // --- Alarm Banner (Top Warning) ---
            Transform alarmT = hudT.Find("AlarmBanner");
            GameObject alarmBannerGo;
            Text alarmText;
            if (alarmT == null)
            {
                alarmBannerGo = CreateUIObject("AlarmBanner", hudT);
                alarmT = alarmBannerGo.transform;
            }
            else
            {
                alarmBannerGo = alarmT.gameObject;
            }
            RectTransform alarmRect = alarmT.GetComponent<RectTransform>();
            alarmRect.anchorMin = alarmRect.anchorMax = new Vector2(0.5f, 0.88f);
            alarmRect.pivot = new Vector2(0.5f, 0.5f);
            alarmRect.anchoredPosition = Vector2.zero;
            alarmRect.sizeDelta = new Vector2(620, 50);

            var alarmBg = alarmT.GetComponent<Image>();
            if (alarmBg == null) alarmBg = alarmT.gameObject.AddComponent<Image>();
            alarmBg.color = new Color(0.75f, 0.12f, 0.12f, 0.92f);

            Transform alarmTextT = alarmT.Find("AlarmText");
            if (alarmTextT == null)
            {
                var atGo = CreateUIObject("AlarmText", alarmT);
                alarmText = atGo.AddComponent<Text>();
                alarmTextT = atGo.transform;
            }
            else
            {
                alarmText = alarmTextT.GetComponent<Text>();
            }
            RectTransform atRect = alarmTextT.GetComponent<RectTransform>();
            atRect.anchorMin = Vector2.zero;
            atRect.anchorMax = Vector2.one;
            atRect.offsetMin = atRect.offsetMax = Vector2.zero;
            FormatText(alarmText, "ТРЕВОГА! ПЕРИМЕТР ПРОБИТ!", 20, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);

            // --- Architect Pill Button (Shortcut to open tablet) ---
            Transform pillT = hudT.Find("ArchitectPillButton");
            GameObject pillGo;
            if (pillT == null)
            {
                pillGo = CreateUIObject("ArchitectPillButton", hudT);
                pillT = pillGo.transform;
            }
            else
            {
                pillGo = pillT.gameObject;
            }
            RectTransform pillRect = pillT.GetComponent<RectTransform>();
            pillRect.anchorMin = pillRect.anchorMax = new Vector2(1f, 1f);
            pillRect.pivot = new Vector2(1f, 1f);
            pillRect.anchoredPosition = new Vector2(-25, -25);
            pillRect.sizeDelta = new Vector2(160, 42);

            var pillImg = pillGo.GetComponent<Image>();
            if (pillImg == null) pillImg = pillGo.AddComponent<Image>();
            pillImg.color = new Color(0.15f, 0.35f, 0.45f, 0.9f);

            var pillBtn = pillGo.GetComponent<Button>();
            if (pillBtn == null) pillBtn = pillGo.AddComponent<Button>();

            Transform pillTextT = pillT.Find("Label");
            Text pillLabel;
            if (pillTextT == null)
            {
                var lGo = CreateUIObject("Label", pillT);
                pillLabel = lGo.AddComponent<Text>();
                pillTextT = lGo.transform;
            }
            else
            {
                pillLabel = pillTextT.GetComponent<Text>();
            }
            SetStretchFull(pillTextT.GetComponent<RectTransform>());
            FormatText(pillLabel, "[TAB / B] ПЛАНШЕТ", 14, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);

            pillBtn.onClick.RemoveAllListeners();
            pillBtn.onClick.AddListener(hudCtrl.OnToggleTabletClicked);

            // Wire HUDController serialized fields
            SerializedObject hudSo = new SerializedObject(hudCtrl);
            hudSo.FindProperty("hpSlider").objectReferenceValue = hpSlider;
            hudSo.FindProperty("staminaSlider").objectReferenceValue = staminaSlider;
            hudSo.FindProperty("hungerSlider").objectReferenceValue = hungerSlider;
            hudSo.FindProperty("hpText").objectReferenceValue = hpText;
            hudSo.FindProperty("staminaText").objectReferenceValue = staminaText;
            hudSo.FindProperty("logsCarriedText").objectReferenceValue = logsText;
            hudSo.FindProperty("timeDayText").objectReferenceValue = timeText;
            hudSo.FindProperty("zoneNameText").objectReferenceValue = zoneText;
            hudSo.FindProperty("weaponAmmoText").objectReferenceValue = ammoText;
            hudSo.FindProperty("interactionPromptText").objectReferenceValue = promptText;
            hudSo.FindProperty("alarmBanner").objectReferenceValue = alarmBannerGo;
            hudSo.FindProperty("alarmText").objectReferenceValue = alarmText;
            hudSo.FindProperty("architectPillButton").objectReferenceValue = pillGo;
            hudSo.ApplyModifiedProperties();

            alarmBannerGo.SetActive(false);
        }

        private static (Slider, Text) CreateStatBar(Transform parent, string name, string label, Color barColor, int index)
        {
            Transform existing = parent.Find(name);
            GameObject barGo;
            if (existing == null)
            {
                barGo = CreateUIObject(name, parent);
                existing = barGo.transform;
            }
            else
            {
                barGo = existing.gameObject;
            }

            RectTransform rt = barGo.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(12, -12 - index * 34);
            rt.sizeDelta = new Vector2(296, 26);

            // Slider component
            Slider slider = barGo.GetComponent<Slider>();
            if (slider == null) slider = barGo.AddComponent<Slider>();
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;

            // Background
            Transform bgT = existing.Find("Background");
            if (bgT == null) bgT = CreateUIObject("Background", existing).transform;
            SetStretchFull(bgT.GetComponent<RectTransform>());
            var bgImg = bgT.GetComponent<Image>();
            if (bgImg == null) bgImg = bgT.gameObject.AddComponent<Image>();
            bgImg.color = new Color(0.12f, 0.15f, 0.17f, 0.95f);

            // Fill Area
            Transform fillArea = existing.Find("Fill Area");
            if (fillArea == null) fillArea = CreateUIObject("Fill Area", existing).transform;
            RectTransform faRect = fillArea.GetComponent<RectTransform>();
            SetStretchFull(faRect);
            faRect.offsetMin = new Vector2(2, 2);
            faRect.offsetMax = new Vector2(-2, -2);

            Transform fillT = fillArea.Find("Fill");
            if (fillT == null) fillT = CreateUIObject("Fill", fillArea).transform;
            RectTransform fillRect = fillT.GetComponent<RectTransform>();
            SetStretchFull(fillRect);
            var fillImg = fillT.GetComponent<Image>();
            if (fillImg == null) fillImg = fillT.gameObject.AddComponent<Image>();
            fillImg.color = barColor;

            slider.fillRect = fillRect;
            slider.targetGraphic = fillImg;

            // Stat Value Text overlay
            Transform textT = existing.Find("Text");
            Text valText;
            if (textT == null)
            {
                var tGo = CreateUIObject("Text", existing);
                valText = tGo.AddComponent<Text>();
                textT = tGo.transform;
            }
            else
            {
                valText = textT.GetComponent<Text>();
            }
            RectTransform textRect = textT.GetComponent<RectTransform>();
            SetStretchFull(textRect);
            textRect.offsetMin = new Vector2(8, 0);
            textRect.offsetMax = new Vector2(-8, 0);
            FormatText(valText, label + ": 100", 12, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);

            return (slider, valText);
        }
        #endregion

        #region ARCHITECT UI (TABLET)
        private static void SetupArchitectUI(GameObject canvasGo)
        {
            Transform archT = canvasGo.transform.Find("ArchitectUI");
            if (archT == null)
            {
                GameObject go = new GameObject("ArchitectUI", typeof(RectTransform), typeof(ArchitectUI));
                archT = go.transform;
                archT.SetParent(canvasGo.transform, false);
            }
            SetStretchFull(archT.GetComponent<RectTransform>());

            ArchitectUI archCtrl = archT.GetComponent<ArchitectUI>();

            // TabletPanel (Main dark tech window)
            Transform tabletT = archT.Find("TabletPanel");
            GameObject tabletGo;
            if (tabletT == null)
            {
                tabletGo = CreateUIObject("TabletPanel", archT);
                tabletT = tabletGo.transform;
            }
            else
            {
                tabletGo = tabletT.gameObject;
            }

            RectTransform tabRect = tabletT.GetComponent<RectTransform>();
            tabRect.anchorMin = tabRect.anchorMax = tabRect.pivot = new Vector2(0.5f, 0f);
            tabRect.anchoredPosition = new Vector2(0, 18);
            tabRect.sizeDelta = new Vector2(1180, 240);

            var tabBg = tabletT.GetComponent<Image>();
            if (tabBg == null) tabBg = tabletT.gameObject.AddComponent<Image>();
            tabBg.color = new Color(0.08f, 0.11f, 0.13f, 0.96f);

            // Tablet Title
            Transform titleT = tabletT.Find("Title");
            Text titleText;
            if (titleT == null)
            {
                var go = CreateUIObject("Title", tabletT);
                titleText = go.AddComponent<Text>();
                titleT = go.transform;
            }
            else
            {
                titleText = titleT.GetComponent<Text>();
            }
            RectTransform trRect = titleT.GetComponent<RectTransform>();
            trRect.anchorMin = new Vector2(0, 1);
            trRect.anchorMax = new Vector2(1, 1);
            trRect.pivot = new Vector2(0.5f, 1);
            trRect.anchoredPosition = new Vector2(0, -10);
            trRect.sizeDelta = new Vector2(-30, 26);
            FormatText(titleText, "ПЛАНШЕТ СМОТРИТЕЛЯ // ПРОЕКТИРОВАНИЕ БАЗЫ", 17, FontStyle.Bold, new Color(0.4f, 0.85f, 0.95f, 1f), TextAnchor.MiddleLeft);

            // Subtitle
            Transform subT = tabletT.Find("Subtitle");
            Text subText;
            if (subT == null)
            {
                var go = CreateUIObject("Subtitle", tabletT);
                subText = go.AddComponent<Text>();
                subT = go.transform;
            }
            else
            {
                subText = subT.GetComponent<Text>();
            }
            RectTransform sRect = subT.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0, 1);
            sRect.anchorMax = new Vector2(1, 1);
            sRect.pivot = new Vector2(0.5f, 1);
            sRect.anchoredPosition = new Vector2(0, -36);
            sRect.sizeDelta = new Vector2(-30, 20);
            FormatText(subText, "Базовая секция периметра. Дёшево и быстро.", 11, FontStyle.Italic, new Color(0.7f, 0.75f, 0.8f, 1f), TextAnchor.MiddleLeft);

            // Grid for blueprints
            Transform gridT = tabletT.Find("BlueprintGrid");
            if (gridT == null) gridT = CreateUIObject("BlueprintGrid", tabletT).transform;
            RectTransform gridRect = gridT.GetComponent<RectTransform>();
            gridRect.anchorMin = new Vector2(0.015f, 0.30f);
            gridRect.anchorMax = new Vector2(0.985f, 0.78f);
            gridRect.offsetMin = gridRect.offsetMax = Vector2.zero;

            string[] blueprintNames = new string[]
            {
                "1. ЧАСТОКОЛ\n[Оборона]",
                "2. УКРЕПЛЕННЫЕ ВОРОТА\n[Проход]",
                "3. ВЫШКА НАБЛЮДЕНИЯ\n[Обзор]",
                "4. УФ-ПРОЖЕКТОР\n[Защита от спор]",
                "5. БАРАК ВЫЖИВШИХ\n[Жильё]",
                "6. КАПКАН\n[Защита периметра]"
            };

            Button[] buttons = new Button[6];
            float btnW = 172;
            float btnH = 100;
            float spacing = 10;
            float totalW = 6 * btnW + 5 * spacing;
            float startX = -totalW / 2f + btnW / 2f;

            for (int i = 0; i < 6; i++)
            {
                string bName = "BP_Button_" + i;
                Transform bT = gridT.Find(bName);
                Button btn;
                Text bLabel;
                if (bT == null)
                {
                    var bGo = CreateUIObject(bName, gridT);
                    bT = bGo.transform;
                    btn = bGo.AddComponent<Button>();
                    var bImg = bGo.AddComponent<Image>();
                    bImg.color = new Color(0.16f, 0.22f, 0.26f, 1f);

                    var lblGo = CreateUIObject("Text", bT);
                    bLabel = lblGo.AddComponent<Text>();
                    SetStretchFull(lblGo.GetComponent<RectTransform>());
                    lblGo.GetComponent<RectTransform>().offsetMin = new Vector2(8, 8);
                    lblGo.GetComponent<RectTransform>().offsetMax = new Vector2(-8, -8);
                }
                else
                {
                    btn = bT.GetComponent<Button>();
                    bLabel = bT.Find("Text").GetComponent<Text>();
                }

                RectTransform bRect = bT.GetComponent<RectTransform>();
                bRect.anchorMin = bRect.anchorMax = bRect.pivot = new Vector2(0.5f, 0.5f);
                bRect.anchoredPosition = new Vector2(startX + i * (btnW + spacing), 0);
                bRect.sizeDelta = new Vector2(btnW, btnH);

                FormatText(bLabel, blueprintNames[i], 12, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
                buttons[i] = btn;
            }

            // Cost Description Box
            Transform costBoxT = tabletT.Find("CostBox");
            if (costBoxT == null) costBoxT = CreateUIObject("CostBox", tabletT).transform;
            RectTransform cbRect = costBoxT.GetComponent<RectTransform>();
            cbRect.anchorMin = new Vector2(0.015f, 0.16f);
            cbRect.anchorMax = new Vector2(0.42f, 0.29f);
            cbRect.offsetMin = cbRect.offsetMax = Vector2.zero;

            var cbBg = costBoxT.GetComponent<Image>();
            if (cbBg == null) cbBg = costBoxT.gameObject.AddComponent<Image>();
            cbBg.color = new Color(0.04f, 0.06f, 0.07f, 0.9f);

            Transform costDescT = tabletT.Find("CostDescription");
            if (costDescT == null) costDescT = costBoxT.Find("CostDescription");
            Text costText;
            if (costDescT == null)
            {
                var cdGo = CreateUIObject("CostDescription", costBoxT);
                costText = cdGo.AddComponent<Text>();
                costDescT = cdGo.transform;
            }
            else
            {
                costDescT.SetParent(costBoxT, false);
                costText = costDescT.GetComponent<Text>();
            }
            SetStretchFull(costDescT.GetComponent<RectTransform>());
            costDescT.GetComponent<RectTransform>().offsetMin = new Vector2(10, 0);
            costDescT.GetComponent<RectTransform>().offsetMax = new Vector2(-10, 0);
            FormatText(costText, "Частокол: 4 бр. · 2 металла", 11, FontStyle.Bold, new Color(1f, 0.85f, 0.35f, 1f), TextAnchor.MiddleLeft);

            // Live resource counter
            Text resourcesText = CreateOrGetText(tabletT, "ResourcesText");
            RectTransform resRect = resourcesText.GetComponent<RectTransform>();
            resRect.anchorMin = new Vector2(0.43f, 0.16f);
            resRect.anchorMax = new Vector2(0.78f, 0.29f);
            resRect.offsetMin = new Vector2(8f, 0f);
            resRect.offsetMax = new Vector2(-8f, 0f);
            FormatText(resourcesText, "Брёвна: 0 (+0)   Металл: 0   Янтарь: 0", 11, FontStyle.Normal, new Color(0.8f, 0.9f, 0.8f, 1f), TextAnchor.MiddleLeft);

            // Placement validity feedback
            Text placementStatusText = CreateOrGetText(tabletT, "PlacementStatus");
            RectTransform statusRect = placementStatusText.GetComponent<RectTransform>();
            statusRect.anchorMin = new Vector2(0.43f, 0.03f);
            statusRect.anchorMax = new Vector2(0.82f, 0.15f);
            statusRect.offsetMin = new Vector2(8f, 0f);
            statusRect.offsetMax = new Vector2(-8f, 0f);
            FormatText(placementStatusText, "Наведите курсор на землю", 12, FontStyle.Bold, new Color(0.45f, 0.95f, 0.55f, 1f), TextAnchor.MiddleLeft);

            // Compact controls reminder
            Text controlsText = CreateOrGetText(tabletT, "ControlsText");
            RectTransform controlsRect = controlsText.GetComponent<RectTransform>();
            controlsRect.anchorMin = new Vector2(0.015f, 0.03f);
            controlsRect.anchorMax = new Vector2(0.42f, 0.15f);
            controlsRect.offsetMin = new Vector2(10f, 0f);
            controlsRect.offsetMax = new Vector2(-10f, 0f);
            FormatText(controlsText, "ЛКМ — поставить · Q/E или кнопки — поворот · WASD — камера · 1–6 — выбор · ПКМ — выйти", 10, FontStyle.Normal, new Color(0.65f, 0.72f, 0.75f, 1f), TextAnchor.MiddleLeft);

            // Return to FPV Button
            Transform retBtnT = tabletT.Find("ReturnButton");
            Button retBtn;
            if (retBtnT == null)
            {
                var rbGo = CreateUIObject("ReturnButton", tabletT);
                retBtn = rbGo.AddComponent<Button>();
                var rbImg = rbGo.AddComponent<Image>();
                rbImg.color = new Color(0.65f, 0.2f, 0.2f, 0.95f);
                retBtnT = rbGo.transform;
            }
            else
            {
                retBtn = retBtnT.GetComponent<Button>();
            }

            Transform retLabelT = retBtnT.Find("Label");
            if (retLabelT == null)
            {
                retLabelT = CreateUIObject("Label", retBtnT).transform;
            }
            Text retLabel = retLabelT.GetComponent<Text>();
            if (retLabel == null) retLabel = retLabelT.gameObject.AddComponent<Text>();
            SetStretchFull(retLabelT.GetComponent<RectTransform>());
            FormatText(retLabel, "[TAB / B] ЗАКРЫТЬ", 11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);

            RectTransform retRect = retBtnT.GetComponent<RectTransform>();
            retRect.anchorMin = retRect.anchorMax = new Vector2(1f, 0f);
            retRect.pivot = new Vector2(1f, 0f);
            retRect.anchoredPosition = new Vector2(-10f, 8f);
            retRect.sizeDelta = new Vector2(170f, 34f);

            retBtn.onClick.RemoveAllListeners();
            retBtn.onClick.AddListener(archCtrl.OnReturnToFpvClicked);

            // Wire ArchitectUI fields
            SerializedObject archSo = new SerializedObject(archCtrl);
            archSo.FindProperty("tabletRootPanel").objectReferenceValue = tabletGo;
            archSo.FindProperty("costDescriptionText").objectReferenceValue = costText;
            archSo.FindProperty("blueprintDescriptionText").objectReferenceValue = subText;
            archSo.FindProperty("returnToFpvButton").objectReferenceValue = retBtn;
            archSo.FindProperty("resourcesText").objectReferenceValue = resourcesText;
            archSo.FindProperty("placementStatusText").objectReferenceValue = placementStatusText;
            archSo.FindProperty("controlsText").objectReferenceValue = controlsText;

            var bpArr = archSo.FindProperty("blueprintButtons");
            bpArr.arraySize = 6;
            for (int i = 0; i < 6; i++)
            {
                bpArr.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
            }

            var builderGo = GameObject.Find("ArchitectBuilder");
            ArchitectBuilder builder = builderGo != null ? builderGo.GetComponent<ArchitectBuilder>() : null;
            if (builder != null)
            {
                archSo.FindProperty("builder").objectReferenceValue = builder;
            }

            // Compact Q/E rotation buttons live in the tablet header so they
            // never cover the blueprint grid.
            foreach (string labelName in new[] { "Title", "Subtitle" })
            {
                Transform label = tabletT.Find(labelName);
                if (label == null) continue;
                RectTransform rect = (RectTransform)label;
                rect.offsetMax = new Vector2(-180f, rect.offsetMax.y);
            }

            Transform oldRotateControls = tabletT.Find("RotationControls");
            if (oldRotateControls != null) Object.DestroyImmediate(oldRotateControls.gameObject);
            GameObject rotateRoot = ArchitectUI.CreateRotationControls(tabletT, builder,
                out ArchitectRotateButton rotateLeft, out ArchitectRotateButton rotateRight);
            rotateRoot.SetActive(false);
            archSo.FindProperty("rotateControlsRoot").objectReferenceValue = rotateRoot;
            archSo.FindProperty("rotateLeftButton").objectReferenceValue = rotateLeft;
            archSo.FindProperty("rotateRightButton").objectReferenceValue = rotateRight;

            archSo.ApplyModifiedProperties();
            tabletGo.SetActive(false);
        }
        #endregion

        #region QUEST HUD SETUP
        private static void SetupQuestHUD(GameObject canvasGo)
        {
            Transform questRootT = canvasGo.transform.Find("QuestHUD");
            if (questRootT == null)
            {
                GameObject root = new GameObject("QuestHUD", typeof(RectTransform), typeof(QuestHUD));
                questRootT = root.transform;
                questRootT.SetParent(canvasGo.transform, false);
            }

            SetStretchFull(questRootT.GetComponent<RectTransform>());
            QuestHUD questCtrl = questRootT.GetComponent<QuestHUD>();
            if (questCtrl == null) questCtrl = questRootT.gameObject.AddComponent<QuestHUD>();

            // --- Active quest tracker (top right, under the tablet button) ---
            Transform trackerT = questRootT.Find("QuestTrackerPanel");
            GameObject trackerGo;
            if (trackerT == null)
            {
                trackerGo = CreateUIObject("QuestTrackerPanel", questRootT);
                trackerT = trackerGo.transform;
            }
            else
            {
                trackerGo = trackerT.gameObject;
            }

            RectTransform trackerRect = trackerT.GetComponent<RectTransform>();
            trackerRect.anchorMin = trackerRect.anchorMax = new Vector2(1f, 1f);
            trackerRect.pivot = new Vector2(1f, 1f);
            trackerRect.anchoredPosition = new Vector2(-25f, -82f);
            trackerRect.sizeDelta = new Vector2(360f, 230f);

            var trackerBg = trackerT.GetComponent<Image>();
            if (trackerBg == null) trackerBg = trackerT.gameObject.AddComponent<Image>();
            trackerBg.color = new Color(0.06f, 0.08f, 0.09f, 0.86f);

            Text trackerHeader = CreateOrGetText(trackerT, "Header");
            RectTransform headerRect = trackerHeader.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = new Vector2(0f, -8f);
            headerRect.sizeDelta = new Vector2(-20f, 24f);
            FormatText(trackerHeader, "АКТИВНЫЕ ЗАДАНИЯ", 13, FontStyle.Bold, new Color(0.4f, 0.85f, 0.95f, 1f), TextAnchor.MiddleLeft);

            Text questList = CreateOrGetText(trackerT, "QuestList");
            RectTransform listRect = questList.GetComponent<RectTransform>();
            listRect.anchorMin = Vector2.zero;
            listRect.anchorMax = Vector2.one;
            listRect.offsetMin = new Vector2(12f, 10f);
            listRect.offsetMax = new Vector2(-12f, -36f);
            FormatText(questList, string.Empty, 11, FontStyle.Normal, new Color(0.9f, 0.94f, 0.9f, 1f), TextAnchor.UpperLeft);
            questList.horizontalOverflow = HorizontalWrapMode.Wrap;
            questList.verticalOverflow = VerticalWrapMode.Overflow;

            // --- World event / quest completion toast (top centre) ---
            Transform toastT = questRootT.Find("EventToastPanel");
            GameObject toastGo;
            if (toastT == null)
            {
                toastGo = CreateUIObject("EventToastPanel", questRootT);
                toastT = toastGo.transform;
            }
            else
            {
                toastGo = toastT.gameObject;
            }

            RectTransform toastRect = toastT.GetComponent<RectTransform>();
            toastRect.anchorMin = toastRect.anchorMax = new Vector2(0.5f, 1f);
            toastRect.pivot = new Vector2(0.5f, 1f);
            toastRect.anchoredPosition = new Vector2(0f, -100f);
            toastRect.sizeDelta = new Vector2(620f, 74f);

            var toastBg = toastT.GetComponent<Image>();
            if (toastBg == null) toastBg = toastT.gameObject.AddComponent<Image>();
            toastBg.color = new Color(0.08f, 0.16f, 0.19f, 0.94f);

            Text toastTitle = CreateOrGetText(toastT, "Title");
            RectTransform toastTitleRect = toastTitle.GetComponent<RectTransform>();
            toastTitleRect.anchorMin = new Vector2(0f, 1f);
            toastTitleRect.anchorMax = new Vector2(1f, 1f);
            toastTitleRect.pivot = new Vector2(0.5f, 1f);
            toastTitleRect.anchoredPosition = new Vector2(0f, -8f);
            toastTitleRect.sizeDelta = new Vector2(-30f, 24f);
            FormatText(toastTitle, string.Empty, 14, FontStyle.Bold, new Color(0.45f, 0.9f, 0.95f, 1f), TextAnchor.MiddleCenter);

            Text toastMessage = CreateOrGetText(toastT, "Message");
            RectTransform toastMessageRect = toastMessage.GetComponent<RectTransform>();
            toastMessageRect.anchorMin = new Vector2(0f, 0f);
            toastMessageRect.anchorMax = new Vector2(1f, 1f);
            toastMessageRect.offsetMin = new Vector2(16f, 8f);
            toastMessageRect.offsetMax = new Vector2(-16f, -32f);
            FormatText(toastMessage, string.Empty, 12, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
            toastMessage.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Display-only UI must never intercept architect placement clicks.
            foreach (Graphic graphic in questRootT.GetComponentsInChildren<Graphic>(true))
            {
                graphic.raycastTarget = false;
            }

            SerializedObject questSo = new SerializedObject(questCtrl);
            questSo.FindProperty("trackerPanel").objectReferenceValue = trackerGo;
            questSo.FindProperty("trackerHeaderText").objectReferenceValue = trackerHeader;
            questSo.FindProperty("questListText").objectReferenceValue = questList;
            questSo.FindProperty("eventToastPanel").objectReferenceValue = toastGo;
            questSo.FindProperty("eventTitleText").objectReferenceValue = toastTitle;
            questSo.FindProperty("eventMessageText").objectReferenceValue = toastMessage;
            questSo.ApplyModifiedProperties();

            trackerGo.SetActive(false);
            toastGo.SetActive(false);
        }
        #endregion

        #region SLEEP DIALOG SETUP
        private static void SetupSleepDialog(GameObject canvasGo)
        {
            Transform sleepT = canvasGo.transform.Find("SleepDialog");
            if (sleepT == null)
            {
                GameObject go = new GameObject("SleepDialog", typeof(RectTransform), typeof(SleepDialog));
                sleepT = go.transform;
                sleepT.SetParent(canvasGo.transform, false);
            }
            SetStretchFull(sleepT.GetComponent<RectTransform>());

            SleepDialog sleepCtrl = sleepT.GetComponent<SleepDialog>();

            Transform sleepPanelT = sleepT.Find("SleepPanel");
            GameObject sleepPanelGo;
            if (sleepPanelT == null)
            {
                sleepPanelGo = CreateUIObject("SleepPanel", sleepT);
                sleepPanelT = sleepPanelGo.transform;
            }
            else
            {
                sleepPanelGo = sleepPanelT.gameObject;
            }

            RectTransform pRect = sleepPanelT.GetComponent<RectTransform>();
            pRect.anchorMin = pRect.anchorMax = pRect.pivot = new Vector2(0.5f, 0.5f);
            pRect.anchoredPosition = Vector2.zero;
            pRect.sizeDelta = new Vector2(500, 320);

            var pBg = sleepPanelT.GetComponent<Image>();
            if (pBg == null) pBg = sleepPanelT.gameObject.AddComponent<Image>();
            pBg.color = new Color(0.08f, 0.10f, 0.12f, 0.97f);

            // Title
            Transform titleT = sleepPanelT.Find("Title");
            Text titleText;
            if (titleT == null)
            {
                var go = CreateUIObject("Title", sleepPanelT);
                titleText = go.AddComponent<Text>();
                titleT = go.transform;
            }
            else
            {
                titleText = titleT.GetComponent<Text>();
            }
            RectTransform trRect = titleT.GetComponent<RectTransform>();
            trRect.anchorMin = new Vector2(0, 1);
            trRect.anchorMax = new Vector2(1, 1);
            trRect.pivot = new Vector2(0.5f, 1);
            trRect.anchoredPosition = new Vector2(0, -20);
            trRect.sizeDelta = new Vector2(-40, 36);
            FormatText(titleText, "ОТДЫХ И СОН В ХИЖИНЕ", 20, FontStyle.Bold, new Color(0.95f, 0.85f, 0.4f, 1f), TextAnchor.MiddleCenter);

            // Subtitle
            Transform subT = sleepPanelT.Find("Subtitle");
            Text subText;
            if (subT == null)
            {
                var go = CreateUIObject("Subtitle", sleepPanelT);
                subText = go.AddComponent<Text>();
                subT = go.transform;
            }
            else
            {
                subText = subT.GetComponent<Text>();
            }
            RectTransform sRect = subT.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0, 1);
            sRect.anchorMax = new Vector2(1, 1);
            sRect.pivot = new Vector2(0.5f, 1);
            sRect.anchoredPosition = new Vector2(0, -55);
            sRect.sizeDelta = new Vector2(-40, 24);
            FormatText(subText, "Выберите продолжительность отдыха. Ночью риск штурма выше!", 13, FontStyle.Italic, new Color(0.7f, 0.75f, 0.8f, 1f), TextAnchor.MiddleCenter);

            // Slider
            Transform sliderT = sleepPanelT.Find("HoursSlider");
            Slider slider;
            if (sliderT == null)
            {
                var go = CreateUIObject("HoursSlider", sleepPanelT);
                slider = go.AddComponent<Slider>();
                sliderT = go.transform;

                // Bg
                var bg = CreateUIObject("Background", sliderT);
                SetStretchFull(bg.GetComponent<RectTransform>());
                bg.GetComponent<RectTransform>().offsetMin = new Vector2(0, 8);
                bg.GetComponent<RectTransform>().offsetMax = new Vector2(0, -8);
                bg.AddComponent<Image>().color = new Color(0.18f, 0.22f, 0.25f, 1f);

                // Fill Area
                var fa = CreateUIObject("Fill Area", sliderT);
                SetStretchFull(fa.GetComponent<RectTransform>());
                fa.GetComponent<RectTransform>().offsetMin = new Vector2(0, 8);
                fa.GetComponent<RectTransform>().offsetMax = new Vector2(0, -8);

                var fill = CreateUIObject("Fill", fa.transform);
                SetStretchFull(fill.GetComponent<RectTransform>());
                var fImg = fill.AddComponent<Image>();
                fImg.color = new Color(0.3f, 0.7f, 0.45f, 1f);

                // Handle Area
                var ha = CreateUIObject("Handle Slide Area", sliderT);
                SetStretchFull(ha.GetComponent<RectTransform>());
                var handle = CreateUIObject("Handle", ha.transform);
                var hRect = handle.GetComponent<RectTransform>();
                hRect.sizeDelta = new Vector2(24, 30);
                var hImg = handle.AddComponent<Image>();
                hImg.color = Color.white;

                slider.fillRect = fill.GetComponent<RectTransform>();
                slider.handleRect = hRect;
                slider.targetGraphic = hImg;
            }
            else
            {
                slider = sliderT.GetComponent<Slider>();
            }
            RectTransform slRect = sliderT.GetComponent<RectTransform>();
            slRect.anchorMin = slRect.anchorMax = slRect.pivot = new Vector2(0.5f, 0.5f);
            slRect.anchoredPosition = new Vector2(0, 15);
            slRect.sizeDelta = new Vector2(380, 36);

            // Hours Label
            Transform hoursLabelT = sleepPanelT.Find("HoursLabel");
            Text hoursLabelText;
            if (hoursLabelT == null)
            {
                var go = CreateUIObject("HoursLabel", sleepPanelT);
                hoursLabelText = go.AddComponent<Text>();
                hoursLabelT = go.transform;
            }
            else
            {
                hoursLabelText = hoursLabelT.GetComponent<Text>();
            }
            RectTransform hlRect = hoursLabelT.GetComponent<RectTransform>();
            hlRect.anchorMin = hlRect.anchorMax = hlRect.pivot = new Vector2(0.5f, 0.5f);
            hlRect.anchoredPosition = new Vector2(0, -35);
            hlRect.sizeDelta = new Vector2(440, 30);
            FormatText(hoursLabelText, "Длительность сна: 8 ч. (Восстановит ~96% сил)", 14, FontStyle.Bold, new Color(0.9f, 0.9f, 0.9f, 1f), TextAnchor.MiddleCenter);

            // Confirm Sleep Button
            Transform sleepBtnT = sleepPanelT.Find("SleepButton");
            Button sleepBtn;
            if (sleepBtnT == null)
            {
                var sbGo = CreateUIObject("SleepButton", sleepPanelT);
                sleepBtn = sbGo.AddComponent<Button>();
                sbGo.AddComponent<Image>().color = new Color(0.2f, 0.55f, 0.3f, 1f);
                sleepBtnT = sbGo.transform;

                var lGo = CreateUIObject("Text", sleepBtnT);
                var txt = lGo.AddComponent<Text>();
                SetStretchFull(lGo.GetComponent<RectTransform>());
                FormatText(txt, "УСНУТЬ", 15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            }
            else
            {
                sleepBtn = sleepBtnT.GetComponent<Button>();
            }
            RectTransform sbRect = sleepBtnT.GetComponent<RectTransform>();
            sbRect.anchorMin = sbRect.anchorMax = sbRect.pivot = new Vector2(0.5f, 0.5f);
            sbRect.anchoredPosition = new Vector2(-105, -95);
            sbRect.sizeDelta = new Vector2(180, 42);

            // Cancel Button
            Transform cancelBtnT = sleepPanelT.Find("CancelButton");
            Button cancelBtn;
            if (cancelBtnT == null)
            {
                var cbGo = CreateUIObject("CancelButton", sleepPanelT);
                cancelBtn = cbGo.AddComponent<Button>();
                cbGo.AddComponent<Image>().color = new Color(0.45f, 0.2f, 0.2f, 1f);
                cancelBtnT = cbGo.transform;

                var lGo = CreateUIObject("Text", cancelBtnT);
                var txt = lGo.AddComponent<Text>();
                SetStretchFull(lGo.GetComponent<RectTransform>());
                FormatText(txt, "ОТМЕНА", 15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            }
            else
            {
                cancelBtn = cancelBtnT.GetComponent<Button>();
            }
            RectTransform cbBtnRect = cancelBtnT.GetComponent<RectTransform>();
            cbBtnRect.anchorMin = cbBtnRect.anchorMax = cbBtnRect.pivot = new Vector2(0.5f, 0.5f);
            cbBtnRect.anchoredPosition = new Vector2(105, -95);
            cbBtnRect.sizeDelta = new Vector2(180, 42);

            sleepBtn.onClick.RemoveAllListeners();
            sleepBtn.onClick.AddListener(sleepCtrl.ConfirmSleep);
            cancelBtn.onClick.RemoveAllListeners();
            cancelBtn.onClick.AddListener(sleepCtrl.CloseDialog);

            // Wire SleepDialog fields
            SerializedObject sleepSo = new SerializedObject(sleepCtrl);
            sleepSo.FindProperty("dialogPanel").objectReferenceValue = sleepPanelGo;
            sleepSo.FindProperty("hoursSlider").objectReferenceValue = slider;
            sleepSo.FindProperty("hoursLabel").objectReferenceValue = hoursLabelText;
            sleepSo.FindProperty("sleepButton").objectReferenceValue = sleepBtn;
            sleepSo.FindProperty("cancelButton").objectReferenceValue = cancelBtn;
            sleepSo.ApplyModifiedProperties();

            sleepPanelGo.SetActive(false);
        }
        #endregion

        #region PAUSE MENU SETUP
        private static void SetupPauseMenu(GameObject canvasGo)
        {
            Transform pauseT = canvasGo.transform.Find("PauseMenu");
            if (pauseT == null)
            {
                GameObject go = new GameObject("PauseMenu", typeof(RectTransform), typeof(PauseMenu));
                pauseT = go.transform;
                pauseT.SetParent(canvasGo.transform, false);
            }
            SetStretchFull(pauseT.GetComponent<RectTransform>());

            PauseMenu pauseCtrl = pauseT.GetComponent<PauseMenu>();

            Transform pausePanelT = pauseT.Find("PausePanel");
            GameObject pausePanelGo;
            if (pausePanelT == null)
            {
                pausePanelGo = CreateUIObject("PausePanel", pauseT);
                pausePanelT = pausePanelGo.transform;
            }
            else
            {
                pausePanelGo = pausePanelT.gameObject;
            }

            RectTransform ppRect = pausePanelT.GetComponent<RectTransform>();
            ppRect.anchorMin = ppRect.anchorMax = ppRect.pivot = new Vector2(0.5f, 0.5f);
            ppRect.anchoredPosition = Vector2.zero;
            ppRect.sizeDelta = new Vector2(400, 440);

            var ppBg = pausePanelT.GetComponent<Image>();
            if (ppBg == null) ppBg = pausePanelT.gameObject.AddComponent<Image>();
            ppBg.color = new Color(0.07f, 0.09f, 0.11f, 0.98f);

            // Title
            Transform titleT = pausePanelT.Find("Title");
            Text titleText;
            if (titleT == null)
            {
                var go = CreateUIObject("Title", pausePanelT);
                titleText = go.AddComponent<Text>();
                titleT = go.transform;
            }
            else
            {
                titleText = titleT.GetComponent<Text>();
            }
            RectTransform trRect = titleT.GetComponent<RectTransform>();
            trRect.anchorMin = new Vector2(0, 1);
            trRect.anchorMax = new Vector2(1, 1);
            trRect.pivot = new Vector2(0.5f, 1);
            trRect.anchoredPosition = new Vector2(0, -25);
            trRect.sizeDelta = new Vector2(-40, 40);
            FormatText(titleText, "ПАУЗА", 24, FontStyle.Bold, new Color(0.95f, 0.95f, 0.95f, 1f), TextAnchor.MiddleCenter);

            // Buttons: Resume, Save, Settings, Quit
            Button resumeBtn = CreateMenuButton(pausePanelT, "ResumeButton", "ПРОДОЛЖИТЬ ИГРУ", -90, new Color(0.2f, 0.5f, 0.35f, 1f));
            Button saveBtn = CreateMenuButton(pausePanelT, "SaveButton", "СОХРАНИТЬ ПРОГРЕСС", -150, new Color(0.18f, 0.32f, 0.45f, 1f));
            Button settingsBtn = CreateMenuButton(pausePanelT, "SettingsButton", "НАСТРОЙКИ", -210, new Color(0.24f, 0.28f, 0.32f, 1f));
            Button quitBtn = CreateMenuButton(pausePanelT, "QuitButton", "В ГЛАВНОЕ МЕНЮ", -270, new Color(0.55f, 0.2f, 0.2f, 1f));

            resumeBtn.onClick.RemoveAllListeners();
            resumeBtn.onClick.AddListener(pauseCtrl.ResumeGame);

            saveBtn.onClick.RemoveAllListeners();
            saveBtn.onClick.AddListener(pauseCtrl.SaveCurrentGame);

            settingsBtn.onClick.RemoveAllListeners();
            settingsBtn.onClick.AddListener(pauseCtrl.OpenSettings);

            quitBtn.onClick.RemoveAllListeners();
            quitBtn.onClick.AddListener(pauseCtrl.QuitToMainMenu);

            // Wire PauseMenu fields
            SerializedObject pauseSo = new SerializedObject(pauseCtrl);
            pauseSo.FindProperty("pausePanel").objectReferenceValue = pausePanelGo;
            pauseSo.FindProperty("resumeButton").objectReferenceValue = resumeBtn;
            pauseSo.FindProperty("saveButton").objectReferenceValue = saveBtn;
            pauseSo.FindProperty("settingsButton").objectReferenceValue = settingsBtn;
            pauseSo.FindProperty("mainMenuButton").objectReferenceValue = quitBtn;
            pauseSo.ApplyModifiedProperties();

            pausePanelGo.SetActive(false);
        }

        private static Button CreateMenuButton(Transform parent, string name, string label, float yPos, Color color)
        {
            Transform existing = parent.Find(name);
            GameObject btnGo;
            Button btn;
            Text txt;
            if (existing == null)
            {
                btnGo = CreateUIObject(name, parent);
                btn = btnGo.AddComponent<Button>();
                var img = btnGo.AddComponent<Image>();
                img.color = color;
                existing = btnGo.transform;

                var lGo = CreateUIObject("Text", existing);
                txt = lGo.AddComponent<Text>();
                SetStretchFull(lGo.GetComponent<RectTransform>());
            }
            else
            {
                btnGo = existing.gameObject;
                btn = btnGo.GetComponent<Button>();
                txt = existing.Find("Text").GetComponent<Text>();
            }

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0, yPos);
            rt.sizeDelta = new Vector2(300, 44);

            FormatText(txt, label, 15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            return btn;
        }
        #endregion

        #region HELPERS
        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Text CreateOrGetText(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                Text existingText = existing.GetComponent<Text>();
                if (existingText != null) return existingText;
            }

            GameObject go = CreateUIObject(name, parent);
            return go.AddComponent<Text>();
        }

        private static void SetStretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }

        private static void FormatText(Text t, string content, int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            t.text = content;
            t.font = defaultFont;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
        }
        #endregion
    }
}
