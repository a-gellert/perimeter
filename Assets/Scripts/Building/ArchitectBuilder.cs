using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Perimeter.Core;
using Perimeter.Mobile;

namespace Perimeter.Building
{
    /// <summary>
    /// Handles top-down blueprint placement during Architect Mode.
    /// Supports grid snapping, 10-degree rotation on [R], selection keys [1-6],
    /// build-zone validation, overlap checks, and coloured placement previews.
    /// Ported directly from Godot's ArchitectBuilder.
    /// </summary>
    public class ArchitectBuilder : MonoBehaviour
    {
        [Header("Blueprint Prefabs")]
        [SerializeField] private GameObject palisadePrefab;
        [SerializeField] private GameObject gatePrefab;
        [SerializeField] private GameObject watchtowerPrefab;
        [SerializeField] private GameObject spotlightPrefab;
        [SerializeField] private GameObject barracksPrefab;
        [SerializeField] private GameObject bearTrapPrefab;

        [Header("Grid & Placement")]
        [SerializeField] private float gridSize = 2.5f;
        [SerializeField] private LayerMask groundLayer = 1 << 12; // Ground
        [SerializeField] private LayerMask obstructionLayers = 1 | (1 << 6) | (1 << 7) | (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11);
        [SerializeField] [Range(0.5f, 1f)] private float footprintClearance = 0.9f;
        [SerializeField] private float maxPlacementDistance = 300f;

        [Header("Preview Tint")]
        [SerializeField] private Color validPreviewColor = new Color(0.25f, 1f, 0.35f, 0.65f);
        [SerializeField] private Color invalidPreviewColor = new Color(1f, 0.22f, 0.2f, 0.65f);

        private const int BlueprintTotal = 6;

        private static readonly string[] BlueprintNames =
        {
            "Частокол",
            "Укреплённые ворота",
            "Смотровая вышка",
            "Янтарный УФ-прожектор",
            "Барак выживших",
            "Медвежий капкан"
        };

        private static readonly string[] BlueprintDescriptions =
        {
            "Базовая секция периметра. Дёшево и быстро.",
            "Проход в лагерь с тяжёлым засовом.",
            "Высокая наблюдательная площадка для часового.",
            "Выжигает и замедляет ночных мутантов в конусе.",
            "Укрытие для выживших и ускоренный отдых.",
            "Останавливает мутанта и наносит ему урон."
        };

        private static readonly int[] LogCosts = { 4, 6, 8, 0, 10, 0 };
        private static readonly int[] ScrapCosts = { 2, 4, 3, 3, 5, 2 };
        private static readonly int[] AmberCosts = { 0, 0, 0, 1, 0, 0 };

        // Most structures are paid for while their ghost is constructed.
        // The bear trap is immediately active, so its cost is paid on placement.
        private static readonly bool[] CostPaidOnPlace = { false, false, false, false, false, true };

        private static readonly int PreviewBaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int PreviewColorId = Shader.PropertyToID("_Color");

        private sealed class StructureFootprint
        {
            public GameObject Root;
            public Bounds Bounds;
        }

        private readonly List<StructureFootprint> knownStructures = new List<StructureFootprint>();

        private GameObject previewInstance;
        private GameObject previewPrefab;
        private Renderer[] previewRenderers;
        private MaterialPropertyBlock previewBlock;
        private int selectedIndex = 0; // 0 = Palisade, 1 = Gate, 2 = Tower, 3 = Spotlight, 4 = Barracks, 5 = BearTrap
        private float currentRotationY = 0f;
        private bool isArchitectActive = false;
        private bool placementValid = false;
        private string placementStatus = string.Empty;
        private float placementSuppressedUntil = 0f;
        private float nextRotateRepeatTime = 0f;
        private bool hasLastGroundPoint = false;
        private Vector3 lastGroundPoint = Vector3.zero;

        public int SelectedIndex => selectedIndex;
        public int BlueprintCount => BlueprintTotal;
        public bool IsPlacementValid => placementValid;
        public string PlacementStatus => placementStatus;
        public float CurrentRotationY => currentRotationY;

        /// <summary>
        /// True for a short window after a rotate key/button press. This keeps
        /// a UI tap from leaking through as a world placement click.
        /// </summary>
        public bool IsPlacementSuppressed => Time.unscaledTime < placementSuppressedUntil;

