using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using Perimeter.Core;
using Perimeter.Mobile;

namespace Perimeter.CameraSystem
{
    /// <summary>
    /// Coordinates seamless 0.6s transitions between First-Person View (FPV) and Top-Down Architect Mode.
    /// In Architect Mode, allows panning across the base, rotating with Q/E and zooming with mouse scroll.
    /// Ported directly from Godot's HybridCameraRig & ArchitectPan.
    /// </summary>
    public class HybridCameraRig : MonoBehaviour
    {
        [Header("Mounts")]
        [SerializeField] private Transform fpvMount;
        [SerializeField] private Camera mainCamera;

        [Header("Architect View Settings")]
        [SerializeField] private float architectHeight = 28.0f;
        [SerializeField] private float architectPitch = 65.0f;
        [SerializeField] private float panSpeed = 22.0f;
        [SerializeField] private float zoomSpeed = 8.0f;
        [SerializeField] private float minHeight = 15.0f;
        [SerializeField] private float maxHeight = 45.0f;

        [Header("Architect Panning Bounds")]
        [Tooltip("How far the architect camera may wander from the point where the tablet was opened.")]
        [SerializeField] private float panLimit = 90.0f;

        [Header("Architect Rotation")]
        [SerializeField] private bool allowRotation = true;
        [SerializeField] private float rotateSpeed = 90.0f;

        [Header("Transition")]
        [SerializeField] private float transitionDuration = 0.6f;

        private CameraMode currentMode = CameraMode.FPV;
        private bool isTransitioning = false;
        private Vector3 architectPosition;
        private Vector3 architectAnchor;
        private float architectYaw = 0f;
        private float lastPinchDistance = 0f;

        public CameraMode CurrentMode => currentMode;
        public bool IsTransitioning => isTransitioning;

        private void Awake()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            architectAnchor = fpvMount != null ? fpvMount.position : transform.position;
        }

        private void OnEnable()
        {
            GameEvents.OnRequestModeSwitch += SwitchMode;
        }

        private void OnDisable()
        {
            GameEvents.OnRequestModeSwitch -= SwitchMode;
        }

        private void Start()
        {
            if (fpvMount != null && mainCamera != null)
            {
                mainCamera.transform.position = fpvMount.position;
                mainCamera.transform.rotation = fpvMount.rotation;
            }
        }

        private void LateUpdate()
        {
            if (isTransitioning) return;

            if (currentMode == CameraMode.FPV)
            {
                if (fpvMount != null && mainCamera != null)
                {
                    mainCamera.transform.position = fpvMount.position;
                    mainCamera.transform.rotation = fpvMount.rotation;
                }
            }
            else if (currentMode == CameraMode.ARCHITECT)
            {
                HandleArchitectPanning();
            }
        }

        private void HandleArchitectPanning()
        {
            float dt = Time.unscaledDeltaTime;
            bool inputEnabled = Time.timeScale > 0f;

            if (PerimeterInput.IsMobile)
            {
                if (inputEnabled) HandleMobileArchitectTouch(dt);
            }
            else if (inputEnabled)
            {
                // Pan relative to the current architect yaw so W always moves "up" the screen.
                float h = Input.GetAxisRaw("Horizontal");
                float v = Input.GetAxisRaw("Vertical");
                Vector3 panDir = new Vector3(h, 0f, v).normalized;

                if (panDir.sqrMagnitude > 0.001f)
                {
                    Vector3 worldPan = Quaternion.Euler(0f, architectYaw, 0f) * panDir;
                    architectPosition += worldPan * panSpeed * dt;
                }

                // Q/E are reserved for blueprint rotation while the tablet is
                // open. The architect view turns with middle-mouse drag or Z/C.
                if (allowRotation)
                {
                    float yawInput = 0f;
                    if (Input.GetKey(KeyCode.Z)) yawInput -= 1f;
                    if (Input.GetKey(KeyCode.C)) yawInput += 1f;

                    if (Input.GetMouseButton(2))
                    {
                        yawInput += Input.GetAxis("Mouse X") * 0.65f;
                    }

                    architectYaw = Mathf.Repeat(architectYaw + yawInput * rotateSpeed * dt, 360f);
                }

                // Zoom with Scroll
                float scroll = Input.GetAxis("Mouse ScrollWheel");
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    architectHeight = Mathf.Clamp(architectHeight - scroll * zoomSpeed * 10f, minHeight, maxHeight);
                }
            }

