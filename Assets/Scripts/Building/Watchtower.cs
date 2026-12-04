using UnityEngine;
using Perimeter.Core;
using Perimeter.Interaction;

namespace Perimeter.Building
{
    /// <summary>
    /// Guard watchtower with an elevated sentry deck.
    ///
    /// The imported tower mesh is a single solid model, so the old prefab used
    /// one 3x5x3 box collider. That made the open space between the four legs
    /// impassable. At runtime this component replaces that solid box with:
    ///   * four slim leg colliders,
    ///   * a solid deck collider you can stand on,
    ///   * railing colliders with a gap for the ladder,
    ///   * a climbable ladder volume.
    ///
    /// The original root collider is kept as a trigger so the unfinished tower
    /// can still be interacted with while being built.
    /// </summary>
    public class Watchtower : MonoBehaviour, IInteractable
    {
        [Header("Requirements")]
        [SerializeField] private int requiredLogs = 8;
        [SerializeField] private int requiredScrap = 3;
        [SerializeField] private int currentLogs = 0;
        [SerializeField] private int currentScrap = 0;
        [SerializeField] private bool isCompleted = false;

        [Header("Sentry Post")]
        [SerializeField] private Transform sentryPostTransform;
        [SerializeField] private GameObject stationedSentry;

        [Header("Visuals")]
        [SerializeField] private GameObject ghostVisual;
        [SerializeField] private GameObject completedVisual;

        [Header("Deck Physics")]
        [Tooltip("World height (relative to the tower root) of the walkable deck surface.")]
        [SerializeField] private float deckHeight = 4.90f;
        [SerializeField] private float deckSize = 3.20f;
        [SerializeField] private float deckThickness = 0.20f;
        [SerializeField] private float legThickness = 0.22f;
        [SerializeField] private float railHeight = 1.0f;

        [Header("Ladder")]
        [SerializeField] private float ladderClimbSpeed = 2.4f;
        [SerializeField] private Vector3 ladderBottomLocal = new Vector3(0f, 0.05f, 1.80f);
        [SerializeField] private Vector3 ladderTopLocal = new Vector3(0f, 4.96f, 1.10f);

        private ClimbableLadder ladder;
        private bool structureBuilt;

        public bool IsCompleted => isCompleted;
        public GameObject StationedSentry => stationedSentry;
        public Transform SentryPostTransform => sentryPostTransform != null ? sentryPostTransform : transform;
        public ClimbableLadder Ladder => ladder;
        public int CurrentLogs => currentLogs;
        public int CurrentScrap => currentScrap;

        private void Awake()
        {
            BuildStructurePhysics();
        }

        private void Start()
        {
            UpdateVisuals();
        }

        private void OnValidate()
        {
            deckHeight = Mathf.Max(1.0f, deckHeight);
            deckSize = Mathf.Max(1.5f, deckSize);
            deckThickness = Mathf.Max(0.05f, deckThickness);
            legThickness = Mathf.Max(0.08f, legThickness);
            railHeight = Mathf.Max(0.4f, railHeight);
        }