        /// <summary>Single source of truth used by the click-to-place path.</summary>
        public bool CanPlaceNow => !IsPlacementSuppressed && !IsPointerOverUI();

        private void Awake()
        {
            if (groundLayer.value == 0) groundLayer = 1 << 12;
            if (obstructionLayers.value == 0)
            {
                obstructionLayers = 1 | (1 << 6) | (1 << 7) | (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnCameraModeChanged += HandleCameraModeChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnCameraModeChanged -= HandleCameraModeChanged;
            DestroyPreview();
        }

        private void HandleCameraModeChanged(CameraMode mode)
        {
            isArchitectActive = (mode == CameraMode.ARCHITECT);
            if (!isArchitectActive)
            {
                DestroyPreview();
                placementValid = false;
                placementStatus = string.Empty;
                hasLastGroundPoint = false;
                placementSuppressedUntil = 0f;
            }
            else
            {
                hasLastGroundPoint = false;
                RefreshKnownStructures();
            }
        }

        private void Update()
        {
            if (!isArchitectActive || Time.timeScale <= 0f) return;

            if (PerimeterInput.IsMobile)
            {
                // Touch tablets use the on-screen blueprint strip, rotation
                // buttons and the separate ПОСТАВИТЬ action; no keyboard or
                // mouse fallback is allowed on mobile.
                UpdatePreview();
                return;
            }

            // Blueprint selection keys [1-6]
            if (Input.GetKeyDown(KeyCode.Alpha1)) SelectBlueprint(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SelectBlueprint(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SelectBlueprint(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) SelectBlueprint(3);
            if (Input.GetKeyDown(KeyCode.Alpha5)) SelectBlueprint(4);
            if (Input.GetKeyDown(KeyCode.Alpha6)) SelectBlueprint(5);

            // Rotate the blueprint with Q/E (desktop) or the on-screen buttons.
            // [R] stays available as a single-key alternative.
            if (Input.GetKeyDown(KeyCode.Q))
            {
                RotateBlueprint(-1);
                nextRotateRepeatTime = Time.unscaledTime + 0.42f;
            }
            else if (Input.GetKey(KeyCode.Q) && Time.unscaledTime >= nextRotateRepeatTime)
            {
                RotateBlueprint(-1);
                nextRotateRepeatTime = Time.unscaledTime + 0.18f;
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                RotateBlueprint(1);
                nextRotateRepeatTime = Time.unscaledTime + 0.42f;
            }
            else if (Input.GetKey(KeyCode.E) && Time.unscaledTime >= nextRotateRepeatTime)
            {
                RotateBlueprint(1);
                nextRotateRepeatTime = Time.unscaledTime + 0.18f;
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                RotateBlueprint(1);
            }

            // Right click is a quick way back to the first-person view.
            if (Input.GetMouseButtonDown(1))
            {
                GameEvents.TriggerRequestModeSwitch(CameraMode.FPV);
                return;
            }

            UpdatePreview();

            // Place on Left Click, but never through the tablet UI or on the
            // frame immediately following a rotate-button press.
            if (Input.GetMouseButtonDown(0) && CanPlaceNow)
            {
                PlaceCurrentBlueprint();
            }
        }

        /// <summary>
        /// Rotates the current blueprint preview. Called by Q/E, R and the
        /// mobile on-screen rotation buttons.
        /// </summary>
        public void RotateBlueprint(int direction)
        {
            if (direction == 0) return;

            currentRotationY = Mathf.Repeat(currentRotationY + Mathf.Sign(direction) * 10f, 360f);
            SuppressPlacement(0.22f);

            if (previewInstance != null)
            {
                UpdatePreview();
            }
        }

        /// <summary>
        /// Blocks world placement for the given number of unscaled seconds.
        /// The rotate buttons call this so releasing a button cannot place a
        /// structure under the same pointer/finger.
        /// </summary>
        public void SuppressPlacement(float seconds)
        {
            if (seconds <= 0f) return;
            placementSuppressedUntil = Mathf.Max(placementSuppressedUntil, Time.unscaledTime + seconds);
        }

        public void SelectBlueprint(int index)
        {
            index = Mathf.Clamp(index, 0, BlueprintTotal - 1);
            if (selectedIndex == index && previewInstance != null) return;

            selectedIndex = index;
            DestroyPreview();
            placementValid = false;
            placementStatus = "Наведите курсор на землю";
        }

        public GameObject GetSelectedPrefab()
        {
            return GetBlueprintPrefab(selectedIndex);
        }

        public GameObject GetBlueprintPrefab(int index)
        {
            switch (index)
            {
                case 0: return palisadePrefab;
                case 1: return gatePrefab;
                case 2: return watchtowerPrefab;
                case 3: return spotlightPrefab;
                case 4: return barracksPrefab;
                case 5: return bearTrapPrefab;
                default: return palisadePrefab;
            }
        }

        public string GetBlueprintName(int index)
        {
            index = Mathf.Clamp(index, 0, BlueprintTotal - 1);
            return BlueprintNames[index];
        }

        public string GetBlueprintDescription(int index)
        {
            index = Mathf.Clamp(index, 0, BlueprintTotal - 1);
            return BlueprintDescriptions[index];
        }

        public string GetBlueprintCostText(int index)
        {
            index = Mathf.Clamp(index, 0, BlueprintTotal - 1);

            List<string> parts = new List<string>();
            if (LogCosts[index] > 0) parts.Add($"{LogCosts[index]} бр.");
            if (ScrapCosts[index] > 0) parts.Add($"{ScrapCosts[index]} металла");
            if (AmberCosts[index] > 0) parts.Add(AmberCosts[index] == 1 ? "1 янтарь" : $"{AmberCosts[index]} янтаря");

            return parts.Count > 0 ? string.Join(" · ", parts) : "Бесплатно";
        }

        public string GetBlueprintCostDescription(int index)
        {
            return $"{GetBlueprintName(index)}: {GetBlueprintCostText(index)}";
        }

        public bool IsBlueprintUnlocked(int index)
        {
            index = Mathf.Clamp(index, 0, BlueprintTotal - 1);
            return ProgressionManager.Instance == null || ProgressionManager.Instance.IsBlueprintUnlocked(index);
        }

        public bool CanAffordBlueprint(int index)
        {
            index = Mathf.Clamp(index, 0, BlueprintTotal - 1);
            if (EconomyManager.Instance == null) return true;

            int availableLogs = EconomyManager.Instance.BaseLogs + EconomyManager.Instance.PlayerLogs;
            return availableLogs >= LogCosts[index]
                && EconomyManager.Instance.BaseScrap >= ScrapCosts[index]
                && EconomyManager.Instance.BaseAmber >= AmberCosts[index];
        }

        private bool TryConsumeImmediateCost(int index)
        {
            if (EconomyManager.Instance == null) return true;

            if (EconomyManager.Instance.BaseScrap < ScrapCosts[index] ||
                EconomyManager.Instance.BaseAmber < AmberCosts[index])
            {
                return false;
            }

            if (ScrapCosts[index] > 0 &&
                !EconomyManager.Instance.ConsumeResource(ResourceType.Scrap, ScrapCosts[index]))
            {
                return false;
            }

            if (AmberCosts[index] > 0 &&
                !EconomyManager.Instance.ConsumeResource(ResourceType.TectonicAmber, AmberCosts[index]))
            {
                return false;
            }

            return true;
        }

        private void UpdatePreview()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                HidePreview("Камера не найдена");
                return;
            }

            Quaternion rotation = Quaternion.Euler(0f, currentRotationY, 0f);

            // While the pointer is over the tablet (or a mobile rotate button)
            // keep the ghost at its last ground position. This lets Q/E and the
            // touch buttons show their rotation without placing through the UI.
            if (IsPointerOverUI())
            {
                if (hasLastGroundPoint)
                {
                    ShowPreviewAt(lastGroundPoint, rotation);
                }
                else
                {
                    HidePreview("Курсор над планшетом");
                }
                return;
            }

            Vector3 screenPoint = PerimeterInput.IsMobile && isArchitectActive
                ? new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f)
                : Input.mousePosition;
            Ray ray = cam.ScreenPointToRay(screenPoint);
            if (!Physics.Raycast(ray, out RaycastHit hit, maxPlacementDistance, groundLayer, QueryTriggerInteraction.Ignore))
            {
                if (hasLastGroundPoint)
                {
                    ShowPreviewAt(lastGroundPoint, rotation);
                }
                else
                {
                    HidePreview("Наведите курсор на землю");
                }
                return;
            }

            Vector3 snapPos = new Vector3(
                Mathf.Round(hit.point.x / gridSize) * gridSize,
                hit.point.y,
                Mathf.Round(hit.point.z / gridSize) * gridSize
            );

            lastGroundPoint = snapPos;
            hasLastGroundPoint = true;

            ShowPreviewAt(snapPos, rotation);
        }

        private void ShowPreviewAt(Vector3 snapPos, Quaternion rotation)
        {
            EnsurePreview(snapPos, rotation);

            if (previewInstance == null)
            {
                placementValid = false;
                placementStatus = "Чертёж не назначен";
                return;
            }

            previewInstance.SetActive(true);
            previewInstance.transform.SetPositionAndRotation(snapPos, rotation);

            if (!IsBlueprintUnlocked(selectedIndex))
            {
                placementValid = false;
                placementStatus = $"Заблокировано: нужен уровень {ProgressionManager.GetBlueprintUnlockLevel(selectedIndex)}";
                ApplyPreviewTint(false);
                return;
            }

            placementValid = ValidatePlacement(out placementStatus);
            ApplyPreviewTint(placementValid);
        }

        private void EnsurePreview(Vector3 position, Quaternion rotation)
        {
            GameObject prefab = GetSelectedPrefab();
            if (prefab == null)
            {
                DestroyPreview();
                return;
            }

            if (previewInstance != null && previewPrefab == prefab)
            {
                return;
            }

            DestroyPreview();

            previewPrefab = prefab;
            previewInstance = Instantiate(prefab, position, rotation);
            previewInstance.name = $"[Preview] {prefab.name}";

            // A blueprint preview must never block raycasts, carve the navmesh,
            // run construction logic, or emit light.
            foreach (Collider collider in previewInstance.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
            }

            foreach (MonoBehaviour behaviour in previewInstance.GetComponentsInChildren<MonoBehaviour>(true))
            {
                behaviour.enabled = false;
            }

            foreach (UnityEngine.AI.NavMeshObstacle obstacle in previewInstance.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true))
            {
                obstacle.enabled = false;
            }

            foreach (Light previewLight in previewInstance.GetComponentsInChildren<Light>(true))
            {
                previewLight.enabled = false;
            }

            previewRenderers = previewInstance.GetComponentsInChildren<Renderer>(true);
            previewBlock = new MaterialPropertyBlock();
        }

