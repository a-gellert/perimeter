using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using Perimeter.Core;
using Perimeter.Environment;
using Perimeter.Player;
using Perimeter.Building;
using Perimeter.AI;
using Perimeter.Interaction;
using Perimeter.CameraSystem;
using Perimeter.UI;
using Perimeter.Quests;
using Perimeter.Events;

namespace Perimeter.Editor
{
    public static class SceneSetupWizard
    {
        public static void BuildMainGameScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Core Systems & Managers
            GameObject managersGO = new GameObject("=== CORE_MANAGERS ===");
            managersGO.AddComponent<TimeManager>();
            managersGO.AddComponent<WorldZoneManager>();
            managersGO.AddComponent<EconomyManager>();
            managersGO.AddComponent<AudioManager>();
            managersGO.AddComponent<SettingsManager>();
            managersGO.AddComponent<MonetizationManager>();
            NightRaidManager raidManager = managersGO.AddComponent<NightRaidManager>();
            managersGO.AddComponent<QuestManager>();
            managersGO.AddComponent<WorldEventManager>();
            managersGO.AddComponent<ProgressionManager>();
            managersGO.AddComponent<StoryDirector>();
            managersGO.AddComponent<GameFlowController>();

            SerializedObject raidObj = new SerializedObject(raidManager);
            raidObj.FindProperty("sleeperPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SleeperMutant.prefab");
            raidObj.FindProperty("skinnerPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SkinnerMutant.prefab");
            raidObj.FindProperty("geoTitanPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/GeoTitanBoss.prefab");
            raidObj.ApplyModifiedProperties();

            // SaveManager is persistent, so keep it on its own root object.
            // Otherwise DontDestroyOnLoad would carry every core manager
            // across scene loads.
            GameObject saveManagerGO = new GameObject("SaveManager");
            saveManagerGO.AddComponent<SaveManager>();

            // 2. Lighting & Environment
            GameObject sunGO = new GameObject("DirectionalLight_Sun");
            Light sunLight = sunGO.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.color = new Color(1.0f, 0.90f, 0.75f);
            sunLight.intensity = 1.6f;
            sunLight.shadows = LightShadows.Soft;
            sunGO.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            GameObject lightingMgrGO = new GameObject("TaigaLighting");
            TaigaLighting taigaLighting = lightingMgrGO.AddComponent<TaigaLighting>();
            SerializedObject sLightObj = new SerializedObject(taigaLighting);
            sLightObj.FindProperty("sunLight").objectReferenceValue = sunLight;
            sLightObj.ApplyModifiedProperties();

            // 3. Terrain Sculpt
            GameObject terrainModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/terrain_sculpt.fbx");
            Material terrainMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_TaigaTerrain.mat");
            if (terrainModel != null)
            {
                GameObject terrainInstance = (GameObject)PrefabUtility.InstantiatePrefab(terrainModel);
                terrainInstance.name = "Terrain_Sculpt";
                int groundLayer = LayerMask.NameToLayer("Ground");
                terrainInstance.layer = groundLayer >= 0 ? groundLayer : 6; // Ground (fallback Environment)
                terrainInstance.tag = "Untagged";
                terrainInstance.transform.position = Vector3.zero;

                foreach (var r in terrainInstance.GetComponentsInChildren<Renderer>())
                {
                    if (terrainMat != null) r.sharedMaterial = terrainMat;
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var mc = r.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                    }
                }
            }

            // 4. Player Instance
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
            Vector3 startPos = new Vector3(380f, 16.5f, 236f);
            GameObject playerInstance = null;
            if (playerPrefab != null)
            {
                playerInstance = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                playerInstance.transform.position = startPos;
                playerInstance.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

                // Interaction ray must follow the head pitch, not the horizontal body.
                PlayerInteraction playerInteraction = playerInstance.GetComponent<PlayerInteraction>();
                if (playerInteraction != null)
                {
                    SerializedObject interactObj = new SerializedObject(playerInteraction);
                    interactObj.FindProperty("rayOrigin").objectReferenceValue = playerInstance.transform.Find("Head");
                    interactObj.ApplyModifiedProperties();
                }
            }