        /// <summary>
        /// Builds the walkable/collidable parts of the tower at runtime. This
        /// also works for towers placed by the Architect tablet, which are plain
        /// prefab instances and therefore have no baked NavMesh or colliders.
        /// </summary>
        public void BuildStructurePhysics()
        {
            if (structureBuilt) return;
            structureBuilt = true;

            // The root box used to be the solid blocker. Keep it only as an
            // interaction trigger for the unfinished construction ghost.
            foreach (Collider rootCollider in GetComponents<Collider>())
            {
                if (rootCollider is BoxCollider)
                {
                    rootCollider.isTrigger = true;
                }
            }

            Transform physicsRoot = transform.Find("StructureColliders");
            if (physicsRoot == null)
            {
                var rootObject = new GameObject("StructureColliders");
                physicsRoot = rootObject.transform;
                physicsRoot.SetParent(transform, false);
            }

            // Four legs. The imported mesh has vertical legs at ±1.3 m with a
            // ~0.2 m square section.
            AddLeg(physicsRoot, new Vector3(-1.3f, 0f, -1.3f), new Vector3(-1.3f, deckHeight, -1.3f));
            AddLeg(physicsRoot, new Vector3(-1.3f, 0f, 1.3f), new Vector3(-1.3f, deckHeight, 1.3f));
            AddLeg(physicsRoot, new Vector3(1.3f, 0f, -1.3f), new Vector3(1.3f, deckHeight, -1.3f));
            AddLeg(physicsRoot, new Vector3(1.3f, 0f, 1.3f), new Vector3(1.3f, deckHeight, 1.3f));

            // Walkable deck.
            AddBox(physicsRoot, "Deck", new Vector3(0f, deckHeight - deckThickness * 0.5f, 0f),
                new Vector3(deckSize, deckThickness, deckSize));

            // Railings. The +Z side has a gap for the ladder.
            float railY = deckHeight + railHeight * 0.5f;
            float railSpan = Mathf.Max(1.0f, deckSize - 0.20f);
            float railThickness = 0.10f;

            AddBox(physicsRoot, "RailWest", new Vector3(-railSpan * 0.5f, railY, 0f),
                new Vector3(railThickness, railHeight, railSpan));
            AddBox(physicsRoot, "RailEast", new Vector3(railSpan * 0.5f, railY, 0f),
                new Vector3(railThickness, railHeight, railSpan));
            AddBox(physicsRoot, "RailBack", new Vector3(0f, railY, -railSpan * 0.5f),
                new Vector3(railSpan, railHeight, railThickness));

            float ladderGap = 0.95f;
            float sideSegment = Mathf.Max(0.25f, (railSpan - ladderGap) * 0.5f);
            float segmentCenter = ladderGap * 0.5f + sideSegment * 0.5f;
            AddBox(physicsRoot, "RailFrontLeft", new Vector3(-segmentCenter, railY, railSpan * 0.5f),
                new Vector3(sideSegment, railHeight, railThickness));
            AddBox(physicsRoot, "RailFrontRight", new Vector3(segmentCenter, railY, railSpan * 0.5f),
                new Vector3(sideSegment, railHeight, railThickness));

            // Ladder trigger volume and climb anchors.
            var ladderObject = new GameObject("Ladder");
            ladderObject.transform.SetParent(transform, false);
            ladderObject.layer = gameObject.layer;

            var ladderTrigger = ladderObject.AddComponent<BoxCollider>();
            ladderTrigger.isTrigger = true;
            ladderTrigger.center = new Vector3(0f, deckHeight * 0.5f, 1.66f);
            ladderTrigger.size = new Vector3(0.95f, deckHeight + 0.40f, 0.62f);

            ladder = ladderObject.AddComponent<ClimbableLadder>();
            ladder.Configure(ladderBottomLocal, ladderTopLocal, ladderClimbSpeed, 2.4f);

            CreateLadderVisual(ladderObject.transform);

            // Put the sentry/post pivot on the deck instead of leaving the
            // old prefab value (4.2) floating below the 4.9 m deck surface.
            if (sentryPostTransform != null)
            {
                sentryPostTransform.localPosition = new Vector3(0f, deckHeight + 0.02f, 0f);
            }
        }

        private void AddLeg(Transform parent, Vector3 basePoint, Vector3 topPoint)
        {
            Vector3 direction = topPoint - basePoint;
            float length = direction.magnitude;
            if (length < 0.01f) return;

            var legObject = new GameObject("Leg");
            legObject.transform.SetParent(parent, false);
            legObject.transform.localPosition = (basePoint + topPoint) * 0.5f;
            legObject.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);

            var box = legObject.AddComponent<BoxCollider>();
            box.size = new Vector3(legThickness, length + legThickness, legThickness);
        }

        private void AddBox(Transform parent, string name, Vector3 localCenter, Vector3 size)
        {
            var boxObject = new GameObject(name);
            boxObject.transform.SetParent(parent, false);
            boxObject.transform.localPosition = localCenter;

            var box = boxObject.AddComponent<BoxCollider>();
            box.size = size;
        }