        private void HidePreview(string status)
        {
            if (previewInstance != null) previewInstance.SetActive(false);
            placementValid = false;
            placementStatus = status;
        }

        private void DestroyPreview()
        {
            if (previewInstance != null)
            {
                Destroy(previewInstance);
            }

            previewInstance = null;
            previewPrefab = null;
            previewRenderers = null;
        }

        private bool ValidatePlacement(out string status)
        {
            if (previewInstance == null)
            {
                status = "Чертёж не назначен";
                return false;
            }

            if (CostPaidOnPlace[selectedIndex] && !CanAffordBlueprint(selectedIndex))
            {
                status = "Не хватает материалов";
                return false;
            }

            if (WorldZoneManager.Instance != null && !WorldZoneManager.Instance.IsInsideBuildableZone(previewInstance.transform.position))
            {
                status = "Вне зоны строительства";
                return false;
            }

            Bounds bounds = GetPreviewBounds();
            Vector3 halfExtents = bounds.extents * footprintClearance;
            halfExtents.y = Mathf.Max(0.5f, halfExtents.y);

            Collider[] overlaps = Physics.OverlapBox(
                bounds.center,
                halfExtents,
                previewInstance.transform.rotation,
                obstructionLayers,
                QueryTriggerInteraction.Ignore);

            foreach (Collider overlap in overlaps)
            {
                if (overlap == null) continue;
                if (overlap.transform.IsChildOf(previewInstance.transform)) continue;

                status = "Место занято";
                return false;
            }

            // Ghost structures have their solid colliders disabled until they
            // are completed, so also test against cached structure footprints.
            Bounds footprint = new Bounds(bounds.center, bounds.size * footprintClearance);
            for (int i = knownStructures.Count - 1; i >= 0; i--)
            {
                StructureFootprint structure = knownStructures[i];
                if (structure.Root == null)
                {
                    knownStructures.RemoveAt(i);
                    continue;
                }

                if (footprint.Intersects(structure.Bounds))
                {
                    status = "Место занято";
                    return false;
                }
            }

            status = PerimeterInput.IsMobile
                ? $"ПОСТАВИТЬ — построить · поворот ({currentRotationY:0}°)"
                : $"ЛКМ — поставить · Q/E — поворот ({currentRotationY:0}°)";
            return true;
        }

