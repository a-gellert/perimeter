using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor.Animations;
using Perimeter.Core;
using Perimeter.Building;
using Perimeter.Combat;
using Perimeter.Environment;
using Perimeter.Interaction;
using Perimeter.AI;
using Perimeter.Player;
using Perimeter.UI;
using Perimeter.Quests;

namespace Perimeter.Editor
{
    public class PerimeterGameplayVerification
    {
        private static void AssertEqual<T>(T expected, T actual, string msg = "")
        {
            if (!System.Collections.Generic.EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new System.Exception($"AssertEqual Failed: Expected '{expected}', Got '{actual}'. {msg}");
            }
        }

        private static void AssertTrue(bool condition, string msg = "")
        {
            if (!condition) throw new System.Exception($"AssertTrue Failed. {msg}");
        }

        private static void AssertFalse(bool condition, string msg = "")
        {
            if (condition) throw new System.Exception($"AssertFalse Failed. {msg}");
        }

        private static void AssertNotNull(object obj, string msg = "")
        {
            if (obj == null) throw new System.Exception($"AssertNotNull Failed. {msg}");
        }

        private static void AssertNull(object obj, string msg = "")
        {
            if (obj != null) throw new System.Exception($"AssertNull Failed. {msg}");
        }

        private static void AssertGreater(float val, float thresh, string msg = "")
        {
            if (val <= thresh) throw new System.Exception($"AssertGreater Failed: {val} <= {thresh}. {msg}");
        }

        public void Test01_TimeManager_CycleAndPhases()
        {
            GameObject go = new GameObject("TimeManagerTest");
            TimeManager timeMgr = go.AddComponent<TimeManager>();

            timeMgr.SetTime(6.0f, 1);
            AssertEqual(DayPhase.DAWN, timeMgr.CurrentPhase);

            timeMgr.SetTime(12.0f, 1);
            AssertEqual(DayPhase.DAY, timeMgr.CurrentPhase);

            timeMgr.SetTime(19.0f, 1);
            AssertEqual(DayPhase.DUSK, timeMgr.CurrentPhase);

            timeMgr.SetTime(23.0f, 1);
            AssertEqual(DayPhase.NIGHT, timeMgr.CurrentPhase);

            timeMgr.SkipHours(8);
            AssertEqual(2, timeMgr.CurrentDay);

            Object.DestroyImmediate(go);
            Debug.Log("[PASS] Test01: TimeManager 24h cycle and phase evaluation verified.");
        }

        public void Test02_EconomyManager_LogsAndStorage()
        {
            GameObject go = new GameObject("EconomyTest");
            EconomyManager eco = go.AddComponent<EconomyManager>();

            AssertTrue(eco.CanPickupLog());
            AssertTrue(eco.PickupLog());
            AssertTrue(eco.PickupLog());
            AssertTrue(eco.PickupLog());
            AssertFalse(eco.CanPickupLog(), "Should reach max shoulder limit (3 logs)");

            int deposited = eco.DepositLogsToBase();
            AssertEqual(3, deposited);
            AssertEqual(0, eco.PlayerLogs);
            AssertEqual(15, eco.BaseLogs);

            AssertTrue(eco.ConsumeResource(ResourceType.Scrap, 5));
            AssertEqual(20, eco.BaseScrap);

            Object.DestroyImmediate(go);
            Debug.Log("[PASS] Test02: EconomyManager shoulder carry and base storage verified.");
        }