        private static Material ladderMaterial;

        private void CreateLadderVisual(Transform parent)
        {
            if (ladderMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                ladderMaterial = new Material(shader) { name = "RuntimeWatchtowerLadder" };
                Color wood = new Color(0.34f, 0.23f, 0.14f);
                ladderMaterial.color = wood;
                if (ladderMaterial.HasProperty("_BaseColor")) ladderMaterial.SetColor("_BaseColor", wood);
            }

            float railLength = Mathf.Max(1.0f, deckHeight - 0.10f);
            float railCenterY = railLength * 0.5f + 0.05f;

            AddCubeVisual(parent, "LadderRailL", new Vector3(-0.36f, railCenterY, 1.72f),
                new Vector3(0.07f, railLength, 0.07f));
            AddCubeVisual(parent, "LadderRailR", new Vector3(0.36f, railCenterY, 1.72f),
                new Vector3(0.07f, railLength, 0.07f));

            int rungCount = Mathf.Max(6, Mathf.RoundToInt(deckHeight / 0.36f));
            float topRung = deckHeight - 0.35f;
            float bottomRung = 0.30f;
            for (int i = 0; i < rungCount; i++)
            {
                float t = rungCount > 1 ? (float)i / (rungCount - 1) : 0f;
                float y = Mathf.Lerp(bottomRung, topRung, t);
                AddCubeVisual(parent, "LadderRung", new Vector3(0f, y, 1.72f),
                    new Vector3(0.78f, 0.055f, 0.055f));
            }
        }

        private void AddCubeVisual(Transform parent, string name, Vector3 localPosition, Vector3 scale)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = localPosition;
            cube.transform.localScale = scale;

            Collider collider = cube.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;

            MeshRenderer renderer = cube.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = ladderMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
        }

        public string GetInteractionPrompt()
        {
            if (!isCompleted)
            {
                return $"Смотровая вышка: {currentLogs}/{requiredLogs} брёвен, {currentScrap}/{requiredScrap} металла";
            }
            return stationedSentry != null ? "Вышка занята часовым" : "Смотровая вышка (готова к посту)";
        }

        public bool CanInteract(GameObject player) => !isCompleted;

        public void Interact(GameObject player)
        {
            if (currentLogs < requiredLogs && EconomyManager.Instance != null && EconomyManager.Instance.DropLog())
            {
                currentLogs++;
                CheckCompletion();
                return;
            }
            if (currentScrap < requiredScrap && EconomyManager.Instance != null && EconomyManager.Instance.ConsumeResource(ResourceType.Scrap, 1))
            {
                currentScrap++;
                CheckCompletion();
                return;
            }
        }

        public void StationSentry(GameObject sentry)
        {
            stationedSentry = sentry;
            if (sentry == null) return;

            // Prefer a proper climb animation for NPC companions instead of
            // teleporting them onto the deck.
            var npc = sentry.GetComponent<Perimeter.AI.SurvivorNPC>();
            if (npc != null && ladder != null)
            {
                npc.ClimbTo(ladder, SentryPostTransform);
                return;
            }

            sentry.transform.position = SentryPostTransform.position;
        }

        public void DismissSentry()
        {
            stationedSentry = null;
        }

        public void CheckCompletion()
        {
            if (currentLogs >= requiredLogs && currentScrap >= requiredScrap)
            {
                isCompleted = true;
                UpdateVisuals();
                GameEvents.TriggerStructureCompleted(gameObject);
                if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX3D("chop", transform.position, 1.2f);
            }
        }

        /// <summary>
        /// Restores a saved tower without replaying construction signals.
        /// </summary>
        public void RestoreState(int savedLogs, int savedScrap, bool savedCompleted)
        {
            currentLogs = Mathf.Clamp(savedLogs, 0, requiredLogs);
            currentScrap = Mathf.Clamp(savedScrap, 0, requiredScrap);
            isCompleted = savedCompleted;
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            if (ghostVisual != null) ghostVisual.SetActive(!isCompleted);
            if (completedVisual != null) completedVisual.SetActive(isCompleted);
        }
    }
}