        private void RefreshKnownStructures()
        {
            knownStructures.Clear();

            AddStructures(FindObjectsByType<GhostWall>(FindObjectsSortMode.None));
            AddStructures(FindObjectsByType<FortifiedGate>(FindObjectsSortMode.None));
            AddStructures(FindObjectsByType<Watchtower>(FindObjectsSortMode.None));
            AddStructures(FindObjectsByType<AmberSpotlight>(FindObjectsSortMode.None));
            AddStructures(FindObjectsByType<Barracks>(FindObjectsSortMode.None));
            AddStructures(FindObjectsByType<Perimeter.Combat.BearTrap>(FindObjectsSortMode.None));
        }

        private void AddStructures<T>(T[] components) where T : Component
        {
            if (components == null) return;

            foreach (T component in components)
            {
                if (component == null) continue;

                GameObject root = component.gameObject;
                if (previewInstance != null && (root == previewInstance || root.transform.IsChildOf(previewInstance.transform))) continue;

                knownStructures.Add(new StructureFootprint
                {
                    Root = root,
                    Bounds = CalculateStructureBounds(root)
                });
            }
        }

        private Bounds CalculateStructureBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = new Bounds(root.transform.position, new Vector3(2f, 2f, 2f));
            bool hasBounds = false;

            foreach (Renderer renderer in renderers)
            {
                if (renderer == null) continue;

                Bounds rendererBounds = renderer.bounds;
                if (rendererBounds.size.sqrMagnitude <= 0.0001f) continue;

                if (!hasBounds)
                {
                    bounds = rendererBounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(rendererBounds);
                }
            }