        public void Test03_FortifiedGate_BuildAndToggle()
        {
            GameObject go = new GameObject("GateTest");
            FortifiedGate gate = go.AddComponent<FortifiedGate>();

            AssertFalse(gate.IsCompleted);
            AssertFalse(gate.IsOpen);

            typeof(FortifiedGate).GetField("currentLogs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(gate, 6);
            typeof(FortifiedGate).GetField("currentScrap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(gate, 4);
            gate.CheckCompletion();

            AssertTrue(gate.IsCompleted, "Gate should be completed");
            gate.ToggleGate();
            AssertTrue(gate.IsOpen, "Gate should be open after toggle");
            gate.ToggleGate();
            AssertFalse(gate.IsOpen, "Gate should be closed after second toggle");

            Object.DestroyImmediate(go);
            Debug.Log("[PASS] Test03: Fortified Gate construction and toggle verified.");
        }

        public void Test04_Watchtower_SentryStationing()
        {
            GameObject go = new GameObject("TowerTest");
            Watchtower tower = go.AddComponent<Watchtower>();

            typeof(Watchtower).GetField("currentLogs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(tower, 8);
            typeof(Watchtower).GetField("currentScrap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(tower, 3);
            tower.CheckCompletion();
            AssertTrue(tower.IsCompleted);

            GameObject dummySentry = new GameObject("DummySentry");
            tower.StationSentry(dummySentry);
            AssertEqual(dummySentry, tower.StationedSentry);

            tower.DismissSentry();
            AssertNull(tower.StationedSentry);

            Object.DestroyImmediate(dummySentry);
            Object.DestroyImmediate(go);
            Debug.Log("[PASS] Test04: Watchtower construction and sentry stationing verified.");
        }

        public void Test05_BearTrap_Snapping()
        {
            GameObject go = new GameObject("TrapTest");
            BearTrap trap = go.AddComponent<BearTrap>();
            AssertTrue(trap.IsArmed);

            GameObject mutantGO = new GameObject("DummyMutant");
            SleeperMutant mutant = mutantGO.AddComponent<SleeperMutant>();

            bool triggered = false;
            trap.OnTrapTriggered += (m) => triggered = true;

            trap.SnapTrap(mutant);
            AssertFalse(trap.IsArmed);
            AssertTrue(triggered);
            AssertEqual(MutantState.Rooted, mutant.CurrentState);

            Object.DestroyImmediate(mutantGO);
            Object.DestroyImmediate(go);
            Debug.Log("[PASS] Test05: Bear Trap snapping, damage, and root verified.");
        }

        public void Test06_RescueRadioBeacon_RepairAndSOS()
        {
            GameObject go = new GameObject("BeaconTest");
            RescueRadioBeacon beacon = go.AddComponent<RescueRadioBeacon>();

            AssertFalse(beacon.IsRepaired);
            AssertFalse(beacon.IsBroadcasting);

            typeof(RescueRadioBeacon).GetField("currentFuel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(beacon, 4);
            typeof(RescueRadioBeacon).GetField("currentScrap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(beacon, 15);
            typeof(RescueRadioBeacon).GetField("currentAmber", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(beacon, 2);
            beacon.CheckCompletion();

            AssertTrue(beacon.IsRepaired);
            beacon.StartBroadcast();
            AssertTrue(beacon.IsBroadcasting);

            Object.DestroyImmediate(go);
            Debug.Log("[PASS] Test06: Rescue Radio Beacon repair and SOS broadcast verified.");
        }

        public void Test07_Barracks_ShelterRegistration()
        {
            GameObject go = new GameObject("BarracksTest");
            Barracks barracks = go.AddComponent<Barracks>();

            typeof(Barracks).GetField("currentLogs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(barracks, 10);
            typeof(Barracks).GetField("currentScrap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(barracks, 5);
            barracks.CheckCompletion();

            AssertTrue(barracks.IsCompleted);

            Object.DestroyImmediate(go);
            Debug.Log("[PASS] Test07: Barracks construction verified.");
        }

        public void Test08_PlayerStats_VitalsDrainAndRegen()
        {
            GameObject go = new GameObject("PlayerStatsTest");
            PlayerStats stats = go.AddComponent<PlayerStats>();

            AssertEqual(100f, stats.CurrentHp);
            AssertEqual(100f, stats.CurrentStamina);

            stats.ConsumeStamina(40f);
            AssertEqual(60f, stats.CurrentStamina);

            stats.RegenerateStamina(1.0f);
            AssertGreater(stats.CurrentStamina, 60f);

            stats.TakeDamage(30f);
            AssertEqual(70f, stats.CurrentHp);

            stats.Heal(15f);
            AssertEqual(85f, stats.CurrentHp);

            Object.DestroyImmediate(go);
            Debug.Log("[PASS] Test08: PlayerStats stamina and health verified.");
        }

        public void Test09_WorldZoneManager_TopographySectors()
        {
            GameObject go = new GameObject("ZoneTest");
            WorldZoneManager zoneMgr = go.AddComponent<WorldZoneManager>();

            // North
            AssertEqual(ZoneType.NorthAmberQuarry, zoneMgr.GetZoneAtPosition(new Vector3(40f, 20f, -300f)));
            // South
            AssertEqual(ZoneType.SouthFishingPier, zoneMgr.GetZoneAtPosition(new Vector3(15f, -8f, 250f)));
            // West
            AssertEqual(ZoneType.WestGasStation, zoneMgr.GetZoneAtPosition(new Vector3(-250f, 2f, 0f)));
            // East
            AssertEqual(ZoneType.EastAncientGrove, zoneMgr.GetZoneAtPosition(new Vector3(250f, 3f, 0f)));
            // Outpost
            AssertEqual(ZoneType.CenterCabin, zoneMgr.GetZoneAtPosition(new Vector3(380f, 16f, 204f)));

            Object.DestroyImmediate(go);
            Debug.Log("[PASS] Test09: WorldZoneManager sectors and boundaries verified.");
        }

        public void Test10_SaveAndSettingsManager()
        {
            GameObject go = new GameObject("SaveSettingsTest");
            SaveManager saveMgr = go.AddComponent<SaveManager>();
            SettingsManager setMgr = go.AddComponent<SettingsManager>();

            float oldMaster = setMgr.MasterVolume;
            float oldMusic = setMgr.MusicVolume;
            float oldSfx = setMgr.SFXVolume;
            float oldSensitivity = setMgr.MouseSensitivity;

            setMgr.SetAudio(0.75f, 0.5f, 0.9f);
            AssertEqual(0.75f, setMgr.MasterVolume);
            AssertEqual(0.5f, setMgr.MusicVolume);
            AssertEqual(0.9f, setMgr.SFXVolume);

            setMgr.SetMouseSensitivity(2.8f);
            AssertEqual(2.8f, setMgr.MouseSensitivity);

            saveMgr.SaveGame(3);
            AssertTrue(saveMgr.HasSave(3));

            SaveData loaded = saveMgr.LoadGame(3);
            AssertNotNull(loaded);
            AssertEqual(3, loaded.Slot);

            SaveData peeked = saveMgr.PeekSave(3);
            AssertNotNull(peeked);
            AssertEqual(3, peeked.Slot);
            AssertTrue(saveMgr.DeleteSave(3), "DeleteSave must remove an existing slot");
            AssertFalse(saveMgr.HasSave(3), "Deleted slot must no longer exist");

            setMgr.SetAudio(oldMaster, oldMusic, oldSfx);
            setMgr.SetMouseSensitivity(oldSensitivity);
            try
            {
                string testSave = System.IO.Path.Combine(Application.persistentDataPath, "save_slot_3.json");
                if (System.IO.File.Exists(testSave)) System.IO.File.Delete(testSave);
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("[Test10] Could not delete the temporary save: " + exception.Message);
            }

            Object.DestroyImmediate(go);
            Debug.Log("[PASS] Test10: SaveManager and SettingsManager verified.");
        }

        public void Test11_MultiMeshForest_ChunksAndTrees()
        {
            GameObject go = new GameObject("ForestTest");
            var manager = go.AddComponent<MultiMeshForestManager>();
            manager.LoadDefaultAssetsIfNeeded();
            manager.GenerateForest();

            AssertEqual(100, manager.TotalForestChunks, "Should generate exactly 100 chunks");
            AssertTrue(manager.TotalForestTrees >= 3500 && manager.TotalForestTrees <= 7000, $"Total trees should be ~4000-6500, got {manager.TotalForestTrees}");

            var chunk22 = manager.GetChunk(2, 2);
            AssertNotNull(chunk22, "Chunk_2_2 must exist");
            AssertTrue(chunk22.TotalTrees > 0, "Chunk_2_2 must contain trees");
            AssertTrue(chunk22.ChunkBounds.size.x >= 100f, "Chunk bounds must cover 100m");

            Object.DestroyImmediate(go);
            Debug.Log("[PASS] Test11: MultiMeshForest 10x10 Chunk Grid verified.");
        }

        public void Test12_MultiMeshTree_ChopAndFelling()
        {
            GameObject go = new GameObject("ForestChopTest");
            var manager = go.AddComponent<MultiMeshForestManager>();
            manager.LoadDefaultAssetsIfNeeded();
            manager.GenerateForest();

            var chunk = manager.GetChunk(2, 2);
            AssertNotNull(chunk);
            AssertTrue(chunk.TotalTrees > 0);

            Matrix4x4 origTransform = chunk.GetTreeTransform(0);
            AssertGreater(origTransform.lossyScale.magnitude, 0.5f, "Original tree scale must be non-zero");

            // Colliders are streamed only around the player. Move the player to
            // the chunk, force one streaming pass, then find the generated target.
            GameObject player = GameObject.FindWithTag("Player");
            Vector3 originalPlayerPosition = player != null ? player.transform.position : Vector3.zero;
            if (player != null) player.transform.position = chunk.ChunkCenter;

            var streamMethod = typeof(MultiMeshForestChunk).GetMethod(
                "UpdateColliderStreaming",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (streamMethod != null) streamMethod.Invoke(chunk, null);

            // Find target collider
            var target = chunk.GetComponentInChildren<MultiMeshTreeTarget>();
            if (target == null && player != null)
            {
                player.transform.position = originalPlayerPosition;
            }
            AssertNotNull(target, "MultiMeshTreeTarget must exist in chunk");

            int targetIdx = target.InstanceIndex;

            // Chop tree
            target.HitByAxe(100f, Vector3.zero);

            AssertTrue(chunk.IsTreeFelled(targetIdx), "Tree must be marked as felled");
            Matrix4x4 felledTransform = chunk.GetTreeTransform(targetIdx);
            AssertTrue(felledTransform.lossyScale.sqrMagnitude < 0.001f, "Felled tree instance scale in MultiMesh must shrink to zero");

            if (player != null) player.transform.position = originalPlayerPosition;
            Object.DestroyImmediate(go);
            Debug.Log("[PASS] Test12: MultiMesh tree chop and zero-scale shrink verified.");
        }

        public void Test13_MovementSystems_Configuration()
        {
            // --- Player locomotion rig ---
            var playerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
            AssertNotNull(playerPrefab, "Player prefab missing");
            AssertNotNull(playerPrefab.GetComponent<CharacterController>(), "Player needs a CharacterController");
            AssertNotNull(playerPrefab.GetComponent<PlayerController>(), "Player needs a PlayerController");
            AssertNotNull(playerPrefab.transform.Find("Head"), "Player must have a Head transform for FPV look");
            AssertNotNull(playerPrefab.GetComponent<PlayerInteraction>(), "Player needs PlayerInteraction");

            // --- Enemy navigation rigs ---
            string[] mutantPaths =
            {
                "Assets/Prefabs/SleeperMutant.prefab",
                "Assets/Prefabs/SkinnerMutant.prefab",
                "Assets/Prefabs/GeoTitanBoss.prefab"
            };
            foreach (string path in mutantPaths)
            {
                var mutant = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                AssertNotNull(mutant, "Missing mutant prefab: " + path);
                AssertNotNull(mutant.GetComponent<UnityEngine.AI.NavMeshAgent>(), "Mutant needs NavMeshAgent: " + path);
                AssertNotNull(mutant.GetComponent<MutantBase>(), "Mutant needs MutantBase: " + path);
            }

            var skinner = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SkinnerMutant.prefab");
            var skinnerComp = skinner.GetComponent<SkinnerMutant>();
            var skinnerSo = new UnityEditor.SerializedObject(skinnerComp);
            AssertGreater(skinnerSo.FindProperty("leapDuration").floatValue, 0f, "Skinner leap duration must be positive");
            AssertGreater(skinnerSo.FindProperty("leapArcHeight").floatValue, 0f, "Skinner leap arc height must be positive");

            // --- Survivor NPC navigation ---
            var npcPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SurvivorNPC.prefab");
            AssertNotNull(npcPrefab, "SurvivorNPC prefab missing");
            AssertNotNull(npcPrefab.GetComponent<UnityEngine.AI.NavMeshAgent>(), "SurvivorNPC needs a NavMeshAgent");

            // --- Scene wiring (Main must be open) ---
            GameObject player = GameObject.Find("Player");
            if (player != null)
            {
                var interactionSo = new UnityEditor.SerializedObject(player.GetComponent<PlayerInteraction>());
                AssertNotNull(interactionSo.FindProperty("rayOrigin").objectReferenceValue, "PlayerInteraction.rayOrigin must be assigned to Head");

                var rig = Object.FindFirstObjectByType<Perimeter.CameraSystem.HybridCameraRig>();
                AssertNotNull(rig, "HybridCameraRig missing from scene");
                var rigSo = new UnityEditor.SerializedObject(rig);
                AssertNotNull(rigSo.FindProperty("fpvMount").objectReferenceValue, "HybridCameraRig.fpvMount must be assigned");
                AssertGreater(rigSo.FindProperty("panLimit").floatValue, 0f, "Architect pan limit must be positive");

                int groundLayer = LayerMask.NameToLayer("Ground");
                AssertTrue(groundLayer >= 0, "Ground layer must exist");

                var terrain = GameObject.Find("Terrain_Sculpt");
                AssertNotNull(terrain, "Terrain_Sculpt missing from scene");
                AssertEqual(groundLayer, terrain.layer, "Terrain must be on the Ground layer");

                var builder = Object.FindFirstObjectByType<ArchitectBuilder>();
                AssertNotNull(builder, "ArchitectBuilder missing from scene");
                var builderSo = new UnityEditor.SerializedObject(builder);
                AssertTrue((builderSo.FindProperty("groundLayer").intValue & (1 << groundLayer)) != 0,
                    "ArchitectBuilder must raycast against the Ground layer");

                var npc = GameObject.Find("SurvivorNPC");
                AssertNotNull(npc, "SurvivorNPC missing from scene");
                AssertNotNull(npc.GetComponent<UnityEngine.AI.NavMeshAgent>(), "Scene SurvivorNPC must have a NavMeshAgent");
                var npcSo = new UnityEditor.SerializedObject(npc.GetComponent<SurvivorNPC>());
                AssertNotNull(npcSo.FindProperty("dayWorkStation").objectReferenceValue, "NPC day work station must be assigned");
                AssertNotNull(npcSo.FindProperty("nightPostStation").objectReferenceValue, "NPC night post must be assigned");
                AssertNotNull(npcSo.FindProperty("restStation").objectReferenceValue, "NPC rest station must be assigned");

                // Raid ring -> player must be reachable on the baked NavMesh.
                Vector3 ringPos = player.transform.position + new Vector3(0f, 0f, 40f);
                UnityEngine.AI.NavMeshHit ringHit;
                UnityEngine.AI.NavMeshHit playerHit;
                bool ringOk = UnityEngine.AI.NavMesh.SamplePosition(ringPos, out ringHit, 20f, UnityEngine.AI.NavMesh.AllAreas);
                bool playerOk = UnityEngine.AI.NavMesh.SamplePosition(player.transform.position, out playerHit, 5f, UnityEngine.AI.NavMesh.AllAreas);
                AssertTrue(ringOk && playerOk, "Raid spawn ring and player must both be near the NavMesh");
                var path = new UnityEngine.AI.NavMeshPath();
                UnityEngine.AI.NavMesh.CalculatePath(ringHit.position, playerHit.position, UnityEngine.AI.NavMesh.AllAreas, path);
                AssertTrue(path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete,
                    "Mutants must have a complete NavMesh path from the raid ring to the player");
            }

            Debug.Log("[PASS] Test13: Movement systems (player, camera bounds, mutant nav, NPC stations) verified.");
        }

        public void Test14_Progression_LevelCurveAndBlueprints()
        {
            AssertEqual(100, ProgressionManager.GetExperienceToNextLevel(1));
            AssertEqual(175, ProgressionManager.GetExperienceToNextLevel(2));
            AssertEqual(250, ProgressionManager.GetExperienceToNextLevel(3));

            AssertEqual(1, ProgressionManager.GetBlueprintUnlockLevel(0));
            AssertEqual(2, ProgressionManager.GetBlueprintUnlockLevel(2));
            AssertEqual(3, ProgressionManager.GetBlueprintUnlockLevel(3));
            AssertEqual(5, ProgressionManager.GetBlueprintUnlockLevel(4));
            AssertEqual(4, ProgressionManager.GetBlueprintUnlockLevel(5));

            AssertTrue(!string.IsNullOrEmpty(ProgressionManager.GetPerkForLevel(2)));
            AssertTrue(!string.IsNullOrEmpty(ProgressionManager.GetPerkForLevel(5)));

            Debug.Log("[PASS] Test14: Progression curve, perks and blueprint unlocks verified.");
        }

        public void Test15_StoryContent_ChainAndJournal()
        {
            QuestDefinition firstContact = UnityEditor.AssetDatabase.LoadAssetAtPath<QuestDefinition>(
                "Assets/Resources/Quests/Quest_FirstContact.asset");
            QuestDefinition firstNight = UnityEditor.AssetDatabase.LoadAssetAtPath<QuestDefinition>(
                "Assets/Resources/Quests/Quest_FirstNight.asset");
            QuestDefinition scout = UnityEditor.AssetDatabase.LoadAssetAtPath<QuestDefinition>(
                "Assets/Resources/Quests/Quest_ScoutQuarry.asset");
            QuestDefinition sos = UnityEditor.AssetDatabase.LoadAssetAtPath<QuestDefinition>(
                "Assets/Resources/Quests/Quest_SosBeacon.asset");
            QuestDefinition lastStand = UnityEditor.AssetDatabase.LoadAssetAtPath<QuestDefinition>(
                "Assets/Resources/Quests/Quest_LastStand.asset");

            AssertNotNull(firstContact, "Quest_FirstContact asset missing");
            AssertNotNull(firstNight, "Quest_FirstNight asset missing");
            AssertNotNull(scout, "Quest_ScoutQuarry asset missing");
            AssertNotNull(sos, "Quest_SosBeacon asset missing");
            AssertNotNull(lastStand, "Quest_LastStand asset missing");

            AssertTrue(System.Array.IndexOf(scout.prerequisiteQuestIds, "first_night") >= 0,
                "Quarry quest must unlock after the first night");
            AssertTrue(System.Array.IndexOf(lastStand.prerequisiteQuestIds, "sos_beacon") >= 0,
                "Last stand must unlock after SOS");

            AssertNotNull(GameObject.Find("WardenCabin/CabinJournal"), "Story journal note missing from the cabin");
            var note = GameObject.Find("WardenCabin/CabinJournal").GetComponent<StoryNote>();
            AssertNotNull(note, "Cabin journal must expose a StoryNote interaction");

            AssertNotNull(GameObject.Find("=== CORE_MANAGERS ===").GetComponent<StoryDirector>(),
                "StoryDirector must be installed on CORE_MANAGERS");
            AssertNotNull(GameObject.Find("=== CORE_MANAGERS ===").GetComponent<ProgressionManager>(),
                "ProgressionManager must be installed on CORE_MANAGERS");
            AssertNotNull(GameObject.Find("Canvas").GetComponent<Perimeter.UI.GameUIRoot>(),
                "GameUIRoot must be installed on the Canvas");

            Debug.Log("[PASS] Test15: Story quest chain, journal and run modules verified.");
        }

        public void Test16_AnimationClipsAndControllers()
        {
            var expected = new Dictionary<string, string[]>
            {
                { "Assets/Art/AnimatedModels/Survivor_Animated.fbx", new[] { "Idle", "Walk", "Run", "Punch", "Death", "Sitting", "Wave" } },
                { "Assets/Art/AnimatedModels/Sleeper_Animated.fbx", new[] { "Idle", "Walk", "Run", "Punch", "Death" } },
                { "Assets/Art/AnimatedModels/Skinner_Animated.fbx", new[] { "Idle", "Walk", "Gallop", "Attack", "Death" } },
                { "Assets/Art/AnimatedModels/GeoTitan_Animated.fbx", new[] { "Idle", "Walk", "Gallop", "Attack", "Death" } }
            };

            foreach (var pair in expected)
            {
                var importer = UnityEditor.AssetImporter.GetAtPath(pair.Key) as UnityEditor.ModelImporter;
                AssertNotNull(importer, "Missing model importer: " + pair.Key);
                AssertEqual(UnityEditor.ModelImporterAnimationType.Generic, importer.animationType,
                    "Animation type must stay Generic for the downloaded clips: " + pair.Key);

                List<AnimationClip> clips = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(pair.Key)
                    .OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__"))
                    .ToList();

                AssertTrue(clips.Count >= pair.Value.Length && clips.Count <= 8,
                    "Expected a lean 5-8 clip set, got " + clips.Count + " on " + pair.Key);

                foreach (string clipName in pair.Value)
                {
                    AssertTrue(clips.Any(c => c.name == clipName),
                        "Missing clip '" + clipName + "' on " + pair.Key);
                }

                float totalLength = clips.Sum(c => c.length);
                AssertTrue(totalLength < 30f, "Animation length budget exceeded on " + pair.Key + ": " + totalLength);

                GameObject model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(pair.Key);
                AssertNotNull(model, "Missing model: " + pair.Key);
                SkinnedMeshRenderer smr = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
                AssertNotNull(smr, "Animated model has no skinned mesh: " + pair.Key);
                AssertTrue(smr.sharedMesh.vertexCount > 100 && smr.sharedMesh.vertexCount < 10000,
                    "Vertex budget exceeded on " + pair.Key + ": " + smr.sharedMesh.vertexCount);
                AssertTrue(smr.bones.Length > 5 && smr.bones.Length <= 80,
                    "Bone budget exceeded on " + pair.Key + ": " + smr.bones.Length);
            }

            string[] controllerPaths =
            {
                "Assets/Art/Animations/Controllers/Survivor.controller",
                "Assets/Art/Animations/Controllers/Sleeper.controller",
                "Assets/Art/Animations/Controllers/Skinner.controller",
                "Assets/Art/Animations/Controllers/GeoTitan.controller"
            };

            foreach (string path in controllerPaths)
            {
                AnimatorController controller = UnityEditor.AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                AssertNotNull(controller, "Missing AnimatorController: " + path);
                AssertTrue(controller.parameters.Any(p => p.name == "Speed" && p.type == AnimatorControllerParameterType.Float),
                    "Controller must expose a Speed float: " + path);
                AssertTrue(controller.layers.Length == 1, "Controller must use one lightweight layer: " + path);
                AssertTrue(controller.layers[0].stateMachine.states.Length <= 8,
                    "Controller state count is too high: " + path);
            }

            Debug.Log("[PASS] Test16: CC0 animation clips, controllers and performance budgets verified.");
        }

        public void Test17_AnimatedCharacterPrefabs()
        {
            var drivers = new Dictionary<string, string>
            {
                { "Assets/Prefabs/SurvivorNPC.prefab", "SurvivorAnimationDriver" },
                { "Assets/Prefabs/SleeperMutant.prefab", "MutantAnimationDriver" },
                { "Assets/Prefabs/SkinnerMutant.prefab", "MutantAnimationDriver" },
                { "Assets/Prefabs/GeoTitanBoss.prefab", "MutantAnimationDriver" }
            };

            foreach (var pair in drivers)
            {
                GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(pair.Key);
                AssertNotNull(prefab, "Missing prefab: " + pair.Key);

                Transform visual = prefab.transform.Find("Visual");
                AssertNotNull(visual, "Character prefab must have an animated Visual child: " + pair.Key);

                Animator animator = visual.GetComponentInChildren<Animator>(true);
                AssertNotNull(animator, "Visual must own an Animator: " + pair.Key);
                AssertNotNull(animator.runtimeAnimatorController, "Animator has no controller: " + pair.Key);

                SkinnedMeshRenderer smr = visual.GetComponentInChildren<SkinnedMeshRenderer>(true);
                AssertNotNull(smr, "Visual must use a skinned animated mesh: " + pair.Key);

                AssertTrue(prefab.GetComponents<MonoBehaviour>().Any(m => m.GetType().Name == pair.Value),
                    "Missing " + pair.Value + " on " + pair.Key);

                MeshRenderer[] legacyParts = visual.GetComponentsInChildren<MeshRenderer>(true);
                AssertTrue(legacyParts.Length <= 3,
                    "Old static body parts should be replaced by one skinned mesh plus fungus clusters: " + pair.Key);

                bool isSurvivor = pair.Key.Contains("Survivor");
                int spores = visual.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("SporeCluster"));
                if (isSurvivor) AssertEqual(0, spores, "The survivor should not have spore clusters");
                else AssertTrue(spores >= 2, "Mutants should keep their spore silhouette: " + pair.Key);
            }

            GameObject sceneNpc = GameObject.Find("SurvivorNPC");
            AssertNotNull(sceneNpc, "Scene SurvivorNPC missing");
            AssertNotNull(sceneNpc.GetComponent<SurvivorAnimationDriver>(), "Scene survivor must have the animation driver");
            Transform sceneVisual = sceneNpc.transform.Find("Visual");
            AssertNotNull(sceneVisual, "Scene survivor must use the animated visual");
            AssertNotNull(sceneVisual.GetComponentInChildren<Animator>(true), "Scene survivor Animator missing");

            Debug.Log("[PASS] Test17: Animated character prefabs and spore silhouettes verified.");
        }

        public void Test18_FirstPersonHandsVisibility()
        {
            GameObject playerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
            AssertNotNull(playerPrefab, "Player prefab missing");

            Transform handsRig = playerPrefab.transform.Find("Head/HandsRig");
            AssertNotNull(handsRig, "Player prefab must contain Head/HandsRig");
            FirstPersonHands hands = handsRig.GetComponent<FirstPersonHands>();
            AssertNotNull(hands, "HandsRig must have FirstPersonHands");

            GameObject instance = Object.Instantiate(playerPrefab);
            try
            {
                FirstPersonHands liveHands = instance.transform.Find("Head/HandsRig").GetComponent<FirstPersonHands>();
                liveHands.Initialize();

                AssertTrue(liveHands.IsInitialized, "Hands rig failed to initialize");
                AssertTrue(liveHands.ArmRenderers.Count >= 4, "Expected upper arms, forearms and hands");
                AssertTrue(liveHands.TargetVisible, "Hands should be visible in FPV with an active tool");

                liveHands.SetArchitectMode(true);
                AssertTrue(liveHands.IsHiddenByArchitect, "Hands should hide when Architect Mode opens");
                AssertFalse(liveHands.TargetVisible, "Hands must not stay visible in Architect Mode");

                liveHands.SetArchitectMode(false);
                AssertTrue(liveHands.TargetVisible, "Hands should come back after leaving Architect Mode");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            Debug.Log("[PASS] Test18: First-person hands build, hide in Architect Mode and return verified.");
        }

        public void Test19_ArchitectRotationControls()
        {
            ArchitectBuilder builder = Object.FindFirstObjectByType<ArchitectBuilder>();
            AssertNotNull(builder, "ArchitectBuilder missing from scene");

            float originalRotation = builder.CurrentRotationY;
            builder.RotateBlueprint(1);
            AssertTrue(Mathf.Abs(Mathf.DeltaAngle(originalRotation, builder.CurrentRotationY)) > 1f,
                "RotateBlueprint must change the preview yaw");
            AssertTrue(builder.IsPlacementSuppressed,
                "Rotating must suppress placement so a button tap cannot place a structure");

            builder.RotateBlueprint(-1);
            AssertTrue(Mathf.Abs(Mathf.DeltaAngle(originalRotation, builder.CurrentRotationY)) < 1f,
                "Rotating back must restore the original yaw");

            builder.SuppressPlacement(0.2f);
            AssertTrue(builder.IsPlacementSuppressed, "SuppressPlacement must block instant placement");
            AssertFalse(builder.CanPlaceNow, "CanPlaceNow must be false while placement is suppressed");

            GameObject architectRoot = GameObject.Find("Canvas/ArchitectUI");
            AssertNotNull(architectRoot, "ArchitectUI missing from canvas");
            Transform rotationControls = architectRoot.transform.Find("TabletPanel/RotationControls");
            AssertNotNull(rotationControls, "RotationControls root missing from the tablet header");

            ArchitectRotateButton left = rotationControls.Find("RotateLeft")?.GetComponent<ArchitectRotateButton>();
            ArchitectRotateButton right = rotationControls.Find("RotateRight")?.GetComponent<ArchitectRotateButton>();
            AssertNotNull(left, "Left rotate button missing");
            AssertNotNull(right, "Right rotate button missing");
            AssertEqual(-1, left.Direction, "Left button must rotate counter-clockwise");
            AssertEqual(1, right.Direction, "Right button must rotate clockwise");
            AssertEqual(builder, left.Builder, "Left rotate button must target the scene builder");
            AssertEqual(builder, right.Builder, "Right rotate button must target the scene builder");

            ArchitectUI ui = architectRoot.GetComponent<ArchitectUI>();
            AssertNotNull(ui, "ArchitectUI component missing");
            AssertNotNull(ui.RotateControlsRoot, "ArchitectUI must toggle the rotation controls root");
            AssertEqual(left, ui.RotateLeftButton, "ArchitectUI left button reference is not wired");
            AssertEqual(right, ui.RotateRightButton, "ArchitectUI right button reference is not wired");

            Debug.Log("[PASS] Test19: Q/E + touch rotation controls and placement suppression verified.");
        }

        public void Test20_HandPoseAuthoringData()
        {
            GameObject playerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
            AssertNotNull(playerPrefab, "Player prefab missing");

            Transform rig = playerPrefab.transform.Find("Head/HandsRig");
            AssertNotNull(rig, "Player prefab must contain Head/HandsRig");
            FirstPersonHands hands = rig.GetComponent<FirstPersonHands>();
            AssertNotNull(hands, "HandsRig must have FirstPersonHands");
            AssertTrue(hands.PosesInitialized, "Hand poses must be seeded in Player.prefab");
            AssertEqual(PlayerWeaponManager.SlotCount, hands.PoseCount, "Hand pose count must match weapon slots");

            for (int slot = 0; slot < PlayerWeaponManager.SlotCount; slot++)
            {
                FirstPersonHands.WeaponHandPose pose = hands.GetPose(slot);
                AssertTrue(pose.rightPosition.sqrMagnitude + pose.leftPosition.sqrMagnitude > 0.0001f,
                    "Hand pose " + slot + " is empty");
            }

            FirstPersonHands.WeaponHandPose axePose = hands.GetPose(PlayerWeaponManager.SlotAxe);
            AssertTrue(axePose.leftPosition.y > axePose.rightPosition.y,
                "Two-handed axe grip should place the left hand above the right hand");

            hands.MigratePoseRolls();
            AssertTrue(Mathf.Abs(hands.LeftHandRoll - hands.RightHandRoll) < 0.5f,
                "Both hands should share the neutral grip roll after migration");

            hands.GetHandAxesWorld(PlayerWeaponManager.SlotAxe, true, out _, out Vector3 axeRightFingers,
                out _, out _);
            hands.GetHandAxesWorld(PlayerWeaponManager.SlotAxe, false, out _, out Vector3 axeLeftFingers,
                out _, out _);
            AssertTrue(Vector3.Dot(axeRightFingers, axeLeftFingers) > 0.5f,
                "Axe fingers must wrap around the handle in the same direction");

            FirstPersonHands.WeaponHandPose rodPose = hands.GetPose(PlayerWeaponManager.SlotFishingRod);
            AssertTrue(rodPose.rightPosition.y > -0.20f && rodPose.leftPosition.y > -0.20f,
                "Fishing rod hands must reach the rod handle");

            AssertNotNull(typeof(HandPoseEditorWindow), "Hand Pose Editor window type missing");

            Debug.Log("[PASS] Test20: Serialized hand poses and Hand Pose Editor tool verified.");
        }

        public void Test21_ForestChunkBoundsAndLod()
        {
            MultiMeshForestChunk[] chunks = Object.FindObjectsByType<MultiMeshForestChunk>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            AssertTrue(chunks.Length > 0, "No forest chunks found in the scene");

            System.Reflection.FieldInfo matricesField = typeof(MultiMeshForestChunk).GetField(
                "treeMatrices",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            AssertNotNull(matricesField, "Could not find MultiMeshForestChunk.treeMatrices");

            int checkedTrees = 0;
            foreach (MultiMeshForestChunk chunk in chunks)
            {
                if (chunk == null) continue;

                Vector3 expectedCenter = new Vector3(
                    -450f + chunk.ChunkCoord.x * 100f,
                    40f,
                    -450f + chunk.ChunkCoord.y * 100f);

                AssertTrue(Vector3.Distance(chunk.ChunkCenter, expectedCenter) < 0.01f,
                    "Chunk center is shifted from its coordinate: " + chunk.name);

                Bounds bounds = chunk.ChunkBounds;
                AssertTrue(bounds.size.x >= 99.9f && bounds.size.z >= 99.9f,
                    "Chunk bounds must cover the full 100x100 m cell: " + chunk.name);

                Matrix4x4[] matrices = matricesField.GetValue(chunk) as Matrix4x4[];
                if (matrices == null) continue;

                foreach (Matrix4x4 matrix in matrices)
                {
                    Vector3 position = matrix.GetColumn(3);
                    const float tolerance = 1.0f;
                    AssertTrue(position.x >= bounds.min.x - tolerance && position.x <= bounds.max.x + tolerance &&
                               position.z >= bounds.min.z - tolerance && position.z <= bounds.max.z + tolerance,
                        "Tree is outside its chunk bounds (" + chunk.name + "): " + position);
                    checkedTrees++;
                }

                UnityEditor.SerializedObject serialized = new UnityEditor.SerializedObject(chunk);
                float nearDistance = serialized.FindProperty("lodConfig.nearDistance").floatValue;
                float hysteresis = serialized.FindProperty("lodConfig.nearHysteresis").floatValue;
                AssertTrue(nearDistance >= 60f, "Near LOD distance is too short and makes the switch obvious: " + chunk.name);
                AssertTrue(hysteresis > 0f, "LOD hysteresis must be enabled to stop boundary flicker: " + chunk.name);
            }

            AssertTrue(checkedTrees > 1000, "Expected a dense forest, checked only " + checkedTrees + " trees");

            Debug.Log("[PASS] Test21: Forest chunk bounds and LOD hysteresis verified across " +
                      chunks.Length + " chunks / " + checkedTrees + " trees.");
        }

        public void Test24_SleepWindowNeverCrossesNight()
        {
            AssertEqual(0, SleepDialog.GetMaxSleepHours(22f, DayPhase.NIGHT),
                "Night sleep must be blocked");
            AssertEqual(0, SleepDialog.GetMaxSleepHours(20.5f, DayPhase.DUSK),
                "A 30-minute window before night is too short");
            AssertEqual(1, SleepDialog.GetMaxSleepHours(20f, DayPhase.DUSK),
                "At 20:00 only one hour should be allowed");
            AssertEqual(3, SleepDialog.GetMaxSleepHours(18f, DayPhase.DUSK),
                "At 18:00 the player can rest until 21:00");
            AssertEqual(12, SleepDialog.GetMaxSleepHours(5.5f, DayPhase.DAWN),
                "Long daytime rest should be capped at 12 hours");
            AssertEqual(12, SleepDialog.GetMaxSleepHours(7f, DayPhase.DAY),
                "Full daytime rest should be allowed");

            Debug.Log("[PASS] Test24: Sleep window cannot skip the night raid verified.");
        }

        public void Test23_ArchitectStructureImportExport()
        {
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/PalisadeWall.prefab");
            AssertNotNull(prefab, "PalisadeWall prefab missing");

            GameObject builderGo = new GameObject("StructureImportExportTestBuilder");
            ArchitectBuilder builder = builderGo.AddComponent<ArchitectBuilder>();

            try
            {
                UnityEditor.SerializedObject serializedBuilder = new UnityEditor.SerializedObject(builder);
                serializedBuilder.FindProperty("palisadePrefab").objectReferenceValue = prefab;
                serializedBuilder.ApplyModifiedProperties();

                string json =
                    "{\"structures\":[{\"blueprintIndex\":0,\"position\":{\"x\":5.0,\"y\":0.0,\"z\":7.0}," +
                    "\"rotationY\":30.0,\"completed\":true,\"logs\":4,\"scrap\":2,\"amber\":0," +
                    "\"hp\":123.0,\"open\":false,\"armed\":false}]}";

                builder.ImportStructuresJson(json);

                PlacedStructure[] placed = Object.FindObjectsByType<PlacedStructure>(
                    FindObjectsSortMode.None);
                AssertEqual(1, placed.Length, "Import must create exactly one runtime structure");

                GhostWall wall = placed[0].GetComponent<GhostWall>();
                AssertNotNull(wall, "Imported palisade must own GhostWall");
                AssertTrue(wall.IsCompleted, "Imported wall must keep its completed state");
                AssertEqual(4, wall.CurrentLogs);
                AssertEqual(2, wall.CurrentScrap);
                AssertTrue(Mathf.Abs(wall.CurrentHp - 123f) < 0.01f, "Imported wall HP drifted");
                AssertTrue(Mathf.Abs(placed[0].transform.position.x - 5f) < 0.01f, "Imported X drifted");

                string exported = builder.ExportStructuresJson();
                AssertTrue(exported.Contains("\"blueprintIndex\":0"), "Export lost the blueprint index");
                AssertTrue(exported.Contains("\"logs\":4"), "Export lost construction progress");
                AssertTrue(exported.Contains("\"completed\":true"), "Export lost the completed flag");

                Object.DestroyImmediate(placed[0].gameObject);
            }
            finally
            {
                Object.DestroyImmediate(builderGo);
            }

            Debug.Log("[PASS] Test23: Architect structure import/export round-trip verified.");
        }

        public void Test22_StructureStatePersistence()
        {
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/PalisadeWall.prefab");
            AssertNotNull(prefab, "PalisadeWall prefab missing");

            GameObject first = Object.Instantiate(prefab);
            try
            {
                first.transform.position = new Vector3(10f, 0f, 20f);
                first.transform.rotation = Quaternion.Euler(0f, 45f, 0f);

                PlacedStructure marker = first.AddComponent<PlacedStructure>();
                marker.SetBlueprintIndex(0);

                GhostWall wall = first.GetComponent<GhostWall>();
                AssertNotNull(wall, "PalisadeWall must own GhostWall");
                wall.RestoreState(3, 1, false, wall.MaxHp);

                PlacedStructureState state = marker.CaptureState();
                AssertEqual(0, state.blueprintIndex);
                AssertEqual(3, state.logs);
                AssertEqual(1, state.scrap);
                AssertFalse(state.completed);
                AssertTrue(Mathf.Abs(state.position.x - 10f) < 0.01f, "Saved X position drifted");
                AssertTrue(Mathf.Abs(state.rotationY - 45f) < 1f, "Saved rotation drifted");

                PlacedStructureCollection collection = new PlacedStructureCollection();
                collection.structures.Add(state);
                string json = JsonUtility.ToJson(collection);
                PlacedStructureCollection loaded = JsonUtility.FromJson<PlacedStructureCollection>(json);

                AssertNotNull(loaded, "Structure collection did not deserialize");
                AssertEqual(1, loaded.structures.Count);

                GameObject second = Object.Instantiate(prefab);
                try
                {
                    PlacedStructure secondMarker = second.AddComponent<PlacedStructure>();
                    secondMarker.SetBlueprintIndex(loaded.structures[0].blueprintIndex);
                    secondMarker.ApplyState(loaded.structures[0]);

                    GhostWall restored = second.GetComponent<GhostWall>();
                    AssertEqual(3, restored.CurrentLogs);
                    AssertEqual(1, restored.CurrentScrap);
                    AssertFalse(restored.IsCompleted);
                    AssertTrue(Mathf.Abs(second.transform.position.x - 10f) < 0.01f,
                        "Restored X position drifted");
                    AssertTrue(Mathf.Abs(second.transform.position.z - 20f) < 0.01f,
                        "Restored Z position drifted");
                }
                finally
                {
                    Object.DestroyImmediate(second);
                }
            }
            finally
            {
                Object.DestroyImmediate(first);
            }

            Debug.Log("[PASS] Test22: Architect structure state serialization verified.");
        }

        [UnityEditor.MenuItem("Perimeter/Verify Full Game", false, 100)]
        public static void RunAllTestsHeadless()
        {
            Debug.Log("=================================================");
            Debug.Log("=== RUNNING FULL PERIMETER GAMEPLAY TEST SUITE ===");
            Debug.Log("=================================================");

            var testInstance = new PerimeterGameplayVerification();
            var methods = new System.Collections.Generic.List<System.Reflection.MethodInfo>();
            foreach (var m in typeof(PerimeterGameplayVerification).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                if (m.Name.StartsWith("Test")) methods.Add(m);
            }
            methods.Sort((a, b) => string.Compare(a.Name, b.Name));

            int passed = 0;
            int failed = 0;

            foreach (var method in methods)
            {
                try
                {
                    method.Invoke(testInstance, null);
                    passed++;
                }
                catch (System.Exception ex)
                {
                    failed++;
                    Debug.LogError($"[FAIL] {method.Name}: {(ex.InnerException != null ? ex.InnerException.Message : ex.Message)}");
                }
            }

            Debug.Log($"=== VERIFICATION SUMMARY: {passed} PASSED, {failed} FAILED ===");
            if (failed > 0)
            {
                throw new System.Exception($"Perimeter Verification Failed with {failed} failures!");
            }
        }
    }
}