            // 5. Main Camera & Hybrid Camera Rig
            GameObject cameraGO = new GameObject("Main Camera");
            cameraGO.tag = "MainCamera";
            Camera cam = cameraGO.AddComponent<Camera>();
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1200f;
            cameraGO.AddComponent<AudioListener>();

            HybridCameraRig cameraRig = cameraGO.AddComponent<HybridCameraRig>();
            Transform headTransform = playerInstance != null ? playerInstance.transform.Find("Head") : null;
            SerializedObject rigObj = new SerializedObject(cameraRig);
            rigObj.FindProperty("fpvMount").objectReferenceValue = headTransform;
            rigObj.FindProperty("mainCamera").objectReferenceValue = cam;
            rigObj.ApplyModifiedProperties();

            // Architect Builder
            GameObject builderGO = new GameObject("ArchitectBuilder");
            ArchitectBuilder builder = builderGO.AddComponent<ArchitectBuilder>();
            SerializedObject bldObj = new SerializedObject(builder);
            bldObj.FindProperty("palisadePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/PalisadeWall.prefab");
            bldObj.FindProperty("gatePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FortifiedGate.prefab");
            bldObj.FindProperty("watchtowerPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Watchtower.prefab");
            bldObj.FindProperty("spotlightPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/AmberSpotlight.prefab");
            bldObj.FindProperty("barracksPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Barracks.prefab");
            bldObj.FindProperty("bearTrapPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/BearTrap.prefab");
            int builderGroundLayer = LayerMask.NameToLayer("Ground");
            bldObj.FindProperty("groundLayer").intValue = 1 << (builderGroundLayer >= 0 ? builderGroundLayer : 6);
            bldObj.ApplyModifiedProperties();

            // 6. Base Structures (Cabin, Bed, Campfire, Canning, NPCs)
            GameObject cabinPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/WardenCabin.prefab");
            GameObject cabin = null;
            if (cabinPrefab != null)
            {
                cabin = (GameObject)PrefabUtility.InstantiatePrefab(cabinPrefab);
                cabin.transform.position = new Vector3(380f, 16f, 204f);
            }

            GameObject bedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/WardenBed.prefab");
            GameObject bedInstance = null;
            if (bedPrefab != null)
            {
                bedInstance = (GameObject)PrefabUtility.InstantiatePrefab(bedPrefab);
                bedInstance.transform.position = new Vector3(387f, 16.3f, 195f);
            }

            GameObject firePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Campfire.prefab");
            if (firePrefab != null)
            {
                GameObject fire = (GameObject)PrefabUtility.InstantiatePrefab(firePrefab);
                fire.transform.position = new Vector3(378f, 16f, 212f);
            }

            GameObject canPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SporeCanningStation.prefab");
            if (canPrefab != null)
            {
                GameObject canStation = (GameObject)PrefabUtility.InstantiatePrefab(canPrefab);
                canStation.transform.position = new Vector3(374f, 16f, 210f);
            }

            GameObject survPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SurvivorNPC.prefab");
            if (survPrefab != null)
            {
                GameObject survivor = (GameObject)PrefabUtility.InstantiatePrefab(survPrefab);
                survivor.transform.position = new Vector3(379f, 16f, 215f);

                // Station markers used by the SurvivorNPC movement module.
                GameObject workPoint = new GameObject("NPC_WorkPoint");
                workPoint.transform.position = new Vector3(370f, 16f, 209f);

                GameObject guardPoint = new GameObject("NPC_GuardPoint");
                guardPoint.transform.position = new Vector3(386f, 16f, 217f);

                SerializedObject survObj = new SerializedObject(survivor.GetComponent<SurvivorNPC>());
                survObj.FindProperty("dayWorkStation").objectReferenceValue = workPoint.transform;
                survObj.FindProperty("nightPostStation").objectReferenceValue = guardPoint.transform;
                survObj.FindProperty("restStation").objectReferenceValue = bedInstance != null ? bedInstance.transform : null;
                survObj.ApplyModifiedProperties();
            }

