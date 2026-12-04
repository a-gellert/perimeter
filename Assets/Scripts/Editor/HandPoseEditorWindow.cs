using System;
using UnityEditor;
using UnityEngine;
using Perimeter.Core;
using Perimeter.Player;

namespace Perimeter.Editor
{
    /// <summary>
    /// Visual authoring and animation-preview tool for the first-person hands.
    ///
    /// Edit Mode: spawns a temporary hidden Player prefab and renders it into
    /// the window, so poses can be tuned without entering Play Mode. Scene View
    /// handles move the grip points, while the palm presets remove the guesswork
    /// from hand roll.
    ///
    /// Play Mode: edits the live player rig. The animation strip at the bottom
    /// previews idle/walk/sprint/swim/recoil using the same procedural motion as
    /// the game.
    /// </summary>
    public class HandPoseEditorWindow : EditorWindow
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string PreviewRootName = "[Hand Pose Preview]";
        private const string SlotPrefKey = "Perimeter.HandPoseEditor.Slot";

        private static readonly string[] SlotNames =
        {
            "Топор", "Винтовка", "Лук", "Арбалет", "Удочка"
        };

        private static readonly string[] MotionNames =
        {
            "Покой", "Ходьба", "Бег", "Плавание", "Отдача"
        };

        private static readonly string[] PalmPresets =
        {
            "К себе", "От себя", "Влево", "Вправо", "Вверх", "Вниз"
        };

        private FirstPersonHands hands;
        private FirstPersonHands previewHands;
        private GameObject previewRoot;
        private Camera previewCamera;
        private RenderTexture previewTexture;
        private Light previewKeyLight;
        private Light previewFillLight;
        private Light previewRimLight;

        private int slot;
        private int palmPreset;
        private bool showSceneHandles;
        private bool showAxes = true;
        private bool showAnimationPreview = true;
        private bool showModelSettings;
        private bool showFeelSettings;
        private bool showTools = true;
        private bool previewPlaying;
        private int motionIndex;
        private float previewTime;
        private double lastPreviewUpdate;
        private bool previewDirty = true;
        private Vector2 scroll;
        private string status;

        // Preview camera orbit.
        private Vector3 previewFocus;
        private float previewYaw = 26f;
        private float previewPitch = 12f;
        private float previewDistance = 0.95f;
        private bool draggingPreview;
        private Vector2 lastMousePosition;

        // Weapon action preview.
        private WeaponAction previewAction = WeaponAction.RifleShot;
        private bool actionPreviewActive;
        private float actionPreviewTime;
        private Vector3 weaponRestPosition;
        private Quaternion weaponRestRotation;
        private Transform previewWeapon;

        [MenuItem("Perimeter/Hand Pose Editor", false, 30)]
        public static void Open()
        {
            Open(null);
        }

        [MenuItem("Perimeter/First Person Animation Studio", false, 31)]
        public static void OpenStudio()
        {
            Open(null);
        }

        public static void Open(FirstPersonHands target)
        {
            HandPoseEditorWindow window = GetWindow<HandPoseEditorWindow>("Animation Studio");
            window.minSize = new Vector2(420f, 620f);
            if (target != null) window.hands = target;
            else if (window.hands == null) window.hands = FindFirstObjectByType<FirstPersonHands>();
            window.Show();
            window.Focus();
            window.Repaint();
        }

        private void OnEnable()
        {
            slot = Mathf.Clamp(EditorPrefs.GetInt(SlotPrefKey, 0), 0, PlayerWeaponManager.SlotCount - 1);
            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.playModeStateChanged += HandlePlayModeChanged;
            Undo.undoRedoPerformed += HandleUndoRedo;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            EditorApplication.playModeStateChanged -= HandlePlayModeChanged;
            Undo.undoRedoPerformed -= HandleUndoRedo;
            StopAnimationPreview();
            DestroyPreview();
        }

        private void OnDestroy()
        {
            StopAnimationPreview();
            DestroyPreview();
            ReleaseTexture();
        }