            return bounds;
        }

        private Bounds GetPreviewBounds()
        {
            if (previewInstance == null)
            {
                return new Bounds(transform.position, Vector3.one);
            }

            if (previewRenderers == null || previewRenderers.Length == 0)
            {
                return new Bounds(previewInstance.transform.position, new Vector3(2f, 2f, 2f));
            }

            Bounds bounds = previewRenderers[0].bounds;
            for (int i = 1; i < previewRenderers.Length; i++)
            {
                if (previewRenderers[i] != null)
                {
                    bounds.Encapsulate(previewRenderers[i].bounds);
                }
            }

            return bounds;
        }

        private void ApplyPreviewTint(bool valid)
        {
            if (previewRenderers == null || previewBlock == null) return;

            Color color = valid ? validPreviewColor : invalidPreviewColor;

            foreach (Renderer renderer in previewRenderers)
            {
                if (renderer == null) continue;

                renderer.GetPropertyBlock(previewBlock);
                previewBlock.SetColor(PreviewBaseColorId, color);
                previewBlock.SetColor(PreviewColorId, color);
                renderer.SetPropertyBlock(previewBlock);
            }
        }

        private bool IsPointerOverUI()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null) return false;

            // Legacy Input maps the first finger to the mouse, but the event
            // system needs the actual finger id for multi-touch UI buttons.
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    if (eventSystem.IsPointerOverGameObject(Input.GetTouch(i).fingerId))
                    {
                        return true;
                    }
                }

                return false;
            }

            return eventSystem.IsPointerOverGameObject();
        }

        /// <summary>
        /// Serializes only structures placed by the Architect tablet. The
        /// outpost authored in the scene is intentionally left alone so a load
        /// cannot create duplicates.
        /// </summary>
        public string ExportStructuresJson()
        {
            PlacedStructureCollection collection = new PlacedStructureCollection();
            PlacedStructure[] placed = FindObjectsByType<PlacedStructure>(FindObjectsSortMode.None);
            foreach (PlacedStructure structure in placed)
            {
                if (structure == null) continue;
                collection.structures.Add(structure.CaptureState());
            }

            return JsonUtility.ToJson(collection);
        }

        /// <summary>
        /// Recreates structures placed in a previous session. Called by
        /// SaveManager after the gameplay scene has started.
        /// </summary>
        public void ImportStructuresJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;

            PlacedStructureCollection collection;
            try
            {
                collection = JsonUtility.FromJson<PlacedStructureCollection>(json);
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("[ArchitectBuilder] Could not read saved structures: " + exception.Message);
                return;
            }

            if (collection == null || collection.structures == null) return;

            PlacedStructure[] existing = FindObjectsByType<PlacedStructure>(FindObjectsSortMode.None);
            foreach (PlacedStructure structure in existing)
            {
                if (structure != null) Destroy(structure.gameObject);
            }

            foreach (PlacedStructureState state in collection.structures)
            {
                if (state == null) continue;

                GameObject prefab = GetBlueprintPrefab(state.blueprintIndex);
                if (prefab == null)
                {
                    Debug.LogWarning($"[ArchitectBuilder] Saved structure has no prefab (index {state.blueprintIndex}).");
                    continue;
                }

                GameObject instance = Instantiate(
                    prefab,
                    state.position,
                    Quaternion.Euler(0f, state.rotationY, 0f));
                instance.name = prefab.name;

                PlacedStructure marker = instance.AddComponent<PlacedStructure>();
                marker.SetBlueprintIndex(state.blueprintIndex);
                marker.ApplyState(state);
            }

            RefreshKnownStructures();
        }

        private void PlaceCurrentBlueprint()
        {
            // A rotate button tap or a click through the tablet must never
            // materialise a structure.
            if (!CanPlaceNow) return;

            if (!IsBlueprintUnlocked(selectedIndex))
            {
                placementValid = false;
                placementStatus = $"Заблокировано: нужен уровень {ProgressionManager.GetBlueprintUnlockLevel(selectedIndex)}";
                return;
            }

            if (!placementValid || previewInstance == null)
            {
                if (!string.IsNullOrEmpty(placementStatus))
                {
                    Debug.Log($"[ArchitectBuilder] Placement blocked: {placementStatus}");
                }
                return;
            }

            TryPlaceAt(previewInstance.transform.position, previewInstance.transform.rotation);
        }

        /// <summary>
        /// Mobile-friendly placement: the blueprint follows the screen centre,
        /// and this button commits it without needing a world click.
        /// </summary>
        public bool TryPlaceAtScreenCenter()
        {
            if (!isArchitectActive) return false;

            if (!IsBlueprintUnlocked(selectedIndex))
            {
                placementValid = false;
                placementStatus = $"Заблокировано: нужен уровень {ProgressionManager.GetBlueprintUnlockLevel(selectedIndex)}";
                return false;
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                placementStatus = "Камера не найдена";
                return false;
            }

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!Physics.Raycast(ray, out RaycastHit hit, maxPlacementDistance, groundLayer,
                    QueryTriggerInteraction.Ignore))
            {
                placementValid = false;
                placementStatus = "Наведите камеру на землю";
                return false;
            }

            Vector3 snapPos = new Vector3(
                Mathf.Round(hit.point.x / gridSize) * gridSize,
                hit.point.y,
                Mathf.Round(hit.point.z / gridSize) * gridSize);

            ShowPreviewAt(snapPos, Quaternion.Euler(0f, currentRotationY, 0f));

            if (previewInstance == null)
            {
                placementStatus = "Чертёж не назначен";
                return false;
            }

            if (!placementValid)
            {
                return false;
            }

            return TryPlaceAt(previewInstance.transform.position, previewInstance.transform.rotation);
        }

        private bool TryPlaceAt(Vector3 placePos, Quaternion placeRotation)
        {
            if (!IsBlueprintUnlocked(selectedIndex))
            {
                placementValid = false;
                placementStatus = $"Заблокировано: нужен уровень {ProgressionManager.GetBlueprintUnlockLevel(selectedIndex)}";
                return false;
            }

            GameObject prefab = GetSelectedPrefab();
            if (prefab == null) return false;

            if (CostPaidOnPlace[selectedIndex] && !TryConsumeImmediateCost(selectedIndex))
            {
                placementValid = false;
                placementStatus = "Не хватает материалов";
                return false;
            }

            GameObject newStructure = Instantiate(prefab, placePos, placeRotation);
            newStructure.name = prefab.name;
            PlacedStructure marker = newStructure.AddComponent<PlacedStructure>();
            marker.SetBlueprintIndex(selectedIndex);
            knownStructures.Add(new StructureFootprint
            {
                Root = newStructure,
                Bounds = CalculateStructureBounds(newStructure)
            });

            GameEvents.TriggerBlueprintPlaced(newStructure);

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX3D("chop", placePos, 0.7f);
            }

            // The next frame will recreate the preview and mark this spot as occupied.
            DestroyPreview();
            placementValid = false;
            placementStatus = "Поставлено";
            return true;
        }
    }
}