            // Anchor night-raid spawns around the outpost instead of the world origin.
            GameObject raidAnchor = cabin;
            if (raidAnchor == null)
            {
                raidAnchor = new GameObject("RaidSpawnCenter");
                raidAnchor.transform.position = new Vector3(380f, 16f, 204f);
            }
            raidObj.FindProperty("raidCenter").objectReferenceValue = raidAnchor.transform;
            raidObj.ApplyModifiedProperties();

            // 7. Starter Blueprints (Walls for the Perimeter)
            GameObject wallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/PalisadeWall.prefab");
            if (wallPrefab != null)
            {
                for (int i = -2; i <= 2; i++)
                {
                    GameObject wall = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab);
                    wall.transform.position = new Vector3(380f + i * 2.5f, 16f, 215f);
                }
            }

            // 8. Choppable Trees
            GameObject treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ChoppablePineTree.prefab");
            if (treePrefab != null)
            {
                Vector3[] treePositions = new Vector3[] {
                    new Vector3(356f, 16f, 186f),
                    new Vector3(370f, 16f, 180f),
                    new Vector3(392f, 16f, 184f),
                    new Vector3(404f, 16f, 196f),
                    new Vector3(406f, 16f, 214f),
                    new Vector3(398f, 16f, 226f),
                    new Vector3(354f, 16f, 220f),
                    new Vector3(348f, 16f, 204f)
                };

                foreach (var pos in treePositions)
                {
                    GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(treePrefab);
                    tree.transform.position = pos;
                    tree.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                }
            }

            // 9. Ground Logs
            GameObject logPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/LogItem.prefab");
            if (logPrefab != null)
            {
                Vector3[] logPositions = new Vector3[] {
                    new Vector3(378f, 16.2f, 209f),
                    new Vector3(382f, 16.2f, 211f),
                    new Vector3(380f, 16.2f, 214f)
                };
                foreach (var pos in logPositions)
                {
                    GameObject log = (GameObject)PrefabUtility.InstantiatePrefab(logPrefab);
                    log.transform.position = pos;
                }
            }

            // 10. Sleeping Mutant in shadow
            GameObject zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SleeperMutant.prefab");
            if (zombiePrefab != null)
            {
                GameObject zombie = (GameObject)PrefabUtility.InstantiatePrefab(zombiePrefab);
                zombie.transform.position = new Vector3(350f, 16f, 224f);
            }

            // 11. Objective: Rescue Radio Beacon (North ridge)
            GameObject beaconPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/RescueRadioBeacon.prefab");
            if (beaconPrefab != null)
            {
                GameObject beacon = (GameObject)PrefabUtility.InstantiatePrefab(beaconPrefab);
                beacon.transform.position = new Vector3(40f, 110f, -380f);
            }

            // 12. UI Canvas & System
            CreateUICanvas(builder);

            // Save Scene
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
            Debug.Log("[SceneSetupWizard] Main.unity created and configured successfully!");
        }

        private static void CreateUICanvas(ArchitectBuilder builder)
        {
            GameObject canvasGO = new GameObject("Canvas");
            Canvas canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvasGO.AddComponent<CanvasScaler>();
            canvasGO.AddComponent<AdaptiveUIScale>();
            canvasGO.AddComponent<GraphicRaycaster>();
            canvasGO.AddComponent<GameUIRoot>();

            GameObject eventSystemGO = new GameObject("EventSystem");
            eventSystemGO.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystemGO.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

            Font arialFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (arialFont == null) arialFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            // --- HUD Root ---
            GameObject hudRoot = new GameObject("HUD");
            hudRoot.transform.SetParent(canvasGO.transform, false);
            HUDController hudCtrl = hudRoot.AddComponent<HUDController>();

            // Vitals Panel (Top-Left)
            GameObject vitalsGO = new GameObject("VitalsPanel");
            vitalsGO.transform.SetParent(hudRoot.transform, false);
            RectTransform vitalsRect = vitalsGO.AddComponent<RectTransform>();
            vitalsRect.anchorMin = new Vector2(0f, 1f);
            vitalsRect.anchorMax = new Vector2(0f, 1f);
            vitalsRect.pivot = new Vector2(0f, 1f);
            vitalsRect.anchoredPosition = new Vector2(20f, -20f);
            vitalsRect.sizeDelta = new Vector2(300f, 140f);

            // HP Text
            GameObject hpTextGO = new GameObject("HP_Text");
            hpTextGO.transform.SetParent(vitalsGO.transform, false);
            Text hpText = hpTextGO.AddComponent<Text>();
            hpText.font = arialFont;
            hpText.fontSize = 20;
            hpText.color = new Color(0.95f, 0.25f, 0.25f);
            hpText.text = "HP: 100 / 100";
            RectTransform hpRect = hpTextGO.GetComponent<RectTransform>();
            hpRect.anchoredPosition = new Vector2(0f, -10f);

            // Stamina Text
            GameObject staTextGO = new GameObject("Stamina_Text");
            staTextGO.transform.SetParent(vitalsGO.transform, false);
            Text staText = staTextGO.AddComponent<Text>();
            staText.font = arialFont;
            staText.fontSize = 18;
            staText.color = new Color(0.3f, 0.85f, 0.3f);
            staText.text = "СТАМИНА: 100";
            RectTransform staRect = staTextGO.GetComponent<RectTransform>();
            staRect.anchoredPosition = new Vector2(0f, -35f);

            // Carried Logs Text
            GameObject logsTextGO = new GameObject("LogsCarried_Text");
            logsTextGO.transform.SetParent(vitalsGO.transform, false);
            Text logsText = logsTextGO.AddComponent<Text>();
            logsText.font = arialFont;
            logsText.fontSize = 18;
            logsText.color = new Color(0.85f, 0.65f, 0.35f);
            logsText.text = "Брёвна на плече: 0 / 3";
            RectTransform logsRect = logsTextGO.GetComponent<RectTransform>();
            logsRect.anchoredPosition = new Vector2(0f, -60f);

            // Top-Center Info (Time & Zone)
            GameObject topCenterGO = new GameObject("TopCenterPanel");
            topCenterGO.transform.SetParent(hudRoot.transform, false);
            RectTransform tcRect = topCenterGO.AddComponent<RectTransform>();
            tcRect.anchorMin = new Vector2(0.5f, 1f);
            tcRect.anchorMax = new Vector2(0.5f, 1f);
            tcRect.pivot = new Vector2(0.5f, 1f);
            tcRect.anchoredPosition = new Vector2(0f, -20f);
            tcRect.sizeDelta = new Vector2(500f, 80f);

            GameObject timeGO = new GameObject("TimeText");
            timeGO.transform.SetParent(topCenterGO.transform, false);
            Text timeText = timeGO.AddComponent<Text>();
            timeText.font = arialFont;
            timeText.fontSize = 22;
            timeText.alignment = TextAnchor.MiddleCenter;
            timeText.color = Color.white;
            timeText.text = "День 1 — 07:00 [День]";
            RectTransform timeRect = timeGO.GetComponent<RectTransform>();
            timeRect.anchoredPosition = new Vector2(0f, -10f);

            GameObject zoneGO = new GameObject("ZoneText");
            zoneGO.transform.SetParent(topCenterGO.transform, false);
            Text zoneText = zoneGO.AddComponent<Text>();
            zoneText.font = arialFont;
            zoneText.fontSize = 16;
            zoneText.alignment = TextAnchor.MiddleCenter;
            zoneText.color = new Color(0.8f, 0.8f, 0.8f);
            zoneText.text = "Кордон «Красный Ключ» (Дом Егеря)";
            RectTransform zoneRect = zoneGO.GetComponent<RectTransform>();
            zoneRect.anchoredPosition = new Vector2(0f, -40f);

            // Context Prompt (Center Bottom)
            GameObject promptGO = new GameObject("InteractionPrompt");
            promptGO.transform.SetParent(hudRoot.transform, false);
            Text promptText = promptGO.AddComponent<Text>();
            promptText.font = arialFont;
            promptText.fontSize = 20;
            promptText.alignment = TextAnchor.MiddleCenter;
            promptText.color = new Color(1.0f, 0.95f, 0.4f);
            RectTransform pRect = promptGO.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0.5f, 0.3f);
            pRect.anchorMax = new Vector2(0.5f, 0.3f);
            pRect.sizeDelta = new Vector2(600f, 40f);

            // Alarm Banner
            GameObject alarmGO = new GameObject("AlarmBanner");
            alarmGO.transform.SetParent(hudRoot.transform, false);
            Image alarmImg = alarmGO.AddComponent<Image>();
            alarmImg.color = new Color(0.8f, 0.1f, 0.1f, 0.65f);
            RectTransform aRect = alarmGO.GetComponent<RectTransform>();
            aRect.anchorMin = new Vector2(0.5f, 0.85f);
            aRect.anchorMax = new Vector2(0.5f, 0.85f);
            aRect.sizeDelta = new Vector2(500f, 50f);

            GameObject aTextGO = new GameObject("AlarmText");
            aTextGO.transform.SetParent(alarmGO.transform, false);
            Text aText = aTextGO.AddComponent<Text>();
            aText.font = arialFont;
            aText.fontSize = 22;
            aText.alignment = TextAnchor.MiddleCenter;
            aText.color = Color.white;
            aText.text = "ТРЕВОГА! ПЕРИМЕТР ПРОБИТ!";
            alarmGO.SetActive(false);

            // Wire HUD
            SerializedObject hudObj = new SerializedObject(hudCtrl);
            hudObj.FindProperty("hpText").objectReferenceValue = hpText;
            hudObj.FindProperty("staminaText").objectReferenceValue = staText;
            hudObj.FindProperty("logsCarriedText").objectReferenceValue = logsText;
            hudObj.FindProperty("timeDayText").objectReferenceValue = timeText;
            hudObj.FindProperty("zoneNameText").objectReferenceValue = zoneText;
            hudObj.FindProperty("interactionPromptText").objectReferenceValue = promptText;
            hudObj.FindProperty("alarmBanner").objectReferenceValue = alarmGO;
            hudObj.FindProperty("alarmText").objectReferenceValue = aText;
            hudObj.ApplyModifiedProperties();

            // --- Architect UI ---
            GameObject archRoot = new GameObject("ArchitectUI");
            archRoot.transform.SetParent(canvasGO.transform, false);
            ArchitectUI archUI = archRoot.AddComponent<ArchitectUI>();

            GameObject tabletPanel = new GameObject("TabletPanel");
            tabletPanel.transform.SetParent(archRoot.transform, false);
            Image tImg = tabletPanel.AddComponent<Image>();
            tImg.color = new Color(0.12f, 0.15f, 0.2f, 0.85f);
            RectTransform tabRect = tabletPanel.GetComponent<RectTransform>();
            tabRect.anchorMin = new Vector2(0.5f, 0f);
            tabRect.anchorMax = new Vector2(0.5f, 0f);
            tabRect.pivot = new Vector2(0.5f, 0f);
            tabRect.sizeDelta = new Vector2(700f, 90f);
            tabRect.anchoredPosition = new Vector2(0f, 15f);

            GameObject costGO = new GameObject("CostDescription");
            costGO.transform.SetParent(tabletPanel.transform, false);
            Text costText = costGO.AddComponent<Text>();
            costText.font = arialFont;
            costText.fontSize = 16;
            costText.alignment = TextAnchor.MiddleCenter;
            costText.color = Color.white;
            costText.text = "Частокол: 4 бревна, 2 металла";

            SerializedObject archObj = new SerializedObject(archUI);
            archObj.FindProperty("tabletRootPanel").objectReferenceValue = tabletPanel;
            archObj.FindProperty("costDescriptionText").objectReferenceValue = costText;
            archObj.FindProperty("builder").objectReferenceValue = builder;
            archObj.ApplyModifiedProperties();
            tabletPanel.SetActive(false);

            // --- Sleep Dialog ---
            GameObject sleepRoot = new GameObject("SleepDialog");
            sleepRoot.transform.SetParent(canvasGO.transform, false);
            SleepDialog sleepDialog = sleepRoot.AddComponent<SleepDialog>();

            GameObject sleepPanel = new GameObject("SleepPanel");
            sleepPanel.transform.SetParent(sleepRoot.transform, false);
            Image sImg = sleepPanel.AddComponent<Image>();
            sImg.color = new Color(0.1f, 0.1f, 0.15f, 0.92f);
            RectTransform slRect = sleepPanel.GetComponent<RectTransform>();
            slRect.sizeDelta = new Vector2(450f, 220f);

            GameObject sTitleGO = new GameObject("Title");
            sTitleGO.transform.SetParent(sleepPanel.transform, false);
            Text sTitle = sTitleGO.AddComponent<Text>();
            sTitle.font = arialFont;
            sTitle.fontSize = 20;
            sTitle.alignment = TextAnchor.MiddleCenter;
            sTitle.color = Color.white;
            sTitle.text = "ОТДЫХ НА КОРДОНЕ";
            RectTransform stRect = sTitleGO.GetComponent<RectTransform>();
            stRect.anchoredPosition = new Vector2(0f, 70f);

            GameObject sHoursGO = new GameObject("HoursLabel");
            sHoursGO.transform.SetParent(sleepPanel.transform, false);
            Text sHoursText = sHoursGO.AddComponent<Text>();
            sHoursText.font = arialFont;
            sHoursText.fontSize = 16;
            sHoursText.alignment = TextAnchor.MiddleCenter;
            sHoursText.color = new Color(0.85f, 0.85f, 0.85f);
            sHoursText.text = "Длительность сна: 8 ч. (Восстановит ~96% сил)";
            RectTransform shRect = sHoursGO.GetComponent<RectTransform>();
            shRect.anchoredPosition = new Vector2(0f, 25f);

            SerializedObject sleepObj = new SerializedObject(sleepDialog);
            sleepObj.FindProperty("dialogPanel").objectReferenceValue = sleepPanel;
            sleepObj.FindProperty("hoursLabel").objectReferenceValue = sHoursText;
            sleepObj.ApplyModifiedProperties();
            sleepPanel.SetActive(false);

            // --- Pause Menu ---
            GameObject pauseRoot = new GameObject("PauseMenu");
            pauseRoot.transform.SetParent(canvasGO.transform, false);
            PauseMenu pauseMenu = pauseRoot.AddComponent<PauseMenu>();

            GameObject pausePanel = new GameObject("PausePanel");
            pausePanel.transform.SetParent(pauseRoot.transform, false);
            Image pImg = pausePanel.AddComponent<Image>();
            pImg.color = new Color(0.05f, 0.05f, 0.08f, 0.9f);
            RectTransform pnlRect = pausePanel.GetComponent<RectTransform>();
            pnlRect.sizeDelta = new Vector2(350f, 300f);

            SerializedObject pauseObj = new SerializedObject(pauseMenu);
            pauseObj.FindProperty("pausePanel").objectReferenceValue = pausePanel;
            pauseObj.ApplyModifiedProperties();
            pausePanel.SetActive(false);

            // --- Settings Menu ---
            SettingsMenuSetup.SetupForCanvas(canvasGO.transform, pauseMenu, null);
        }

        public static void BuildMainMenuScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera
            GameObject camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            Camera cam = camGO.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.1f, 0.14f);
            camGO.AddComponent<AudioListener>();

            // Persistent save manager so Continue can inspect and load save slots.
            GameObject saveManagerGO = new GameObject("SaveManager");
            saveManagerGO.AddComponent<SaveManager>();

            // Canvas
            GameObject canvasGO = new GameObject("Canvas");
            Canvas canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvasGO.AddComponent<CanvasScaler>();
            canvasGO.AddComponent<AdaptiveUIScale>();
            canvasGO.AddComponent<GraphicRaycaster>();

            GameObject eventSystemGO = new GameObject("EventSystem");
            eventSystemGO.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystemGO.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

            Font arialFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (arialFont == null) arialFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            // Menu Root
            GameObject menuRoot = new GameObject("MainMenu");
            menuRoot.transform.SetParent(canvasGO.transform, false);
            MainMenu menuComp = menuRoot.AddComponent<MainMenu>();

            // Title
            GameObject titleGO = new GameObject("TitleText");
            titleGO.transform.SetParent(menuRoot.transform, false);
            Text title = titleGO.AddComponent<Text>();
            title.font = arialFont;
            title.fontSize = 44;
            title.fontStyle = FontStyle.Bold;
            title.alignment = TextAnchor.MiddleCenter;
            title.color = new Color(0.95f, 0.85f, 0.6f);
            title.text = "ПЕРИМЕТР";
            RectTransform tr = titleGO.GetComponent<RectTransform>();
            tr.anchoredPosition = new Vector2(0f, 150f);

            GameObject subGO = new GameObject("SubTitleText");
            subGO.transform.SetParent(menuRoot.transform, false);
            Text sub = subGO.AddComponent<Text>();
            sub.font = arialFont;
            sub.fontSize = 18;
            sub.alignment = TextAnchor.MiddleCenter;
            sub.color = new Color(0.7f, 0.75f, 0.8f);
            sub.text = "Perimeter: Warden | Фотофобия";
            RectTransform sr = subGO.GetComponent<RectTransform>();
            sr.anchoredPosition = new Vector2(0f, 100f);

            // Buttons
            string[] btnNames = new string[] { "Продолжить", "Новая игра", "Выход" };
            Button[] btns = new Button[3];
            for (int i = 0; i < btnNames.Length; i++)
            {
                GameObject bGO = new GameObject($"Btn_{i}");
                bGO.transform.SetParent(menuRoot.transform, false);
                Image bImg = bGO.AddComponent<Image>();
                bImg.color = new Color(0.2f, 0.25f, 0.35f, 0.9f);
                Button btn = bGO.AddComponent<Button>();
                RectTransform br = bGO.GetComponent<RectTransform>();
                br.sizeDelta = new Vector2(240f, 45f);
                br.anchoredPosition = new Vector2(0f, 20f - i * 60f);

                GameObject btTextGO = new GameObject("Text");
                btTextGO.transform.SetParent(bGO.transform, false);
                Text btText = btTextGO.AddComponent<Text>();
                btText.font = arialFont;
                btText.fontSize = 18;
                btText.alignment = TextAnchor.MiddleCenter;
                btText.color = Color.white;
                btText.text = btnNames[i];
                btns[i] = btn;
            }

            SerializedObject menuObj = new SerializedObject(menuComp);
            menuObj.FindProperty("continueButton").objectReferenceValue = btns[0];
            menuObj.FindProperty("newGameButton").objectReferenceValue = btns[1];
            menuObj.FindProperty("quitButton").objectReferenceValue = btns[2];
            menuObj.ApplyModifiedProperties();

            // --- Settings Menu (also adds SettingsManager to this scene) ---
            SettingsMenuSetup.SetupForCanvas(canvasGO.transform, null, menuComp);

            // Save Scene
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainMenu.unity");
            Debug.Log("[SceneSetupWizard] MainMenu.unity created successfully!");
        }
    }
}