        private void HandlePlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode ||
                change == PlayModeStateChange.EnteredPlayMode ||
                change == PlayModeStateChange.EnteredEditMode)
            {
                StopAnimationPreview();
                DestroyPreview();
                hands = null;
            }

            Repaint();
        }

        private void HandleUndoRedo()
        {
            if (hands != null)
            {
                hands.RefreshGripTargets();
                MarkPreviewDirty();
            }
        }

        private void Update()
        {
            if (!previewPlaying || previewHands == null || Application.isPlaying)
            {
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - lastPreviewUpdate), 0.0005f, 0.05f);
            lastPreviewUpdate = now;
            previewTime += dt;

            UpdateActionPreview(dt);
            previewHands.ApplyPreviewMotion(GetPreviewMotion(), previewTime, dt);
            previewDirty = true;
            Repaint();
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUILayout.LabelField("ПЕРВЫЙ ЛИЦЕВОЙ РИГ", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Позы задаются в локальном пространстве HandSlot. В Edit Mode открывается " +
                "временный скрытый Player, поэтому руки видно прямо в окне и в Scene View. " +
                "Сохранение записывает позы и настройки модели в Player.prefab.",
                MessageType.Info);

            if (Application.isPlaying)
            {
                DrawLiveModeHeader();
            }
            else
            {
                DrawEditorModeHeader();
            }

            if (hands == null)
            {
                EditorGUILayout.EndScrollView();
                return;
            }

            if (!hands.PosesInitialized)
            {
                hands.EnsureDefaultPoses();
                MarkPreviewDirty();
            }

            if (showAnimationPreview && !Application.isPlaying)
            {
                DrawPreviewViewport();
                DrawAnimationControls();
            }

            DrawSlotToolbar();
            DrawPoseEditor();
            DrawHandTools();
            DrawHandModelSettings();
            DrawFeelSettings();
            DrawValidation();
            DrawSaveLoad();
            DrawSceneHandleToggle();

            if (!string.IsNullOrEmpty(status))
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox(status, MessageType.None);
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawLiveModeHeader()
        {
            if (hands == null)
            {
                hands = FindFirstObjectByType<FirstPersonHands>();
            }

            hands = (FirstPersonHands)EditorGUILayout.ObjectField(
                "Hands Rig", hands, typeof(FirstPersonHands), true);

            if (hands == null)
            {
                if (GUILayout.Button("Найти Player в сцене"))
                {
                    hands = FindFirstObjectByType<FirstPersonHands>();
                }

                EditorGUILayout.HelpBox(
                    "Войдите в Play Mode и нажмите «Найти Player в сцене». " +
                    "Окно редактирует живой риг в реальном времени.",
                    MessageType.Warning);
            }

            EditorGUILayout.HelpBox(
                "3D-preview доступен в Edit Mode. В Play Mode используйте живой вид из камеры.",
                MessageType.None);
        }

        private void DrawEditorModeHeader()
        {
            EnsureEditorPreview();
            if (previewRoot == null || previewHands == null)
            {
                EditorGUILayout.HelpBox(
                    "Не удалось создать preview. Проверьте, что Assets/Prefabs/Player.prefab существует.",
                    MessageType.Error);
                hands = null;
                return;
            }

            hands = previewHands;
            EditorGUILayout.LabelField("Preview", PreviewRootName + " (не сохраняется в сцену)");

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Пересоздать preview"))
                {
                    StopAnimationPreview();
                    DestroyPreview();
                    EnsureEditorPreview();
                    Repaint();
                }

                if (GUILayout.Button("Приблизить"))
                {
                    FramePreview();
                    MarkPreviewDirty();
                }

                if (GUILayout.Button("Камера 3/4"))
                {
                    previewYaw = 26f;
                    previewPitch = 12f;
                    FramePreview();
                    MarkPreviewDirty();
                }

                if (GUILayout.Button("Спереди"))
                {
                    previewYaw = 0f;
                    previewPitch = 4f;
                    FramePreview();
                    MarkPreviewDirty();
                }

                if (GUILayout.Button("Вид игрока"))
                {
                    previewYaw = 0f;
                    previewPitch = 0f;
                    FramePreview();
                    MarkPreviewDirty();
                }
            }
        }

        private void DrawPreviewViewport()
        {
            float height = Mathf.Clamp(position.width * 0.72f, 260f, 460f);
            Rect rect = GUILayoutUtility.GetRect(0f, height, GUILayout.ExpandWidth(true));
            rect = new Rect(rect.x + 2f, rect.y, rect.width - 4f, rect.height);

            EnsurePreviewCamera();
            if (previewTexture == null)
            {
                previewTexture = new RenderTexture(720, 540, 24, RenderTextureFormat.ARGB32)
                {
                    name = "HandPosePreview",
                    antiAliasing = 4,
                    hideFlags = HideFlags.HideAndDontSave
                };
                previewDirty = true;
            }

            HandlePreviewInput(rect);

            if (previewDirty)
            {
                RenderPreview();
            }

            GUI.Box(rect, GUIContent.none);
            if (previewTexture != null)
            {
                GUI.DrawTexture(rect, previewTexture, ScaleMode.ScaleAndCrop);
            }

            Handles.BeginGUI();
            GUI.Label(new Rect(rect.x + 10f, rect.y + 8f, 240f, 20f),
                "ЛКМ — вращать · колесо — масштаб", EditorStyles.miniLabel);
            Handles.EndGUI();
        }

        private void HandlePreviewInput(Rect rect)
        {
            Event current = Event.current;
            if (!rect.Contains(current.mousePosition))
            {
                if (current.type == EventType.MouseUp) draggingPreview = false;
                return;
            }

            if (current.type == EventType.MouseDown && current.button == 0)
            {
                draggingPreview = true;
                lastMousePosition = current.mousePosition;
                current.Use();
            }
            else if (current.type == EventType.MouseDrag && draggingPreview)
            {
                Vector2 delta = current.mousePosition - lastMousePosition;
                lastMousePosition = current.mousePosition;

                if (current.button == 0)
                {
                    previewYaw += delta.x * 0.45f;
                    previewPitch = Mathf.Clamp(previewPitch - delta.y * 0.35f, -75f, 75f);
                }
                else if (current.button == 2 || current.button == 1)
                {
                    if (previewCamera != null)
                    {
                        Vector3 right = previewCamera.transform.right;
                        Vector3 up = previewCamera.transform.up;
                        previewFocus += (-right * delta.x - up * delta.y) * previewDistance * 0.0012f;
                    }
                }

                MarkPreviewDirty();
                current.Use();
            }
            else if (current.type == EventType.MouseUp)
            {
                draggingPreview = false;
                current.Use();
            }
            else if (current.type == EventType.ScrollWheel)
            {
                previewDistance = Mathf.Clamp(previewDistance * (1f + current.delta.y * 0.07f), 0.22f, 4f);
                MarkPreviewDirty();
                current.Use();
            }
        }

        private void DrawAnimationControls()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool wasPlaying = previewPlaying;
                previewPlaying = GUILayout.Toggle(previewPlaying, "▶ Тест анимации", GUI.skin.button, GUILayout.Height(24f));
                if (!wasPlaying && previewPlaying)
                {
                    StartAnimationPreview();
                }
                else if (wasPlaying && !previewPlaying)
                {
                    StopAnimationPreview();
                }

                int newMotion = GUILayout.Toolbar(motionIndex, MotionNames, GUILayout.Height(24f));
                if (newMotion != motionIndex)
                {
                    motionIndex = newMotion;
                    previewTime = 0f;
                    MarkPreviewDirty();
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(slot != PlayerWeaponManager.SlotAxe))
                {
                    if (GUILayout.Button("Удар топором"))
                    {
                        PlayActionPreview(WeaponAction.AxeStrike);
                    }
                }

                using (new EditorGUI.DisabledScope(slot != PlayerWeaponManager.SlotRifle &&
                                                    slot != PlayerWeaponManager.SlotCrossbow))
                {
                    if (GUILayout.Button("Выстрел"))
                    {
                        PlayActionPreview(slot == PlayerWeaponManager.SlotCrossbow
                            ? WeaponAction.CrossbowFire
                            : WeaponAction.RifleShot);
                    }
                }

                using (new EditorGUI.DisabledScope(slot != PlayerWeaponManager.SlotBow))
                {
                    if (GUILayout.Button("Натянуть лук"))
                    {
                        PlayActionPreview(WeaponAction.BowRelease);
                    }
                }

                using (new EditorGUI.DisabledScope(slot != PlayerWeaponManager.SlotFishingRod))
                {
                    if (GUILayout.Button("Заброс"))
                    {
                        PlayActionPreview(WeaponAction.FishingCast);
                    }
                }

                if (GUILayout.Button("Остановить"))
                {
                    StopAnimationPreview();
                }
            }

            if (!previewPlaying && previewHands != null)
            {
                EditorGUILayout.HelpBox(
                    "Включите «Тест анимации», чтобы увидеть дыхание, покачивание при ходьбе, " +
                    "бег, плавание и отдачу. Движения не сохраняются в позы.",
                    MessageType.None);
            }
        }

        private void DrawSlotToolbar()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Оружие", EditorStyles.boldLabel);
            int newSlot = GUILayout.Toolbar(slot, SlotNames, GUILayout.Height(26f));
            if (newSlot != slot)
            {
                slot = newSlot;
                EditorPrefs.SetInt(SlotPrefKey, slot);
                StopAnimationPreview();
                if (!Application.isPlaying)
                {
                    hands.SelectWeaponPreview(slot);
                    FramePreview();
                    CachePreviewWeapon();
                }
                SceneView.RepaintAll();
                MarkPreviewDirty();
            }
        }

        private void DrawPoseEditor()
        {
            FirstPersonHands.WeaponHandPose pose = hands.GetPose(slot);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Правая рука", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            pose.rightPosition = EditorGUILayout.Vector3Field("Позиция", pose.rightPosition);
            pose.rightRotation = EditorGUILayout.Vector3Field("Поворот (Euler)", pose.rightRotation);
            pose.rightRoll = EditorGUILayout.Slider("Докрутка вокруг рукояти", pose.rightRoll, -180f, 180f);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Левая рука", EditorStyles.boldLabel);
            pose.leftPosition = EditorGUILayout.Vector3Field("Позиция", pose.leftPosition);
            pose.leftRotation = EditorGUILayout.Vector3Field("Поворот (Euler)", pose.leftRotation);
            pose.leftRoll = EditorGUILayout.Slider("Докрутка вокруг рукояти", pose.leftRoll, -180f, 180f);

            if (EditorGUI.EndChangeCheck())
            {
                bool wasPlaying = previewPlaying;
                if (wasPlaying) StopAnimationPreview();
                Undo.RecordObject(hands, "Edit Hand Pose");
                hands.SetPose(slot, pose);
                EditorUtility.SetDirty(hands);
                if (wasPlaying) StartAnimationPreview();
                SceneView.RepaintAll();
                MarkPreviewDirty();
            }
        }

        private void DrawHandTools()
        {
            showTools = EditorGUILayout.Foldout(showTools, "Выравнивание кистей", true);
            if (!showTools) return;

            EditorGUILayout.HelpBox(
                "Пресеты докручивают кисть вокруг оси рукояти. «Ладонь к себе» — " +
                "ладонь смотрит на игрока, «От себя» — на оружие/цель.",
                MessageType.None);

            palmPreset = EditorGUILayout.Popup("Направление ладони", palmPreset, PalmPresets);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Правая: выровнять"))
                {
                    AlignHandPalm(true);
                }

                if (GUILayout.Button("Левая: выровнять"))
                {
                    AlignHandPalm(false);
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Правая: +180°"))
                {
                    ApplyRoll(true, 180f);
                }

                if (GUILayout.Button("Левая: +180°"))
                {
                    ApplyRoll(false, 180f);
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Ладонь левой как у правой"))
                {
                    MatchLeftPalmToRight();
                }

                if (GUILayout.Button("Сбросить докрутку"))
                {
                    ResetCurrentPose();
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Скопировать позу"))
                {
                    copiedPose = hands.GetPose(slot);
                    copiedPoseValid = true;
                    status = "Поза скопирована.";
                }

                using (new EditorGUI.DisabledScope(!copiedPoseValid))
                {
                    if (GUILayout.Button("Вставить позу"))
                    {
                        Undo.RecordObject(hands, "Paste Hand Pose");
                        hands.SetPose(slot, copiedPose);
                        EditorUtility.SetDirty(hands);
                        status = "Поза вставлена.";
                        MarkPreviewDirty();
                        SceneView.RepaintAll();
                    }
                }
            }
        }

        private FirstPersonHands.WeaponHandPose copiedPose;
        private bool copiedPoseValid;

        private void AlignHandPalm(bool right)
        {
            Vector3 direction = GetPalmDirection();
            if (direction.sqrMagnitude < 0.001f) return;

            StopAnimationPreview();
            Undo.RecordObject(hands, "Align Hand Palm");
            hands.AlignPalmToDirection(slot, right, direction);
            EditorUtility.SetDirty(hands);
            status = (right ? "Правая" : "Левая") + " кисть выровнена по ладони.";
            MarkPreviewDirty();
            SceneView.RepaintAll();
        }

        private void ApplyRoll(bool right, float degrees)
        {
            StopAnimationPreview();
            Undo.RecordObject(hands, "Rotate Hand");
            hands.RotateHandRoll(slot, right, degrees);
            EditorUtility.SetDirty(hands);
            status = (right ? "Правая" : "Левая") + " кисть повёрнута на " + degrees + "°.";
            MarkPreviewDirty();
            SceneView.RepaintAll();
        }

        private void MatchLeftPalmToRight()
        {
            hands.GetHandAxesWorld(slot, true, out Vector3 rightPalm, out _, out _, out _);
            StopAnimationPreview();
            Undo.RecordObject(hands, "Match Left Palm");
            hands.AlignPalmToDirection(slot, false, rightPalm);
            EditorUtility.SetDirty(hands);
            status = "Ладони обеих кистей направлены одинаково.";
            MarkPreviewDirty();
            SceneView.RepaintAll();
        }

        private void ResetCurrentPose()
        {
            FirstPersonHands.WeaponHandPose pose = hands.GetPose(slot);
            pose.rightRoll = slot == PlayerWeaponManager.SlotAxe ? -90f
                : slot == PlayerWeaponManager.SlotBow ? 180f
                : 0f;
            pose.leftRoll = slot == PlayerWeaponManager.SlotAxe ? -90f
                : slot == PlayerWeaponManager.SlotRifle ? 180f
                : 0f;

            Undo.RecordObject(hands, "Reset Hand Roll");
            hands.SetPose(slot, pose);
            EditorUtility.SetDirty(hands);
            status = "Докрутка кистей сброшена к значению по умолчанию.";
            MarkPreviewDirty();
            SceneView.RepaintAll();
        }

        private Vector3 GetPalmDirection()
        {
            Transform slotTransform = hands.HandSlot;
            if (slotTransform == null) return Vector3.zero;

            switch (palmPreset)
            {
                case 0: return -slotTransform.forward;
                case 1: return slotTransform.forward;
                case 2: return -slotTransform.right;
                case 3: return slotTransform.right;
                case 4: return slotTransform.up;
                case 5: return -slotTransform.up;
                default: return slotTransform.forward;
            }
        }

        private void DrawHandModelSettings()
        {
            showModelSettings = EditorGUILayout.Foldout(showModelSettings, "Модель руки", true);
            if (!showModelSettings) return;

            SerializedObject modelSettings = new SerializedObject(hands);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(modelSettings.FindProperty("handMeshEuler"),
                new GUIContent("Базовый разворот меша"));
            EditorGUILayout.PropertyField(modelSettings.FindProperty("useProceduralFist"),
                new GUIContent("Процедурный кулак"));
            EditorGUILayout.PropertyField(modelSettings.FindProperty("mirrorRightHandForBoth"),
                new GUIContent("Правая кисть для обеих рук"));
            EditorGUILayout.PropertyField(modelSettings.FindProperty("handGripLocal"),
                new GUIContent("Точка хвата"));
            EditorGUILayout.PropertyField(modelSettings.FindProperty("handVisualScale"),
                new GUIContent("Масштаб"));
            EditorGUILayout.PropertyField(modelSettings.FindProperty("rightHandRoll"),
                new GUIContent("Базовый поворот правой"));
            EditorGUILayout.PropertyField(modelSettings.FindProperty("leftHandRoll"),
                new GUIContent("Базовый поворот левой"));
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(modelSettings.FindProperty("elbowOut"),
                new GUIContent("Локти: наружу"));
            EditorGUILayout.PropertyField(modelSettings.FindProperty("elbowDown"),
                new GUIContent("Локти: вниз"));

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Сжатие кисти", EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(modelSettings.FindProperty("curlHandsIntoFists"),
                new GUIContent("Сжимать пальцы в кулак"));
            EditorGUILayout.PropertyField(modelSettings.FindProperty("fingerCurlAngle"),
                new GUIContent("Угол закручивания пальцев"));
            EditorGUILayout.PropertyField(modelSettings.FindProperty("curlThumbs"),
                new GUIContent("Закручивать большой палец"));
            EditorGUILayout.PropertyField(modelSettings.FindProperty("thumbCurlAngle"),
                new GUIContent("Угол большого пальца"));

            if (EditorGUI.EndChangeCheck())
            {
                modelSettings.ApplyModifiedPropertiesWithoutUndo();
                hands.ApplyHandModelSettings();
                EditorUtility.SetDirty(hands);
                MarkPreviewDirty();
                SceneView.RepaintAll();
            }

            EditorGUILayout.HelpBox(
                "Базовый разворот и точка хвата применяются до позы. Если модель руки " +
                "заменена, сначала подберите их, затем выравнивайте ладонь пресетами.",
                MessageType.None);
        }

        private void DrawFeelSettings()
        {
            showFeelSettings = EditorGUILayout.Foldout(showFeelSettings, "Ощущение анимации", true);
            if (!showFeelSettings) return;

            SerializedObject feel = new SerializedObject(hands);
            EditorGUI.BeginChangeCheck();

            EditorGUILayout.LabelField("Следование и покачивание", EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(feel.FindProperty("handFollowSharpness"),
                new GUIContent("Скорость следования"));
            EditorGUILayout.PropertyField(feel.FindProperty("lookSwayGain"),
                new GUIContent("Инерция обзора"));
            EditorGUILayout.PropertyField(feel.FindProperty("lookSwayLimit"),
                new GUIContent("Предел инерции"));
            EditorGUILayout.PropertyField(feel.FindProperty("breathAmount"),
                new GUIContent("Дыхание"));
            EditorGUILayout.PropertyField(feel.FindProperty("breathSpeed"),
                new GUIContent("Скорость дыхания"));
            EditorGUILayout.PropertyField(feel.FindProperty("walkHandRoll"),
                new GUIContent("Покачивание кисти (ходьба)"));
            EditorGUILayout.PropertyField(feel.FindProperty("sprintHandRoll"),
                new GUIContent("Покачивание кисти (бег)"));

            EditorGUILayout.LabelField("Отклик на действия", EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(feel.FindProperty("actionKickScale"),
                new GUIContent("Сила отдачи"));
            EditorGUILayout.PropertyField(feel.FindProperty("actionSpringStiffness"),
                new GUIContent("Жёсткость отдачи"));
            EditorGUILayout.PropertyField(feel.FindProperty("actionSpringDamping"),
                new GUIContent("Затухание отдачи"));
            EditorGUILayout.PropertyField(feel.FindProperty("equipDip"),
                new GUIContent("Просадка при смене оружия"));
            EditorGUILayout.PropertyField(feel.FindProperty("equipSpeed"),
                new GUIContent("Скорость смены оружия"));

            if (EditorGUI.EndChangeCheck())
            {
                feel.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(hands);
                MarkPreviewDirty();
            }
        }

        private void DrawValidation()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Проверка хвата", EditorStyles.boldLabel);

            hands.GetHandAxesWorld(slot, true, out Vector3 palmRight, out Vector3 fingersRight,
                out Vector3 gripAxisRight, out _);
            hands.GetHandAxesWorld(slot, false, out Vector3 palmLeft, out Vector3 fingersLeft,
                out Vector3 gripAxisLeft, out _);

            float fingerDot = Vector3.Dot(fingersRight, fingersLeft);

            DrawAxisRow("Правая", palmRight, fingersRight, gripAxisRight, "ось рукояти");
            DrawAxisRow("Левая", palmLeft, fingersLeft, gripAxisLeft, "ось рукояти");

            if (slot != PlayerWeaponManager.SlotRifle && slot != PlayerWeaponManager.SlotBow &&
                fingerDot < -0.35f)
            {
                EditorGUILayout.HelpBox(
                    "Кисти развёрнуты навстречу друг другу. Для двуручного хвата нажмите " +
                    "«Ладонь левой как у правой» или «Левая: +180°».",
                    MessageType.Warning);

                if (GUILayout.Button("Исправить хват автоматически"))
                {
                    MatchLeftPalmToRight();
                }
            }
        }

        private static void DrawAxisRow(string label, Vector3 palm, Vector3 fingers, Vector3 gripAxis,
            string state)
        {
            EditorGUILayout.LabelField(label,
                string.Format("ладонь {0}  пальцы {1}  ось {2}  · {3}",
                    FormatDirection(palm), FormatDirection(fingers), FormatDirection(gripAxis), state),
                EditorStyles.miniLabel);
        }

        private static string FormatDirection(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.001f) return "—";
            direction.Normalize();
            string x = direction.x > 0.45f ? "→" : direction.x < -0.45f ? "←" : "";
            string y = direction.y > 0.45f ? "↑" : direction.y < -0.45f ? "↓" : "";
            string z = direction.z > 0.45f ? "от" : direction.z < -0.45f ? "к" : "";
            return x + y + z;
        }

        private void DrawSaveLoad()
        {
            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Сбросить все позы"))
                {
                    Undo.RecordObject(hands, "Reset Hand Poses");
                    hands.ResetPosesToDefaults();
                    EditorUtility.SetDirty(hands);
                    status = "Позы сброшены к значениям по умолчанию.";
                    MarkPreviewDirty();
                    SceneView.RepaintAll();
                }

                if (GUILayout.Button("Загрузить из prefab"))
                {
                    LoadFromPrefab();
                }

                if (GUILayout.Button("Сохранить в Player.prefab"))
                {
                    SaveToPrefab();
                }
            }

            if (GUILayout.Button("Открыть Player.prefab для тонкой правки"))
            {
                GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
                if (playerPrefab != null)
                {
                    AssetDatabase.OpenAsset(playerPrefab);
                }
            }
        }

        private void DrawSceneHandleToggle()
        {
            EditorGUILayout.Space();
            showSceneHandles = EditorGUILayout.Toggle("Маркеры в Scene View", showSceneHandles);
            showAxes = EditorGUILayout.Toggle("Показывать оси кистей", showAxes);
            if (!showSceneHandles)
            {
                EditorGUILayout.HelpBox(
                    "Маркеры выключены, чтобы не закрывать руки. Включите их для перетаскивания " +
                    "позиции и поворота прямо в Scene View.",
                    MessageType.None);
            }
        }

        #region Preview lifecycle

        private void EnsureEditorPreview()
        {
            if (Application.isPlaying || previewRoot != null) return;

            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (playerPrefab == null) return;

            previewRoot = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            previewRoot.name = PreviewRootName;
            previewRoot.transform.position = new Vector3(0f, -2000f, 0f);
            previewRoot.transform.rotation = Quaternion.identity;

            previewHands = previewRoot.GetComponentInChildren<FirstPersonHands>(true);
            if (previewHands == null)
            {
                DestroyPreview();
                return;
            }

            previewHands.Initialize();
            previewHands.SelectWeaponPreview(slot);
            SetPreviewHideFlags(previewRoot);
            DisablePreviewSceneComponents(previewRoot);
            hands = previewHands;

            EnsurePreviewCamera();
            CachePreviewWeapon();
            FramePreview();
            Selection.activeGameObject = null;
            MarkPreviewDirty();
        }

        private void EnsurePreviewCamera()
        {
            if (previewRoot == null) return;
            if (previewCamera != null && previewCamera.gameObject != null) return;

            GameObject cameraGo = new GameObject("HandPosePreviewCamera");
            cameraGo.transform.SetParent(previewRoot.transform, false);
            cameraGo.hideFlags = HideFlags.HideAndDontSave;
            previewCamera = cameraGo.AddComponent<Camera>();
            previewCamera.enabled = false;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(0.075f, 0.09f, 0.10f, 1f);
            previewCamera.fieldOfView = 52f;
            previewCamera.nearClipPlane = 0.01f;
            previewCamera.farClipPlane = 15f;
            previewCamera.allowHDR = true;
            previewCamera.allowMSAA = true;

            previewKeyLight = CreatePreviewLight("KeyLight", new Vector3(32f, -38f, 0f),
                new Color(1f, 0.95f, 0.86f), 2.4f);
            previewFillLight = CreatePreviewLight("FillLight", new Vector3(-18f, 145f, 0f),
                new Color(0.62f, 0.78f, 1f), 1.0f);
            previewRimLight = CreatePreviewLight("RimLight", new Vector3(70f, 15f, 0f),
                new Color(1f, 0.86f, 0.62f), 1.2f);
        }

        private Light CreatePreviewLight(string name, Vector3 euler, Color color, float intensity)
        {
            GameObject lightGo = new GameObject(name);
            lightGo.transform.SetParent(previewRoot.transform, false);
            lightGo.transform.rotation = Quaternion.Euler(euler);
            lightGo.hideFlags = HideFlags.HideAndDontSave;

            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        private void SetPreviewHideFlags(GameObject root)
        {
            if (root == null) return;
            HideFlags flags = HideFlags.DontSave | HideFlags.HideInHierarchy;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.hideFlags = flags;
            }
        }

        private static void DisablePreviewSceneComponents(GameObject root)
        {
            if (root == null) return;

            foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
            {
                camera.enabled = false;
            }

            foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true))
            {
                listener.enabled = false;
            }
        }

        private void CachePreviewWeapon()
        {
            if (previewHands == null)
            {
                previewWeapon = null;
                return;
            }

            previewWeapon = GetWeaponTransform(previewHands, slot);
            if (previewWeapon != null)
            {
                weaponRestPosition = previewWeapon.localPosition;
                weaponRestRotation = previewWeapon.localRotation;
            }
        }

        private static Transform GetWeaponTransform(FirstPersonHands rig, int targetSlot)
        {
            PlayerWeaponManager manager = rig != null
                ? rig.transform.root.GetComponentInChildren<PlayerWeaponManager>(true)
                : null;
            if (manager == null) return null;

            switch (targetSlot)
            {
                case PlayerWeaponManager.SlotAxe: return manager.Axe != null ? manager.Axe.transform : null;
                case PlayerWeaponManager.SlotRifle: return manager.Rifle != null ? manager.Rifle.transform : null;
                case PlayerWeaponManager.SlotBow: return manager.Bow != null ? manager.Bow.transform : null;
                case PlayerWeaponManager.SlotCrossbow: return manager.Crossbow != null ? manager.Crossbow.transform : null;
                case PlayerWeaponManager.SlotFishingRod: return manager.FishingRod != null ? manager.FishingRod.transform : null;
                default: return null;
            }
        }

        private void FramePreview()
        {
            if (previewHands == null) return;

            Bounds bounds = new Bounds(previewHands.transform.position, Vector3.one * 0.1f);
            bool hasBounds = false;

            Transform[] handPivots =
            {
                previewHands.transform.Find("RightArm_Hand"),
                previewHands.transform.Find("LeftArm_Hand")
            };

            for (int i = 0; i < handPivots.Length; i++)
            {
                Transform handPivot = handPivots[i];
                if (handPivot == null) continue;

                foreach (Renderer renderer in handPivot.GetComponentsInChildren<Renderer>(true))
                {
                    if (!hasBounds)
                    {
                        bounds = renderer.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(renderer.bounds);
                    }
                }
            }

            if (!hasBounds)
            {
                foreach (Renderer renderer in previewHands.GetComponentsInChildren<Renderer>(true))
                {
                    if (!hasBounds)
                    {
                        bounds = renderer.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(renderer.bounds);
                    }
                }
            }

            if (!hasBounds) return;

            Vector3 gripCenter = (previewHands.GetGripPointWorld(slot, true) +
                                  previewHands.GetGripPointWorld(slot, false)) * 0.5f;
            previewFocus = Vector3.Lerp(bounds.center, gripCenter, 0.35f);
            float radius = Mathf.Max(0.10f, bounds.extents.magnitude);
            previewDistance = Mathf.Clamp(radius * 2.5f, 0.26f, 1.4f);
            MarkPreviewDirty();
        }

        private void RenderPreview()
        {
            if (previewCamera == null || previewTexture == null || previewHands == null)
            {
                return;
            }

            Quaternion rotation = Quaternion.Euler(previewPitch, previewYaw, 0f);
            Vector3 direction = rotation * Vector3.forward;
            previewCamera.transform.position = previewFocus - direction * previewDistance;
            previewCamera.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

            previewCamera.aspect = (float)previewTexture.width / previewTexture.height;
            SetPreviewLights(true);
            previewCamera.targetTexture = previewTexture;
            previewCamera.Render();
            previewCamera.targetTexture = null;
            SetPreviewLights(false);
            previewDirty = false;
        }

        private void SetPreviewLights(bool enabled)
        {
            if (previewKeyLight != null) previewKeyLight.enabled = enabled;
            if (previewFillLight != null) previewFillLight.enabled = enabled;
            if (previewRimLight != null) previewRimLight.enabled = enabled;
        }

        private void MarkPreviewDirty()
        {
            previewDirty = true;
            Repaint();
        }

        private void ReleaseTexture()
        {
            if (previewTexture == null) return;
            previewTexture.Release();
            UnityEngine.Object.DestroyImmediate(previewTexture);
            previewTexture = null;
        }

        private void DestroyPreview()
        {
            ReleaseTexture();
            if (previewRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(previewRoot);
            }

            previewRoot = null;
            previewHands = null;
            previewCamera = null;
            previewKeyLight = null;
            previewFillLight = null;
            previewRimLight = null;
            previewWeapon = null;
            if (!Application.isPlaying) hands = null;
        }

        #endregion

        #region Animation preview

        private FirstPersonHands.MotionPreview GetPreviewMotion()
        {
            switch (motionIndex)
            {
                case 1: return FirstPersonHands.MotionPreview.Walk;
                case 2: return FirstPersonHands.MotionPreview.Sprint;
                case 3: return FirstPersonHands.MotionPreview.Swim;
                case 4: return FirstPersonHands.MotionPreview.Impact;
                default: return FirstPersonHands.MotionPreview.Idle;
            }
        }

        private void StartAnimationPreview()
        {
            if (previewHands == null) return;
            previewPlaying = true;
            lastPreviewUpdate = EditorApplication.timeSinceStartup;
            if (previewTime <= 0f) previewTime = 0f;
            MarkPreviewDirty();
        }

        private void StopAnimationPreview()
        {
            previewPlaying = false;
            lastPreviewUpdate = 0.0;
            actionPreviewActive = false;
            RestorePreviewWeapon();
            if (previewHands != null)
            {
                previewHands.StopPreviewMotion();
            }

            MarkPreviewDirty();
        }

        private void PlayActionPreview(WeaponAction action)
        {
            if (previewHands == null) return;

            previewAction = action;
            actionPreviewActive = true;
            actionPreviewTime = 0f;
            CachePreviewWeapon();

            if (!previewPlaying)
            {
                previewPlaying = true;
                lastPreviewUpdate = EditorApplication.timeSinceStartup;
            }

            previewHands.PreviewImpact(action, 1f);
            MarkPreviewDirty();
        }

        private void UpdateActionPreview(float deltaTime)
        {
            if (!actionPreviewActive || previewWeapon == null) return;

            actionPreviewTime += deltaTime;
            float t = actionPreviewTime;

            Vector3 positionOffset = Vector3.zero;
            Vector3 eulerOffset = Vector3.zero;
            float duration;

            switch (previewAction)
            {
                case WeaponAction.AxeStrike:
                case WeaponAction.AxeWindup:
                    duration = 0.62f;
                    if (t < 0.14f)
                    {
                        float k = Mathf.SmoothStep(0f, 1f, t / 0.14f);
                        positionOffset = new Vector3(0.24f, 0.04f, -0.16f) * k;
                        eulerOffset = new Vector3(6f, -62f, -30f) * k;
                    }
                    else if (t < 0.30f)
                    {
                        float k = Mathf.InverseLerp(0.14f, 0.30f, t);
                        k = k * k;
                        positionOffset = Vector3.Lerp(new Vector3(0.24f, 0.04f, -0.16f),
                            new Vector3(-0.22f, -0.14f, 0.24f), k);
                        eulerOffset = Vector3.Lerp(new Vector3(6f, -62f, -30f),
                            new Vector3(26f, 64f, 34f), k);
                    }
                    else
                    {
                        float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, duration, t));
                        positionOffset = Vector3.Lerp(new Vector3(-0.22f, -0.14f, 0.24f), Vector3.zero, k);
                        eulerOffset = Vector3.Lerp(new Vector3(26f, 64f, 34f), Vector3.zero, k);
                    }
                    break;

                case WeaponAction.BowDraw:
                case WeaponAction.BowRelease:
                    duration = 0.72f;
                    float draw = t < 0.45f ? Mathf.SmoothStep(0f, 1f, t / 0.45f)
                                           : Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.45f, duration, t));
                    positionOffset = new Vector3(-0.08f, 0.02f, -0.06f) * draw;
                    eulerOffset = new Vector3(-1f, 12f, -4f) * draw;
                    break;

                case WeaponAction.CrossbowFire:
                    duration = 0.34f;
                    float kick = t < 0.06f ? t / 0.06f : Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.06f, duration, t));
                    positionOffset = new Vector3(0f, 0.035f, -0.11f) * kick;
                    eulerOffset = new Vector3(-14f, 2f, 0f) * kick;
                    break;

                case WeaponAction.CrossbowReload:
                    duration = 1.2f;
                    float reload = Mathf.Sin(Mathf.Clamp01(t / duration) * Mathf.PI);
                    positionOffset = new Vector3(0.02f, -0.13f, -0.10f) * reload;
                    eulerOffset = new Vector3(-25f, -12f, 10f) * reload;
                    break;

                case WeaponAction.FishingCast:
                    duration = 0.58f;
                    float cast = Mathf.Sin(Mathf.Clamp01(t / duration) * Mathf.PI);
                    positionOffset = new Vector3(0f, 0.03f, 0.15f) * cast;
                    eulerOffset = new Vector3(22f, -8f, 4f) * cast;
                    break;

                default:
                    duration = 0.42f;
                    float recoil = t < 0.06f
                        ? Mathf.SmoothStep(0f, 1f, t / 0.06f)
                        : Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.06f, duration, t));
                    positionOffset = new Vector3(0f, 0.02f, -0.12f) * recoil;
                    eulerOffset = new Vector3(-12f, 0f, 0f) * recoil;
                    break;
            }

            previewWeapon.localPosition = weaponRestPosition + positionOffset;
            previewWeapon.localRotation = weaponRestRotation * Quaternion.Euler(eulerOffset);

            if (t >= duration)
            {
                actionPreviewActive = false;
                RestorePreviewWeapon();
            }
        }

        private void RestorePreviewWeapon()
        {
            if (previewWeapon == null) return;
            previewWeapon.localPosition = weaponRestPosition;
            previewWeapon.localRotation = weaponRestRotation;
        }

        #endregion

        #region Scene view

        private void OnSceneGUI(SceneView sceneView)
        {
            if (hands == null) return;

            if (showAxes)
            {
                DrawHandAxes(sceneView);
            }

            if (!showSceneHandles) return;

            Transform slotTransform = hands.HandSlot;
            if (slotTransform == null) return;

            FirstPersonHands.WeaponHandPose pose = hands.GetPose(slot);
            float rightRoll = hands.RightHandRoll + pose.rightRoll;
            float leftRoll = hands.LeftHandRoll + pose.leftRoll;

            Vector3 rightWorld = slotTransform.TransformPoint(pose.rightPosition);
            Quaternion rightRotation = slotTransform.rotation * Quaternion.Euler(pose.rightRotation) *
                                       Quaternion.AngleAxis(rightRoll, Vector3.forward);
            Vector3 leftWorld = slotTransform.TransformPoint(pose.leftPosition);
            Quaternion leftRotation = slotTransform.rotation * Quaternion.Euler(pose.leftRotation) *
                                      Quaternion.AngleAxis(leftRoll, Vector3.forward);

            Handles.color = new Color(0.20f, 0.82f, 1f, 1f);
            Handles.Label(rightWorld + Vector3.up * 0.07f, "R");
            Handles.color = new Color(1f, 0.72f, 0.20f, 1f);
            Handles.Label(leftWorld + Vector3.up * 0.07f, "L");

            Handles.color = new Color(0.20f, 0.82f, 1f, 1f);
            Vector3 newRight = Handles.PositionHandle(rightWorld, rightRotation);
            Quaternion newRightRotation = Handles.RotationHandle(rightRotation, newRight);

            Handles.color = new Color(1f, 0.72f, 0.20f, 1f);
            Vector3 newLeft = Handles.PositionHandle(leftWorld, leftRotation);
            Quaternion newLeftRotation = Handles.RotationHandle(leftRotation, newLeft);

            bool changed = (newRight - rightWorld).sqrMagnitude > 0.0000001f ||
                           (newLeft - leftWorld).sqrMagnitude > 0.0000001f ||
                           Quaternion.Angle(newRightRotation, rightRotation) > 0.01f ||
                           Quaternion.Angle(newLeftRotation, leftRotation) > 0.01f;

            if (changed)
            {
                Undo.RecordObject(hands, "Move Hand Pose");

                pose.rightPosition = slotTransform.InverseTransformPoint(newRight);
                pose.rightRotation = (Quaternion.Inverse(slotTransform.rotation) * newRightRotation *
                                      Quaternion.AngleAxis(-rightRoll, Vector3.forward)).eulerAngles;
                pose.leftPosition = slotTransform.InverseTransformPoint(newLeft);
                pose.leftRotation = (Quaternion.Inverse(slotTransform.rotation) * newLeftRotation *
                                     Quaternion.AngleAxis(-leftRoll, Vector3.forward)).eulerAngles;

                hands.SetPose(slot, pose);
                EditorUtility.SetDirty(hands);
                MarkPreviewDirty();
                SceneView.RepaintAll();
                Repaint();
            }
        }

        private void DrawHandAxes(SceneView sceneView)
        {
            if (hands == null) return;
            for (int handIndex = 0; handIndex < 2; handIndex++)
            {
                bool right = handIndex == 0;
                Vector3 grip = hands.GetGripPointWorld(slot, right);
                hands.GetHandAxesWorld(slot, right, out Vector3 palm, out Vector3 fingers,
                    out Vector3 gripAxis, out Vector3 wrist);

                float scale = 0.10f;
                Handles.color = new Color(0.35f, 0.95f, 0.55f, 0.9f);
                Handles.DrawLine(grip, grip + gripAxis * scale);
                Handles.color = new Color(0.35f, 0.60f, 1f, 0.9f);
                Handles.DrawLine(grip, grip + palm * scale);
                Handles.color = new Color(1f, 0.35f, 0.75f, 0.9f);
                Handles.DrawLine(grip, grip + fingers * scale);
                Handles.color = new Color(1f, 1f, 1f, 0.35f);
                Handles.DrawLine(grip, grip - wrist * 0.06f);
                Handles.DrawWireDisc(grip, gripAxis, 0.022f);
            }
        }

        #endregion

        #region Save / load

        private void SaveToPrefab()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (prefab == null)
            {
                status = "Не найден " + PlayerPrefabPath;
                return;
            }

            Transform rig = prefab.transform.Find("Head/HandsRig");
            FirstPersonHands prefabHands = rig != null ? rig.GetComponent<FirstPersonHands>() : null;
            if (prefabHands == null)
            {
                status = "В Player.prefab не найден Head/HandsRig/FirstPersonHands.";
                return;
            }

            CopyPoses(new SerializedObject(hands), new SerializedObject(prefabHands));
            EditorUtility.SetDirty(prefabHands);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            status = "Позы и настройки сохранены в " + PlayerPrefabPath;
            Debug.Log("[HandPoseEditorWindow] " + status);
        }

        private void LoadFromPrefab()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (prefab == null)
            {
                status = "Не найден " + PlayerPrefabPath;
                return;
            }

            Transform rig = prefab.transform.Find("Head/HandsRig");
            FirstPersonHands prefabHands = rig != null ? rig.GetComponent<FirstPersonHands>() : null;
            if (prefabHands == null)
            {
                status = "В Player.prefab не найден Head/HandsRig/FirstPersonHands.";
                return;
            }

            StopAnimationPreview();
            Undo.RecordObject(hands, "Load Hand Poses");
            SerializedObject source = new SerializedObject(prefabHands);
            SerializedObject target = new SerializedObject(hands);
            CopyPoses(source, target);
            target.ApplyModifiedPropertiesWithoutUndo();
            hands.ApplyHandModelSettings();
            EditorUtility.SetDirty(hands);
            CachePreviewWeapon();
            FramePreview();
            SceneView.RepaintAll();
            MarkPreviewDirty();

            status = "Позы загружены из " + PlayerPrefabPath;
        }

        private static void CopyPoses(SerializedObject source, SerializedObject target)
        {
            SerializedProperty sourcePoses = source.FindProperty("weaponPoses");
            SerializedProperty targetPoses = target.FindProperty("weaponPoses");
            if (sourcePoses != null && targetPoses != null)
            {
                targetPoses.arraySize = sourcePoses.arraySize;
                for (int i = 0; i < sourcePoses.arraySize; i++)
                {
                    SerializedProperty sourcePose = sourcePoses.GetArrayElementAtIndex(i);
                    SerializedProperty targetPose = targetPoses.GetArrayElementAtIndex(i);
                    CopyVector(sourcePose, targetPose, "rightPosition");
                    CopyVector(sourcePose, targetPose, "rightRotation");
                    CopyFloat(sourcePose, targetPose, "rightRoll");
                    CopyVector(sourcePose, targetPose, "leftPosition");
                    CopyVector(sourcePose, targetPose, "leftRotation");
                    CopyFloat(sourcePose, targetPose, "leftRoll");
                }
            }

            SerializedProperty initialized = target.FindProperty("posesInitialized");
            if (initialized != null) initialized.boolValue = true;

            SerializedProperty migration = target.FindProperty("poseRollVersion");
            if (migration != null) migration.intValue = 6;

            CopyRootVector(source, target, "handMeshEuler");
            CopyRootVector(source, target, "handGripLocal");
            CopyFloat(source, target, "handVisualScale");
            CopyFloat(source, target, "rightHandRoll");
            CopyFloat(source, target, "leftHandRoll");
            CopyBool(source, target, "useProceduralFist");
            CopyBool(source, target, "mirrorRightHandForBoth");
            CopyFloat(source, target, "fingerCurlAngle");
            CopyFloat(source, target, "thumbCurlAngle");
            CopyBool(source, target, "curlHandsIntoFists");
            CopyBool(source, target, "curlThumbs");
            CopyFloat(source, target, "elbowOut");
            CopyFloat(source, target, "elbowDown");
            CopyFloat(source, target, "handFollowSharpness");
            CopyFloat(source, target, "lookSwayGain");
            CopyFloat(source, target, "lookSwayLimit");
            CopyFloat(source, target, "lookSwayReturn");
            CopyFloat(source, target, "breathAmount");
            CopyFloat(source, target, "breathSpeed");
            CopyFloat(source, target, "equipDip");
            CopyFloat(source, target, "equipSpeed");
            CopyFloat(source, target, "actionKickScale");
            CopyFloat(source, target, "actionSpringStiffness");
            CopyFloat(source, target, "actionSpringDamping");
            CopyFloat(source, target, "walkHandRoll");
            CopyFloat(source, target, "sprintHandRoll");

            target.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CopyRootVector(SerializedObject source, SerializedObject target, string field)
        {
            SerializedProperty sourceField = source.FindProperty(field);
            SerializedProperty targetField = target.FindProperty(field);
            if (sourceField != null && targetField != null)
            {
                targetField.vector3Value = sourceField.vector3Value;
            }
        }

        private static void CopyVector(SerializedProperty sourcePose, SerializedProperty targetPose,
            string field)
        {
            SerializedProperty sourceField = sourcePose.FindPropertyRelative(field);
            SerializedProperty targetField = targetPose.FindPropertyRelative(field);
            if (sourceField != null && targetField != null)
            {
                targetField.vector3Value = sourceField.vector3Value;
            }
        }

        private static void CopyFloat(SerializedObject source, SerializedObject target, string field)
        {
            SerializedProperty sourceField = source.FindProperty(field);
            SerializedProperty targetField = target.FindProperty(field);
            if (sourceField != null && targetField != null)
            {
                targetField.floatValue = sourceField.floatValue;
            }
        }

        private static void CopyBool(SerializedObject source, SerializedObject target, string field)
        {
            SerializedProperty sourceField = source.FindProperty(field);
            SerializedProperty targetField = target.FindProperty(field);
            if (sourceField != null && targetField != null)
            {
                targetField.boolValue = sourceField.boolValue;
            }
        }

        private static void CopyFloat(SerializedProperty sourcePose, SerializedProperty targetPose,
            string field)
        {
            SerializedProperty sourceField = sourcePose.FindPropertyRelative(field);
            SerializedProperty targetField = targetPose.FindPropertyRelative(field);
            if (sourceField != null && targetField != null)
            {
                targetField.floatValue = sourceField.floatValue;
            }
        }

        #endregion
    }
}