            // Keep the camera over the outpost instead of letting it drift off the map.
            architectPosition.x = Mathf.Clamp(architectPosition.x, architectAnchor.x - panLimit, architectAnchor.x + panLimit);
            architectPosition.z = Mathf.Clamp(architectPosition.z, architectAnchor.z - panLimit, architectAnchor.z + panLimit);
            architectPosition.y = architectHeight;

            if (mainCamera != null)
            {
                mainCamera.transform.position = architectPosition;
                mainCamera.transform.rotation = Quaternion.Euler(architectPitch, architectYaw, 0f);
            }
        }

        /// <summary>
        /// One finger pans the architect view, two fingers pinch-zoom and
        /// rotate. Touches that start on the tablet UI are ignored.
        /// </summary>
        private bool HandleMobileArchitectTouch(float dt)
        {
            int touchCount = Input.touchCount;
            if (touchCount == 0)
            {
                lastPinchDistance = 0f;
                return false;
            }

            bool overUi = false;
            if (EventSystem.current != null)
            {
                for (int i = 0; i < touchCount; i++)
                {
                    if (EventSystem.current.IsPointerOverGameObject(Input.GetTouch(i).fingerId))
                    {
                        overUi = true;
                        break;
                    }
                }
            }

            if (overUi)
            {
                lastPinchDistance = 0f;
                return false;
            }

            if (touchCount == 1)
            {
                Touch touch = Input.GetTouch(0);
                Vector2 delta = touch.deltaPosition;
                if (delta.sqrMagnitude > 0.01f)
                {
                    Vector3 worldPan = Quaternion.Euler(0f, architectYaw, 0f) *
                                       new Vector3(delta.x, 0f, delta.y);
                    architectPosition += worldPan * panSpeed * 0.0015f;
                }

                lastPinchDistance = 0f;
                return true;
            }

            Touch first = Input.GetTouch(0);
            Touch second = Input.GetTouch(1);
            float distance = Vector2.Distance(first.position, second.position);

            if (lastPinchDistance > 0f)
            {
                float pinch = distance - lastPinchDistance;
                architectHeight = Mathf.Clamp(architectHeight - pinch * 0.05f, minHeight, maxHeight);

                if (allowRotation)
                {
                    Vector2 midpointDelta = (first.deltaPosition + second.deltaPosition) * 0.5f;
                    architectYaw = Mathf.Repeat(architectYaw + midpointDelta.x * 0.3f, 360f);
                }
            }

            lastPinchDistance = distance;
            return true;
        }

        public void SwitchMode(CameraMode targetMode)
        {
            if (targetMode == currentMode || isTransitioning) return;

            StartCoroutine(PerformTransition(targetMode));
        }

        private IEnumerator PerformTransition(CameraMode targetMode)
        {
            isTransitioning = true;

            Vector3 startPos = mainCamera.transform.position;
            Quaternion startRot = mainCamera.transform.rotation;

            Vector3 targetPos;
            Quaternion targetRot;

            if (targetMode == CameraMode.ARCHITECT)
            {
                Vector3 playerPos = fpvMount != null ? fpvMount.position : Vector3.zero;
                architectAnchor = new Vector3(playerPos.x, 0f, playerPos.z);
                architectYaw = 0f;
                architectPosition = new Vector3(playerPos.x, architectHeight, playerPos.z - 10.0f);
                targetPos = architectPosition;
                targetRot = Quaternion.Euler(architectPitch, architectYaw, 0f);
            }
            else
            {
                targetPos = fpvMount != null ? fpvMount.position : startPos;
                targetRot = fpvMount != null ? fpvMount.rotation : startRot;
            }

            float elapsed = 0f;
            while (elapsed < transitionDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / transitionDuration);

                if (mainCamera != null)
                {
                    mainCamera.transform.position = Vector3.Lerp(startPos, targetPos, t);
                    mainCamera.transform.rotation = Quaternion.Slerp(startRot, targetRot, t);
                }
                yield return null;
            }

            currentMode = targetMode;
            isTransitioning = false;
            GameEvents.TriggerCameraModeChanged(currentMode);
        }
    }
}
