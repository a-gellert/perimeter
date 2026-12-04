using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Perimeter.Building;

namespace Perimeter.UI
{
    /// <summary>
    /// Touch/mouse-friendly blueprint rotation button for the Warden tablet.
    /// A single tap rotates 10 degrees; holding the button repeats. Every press
    /// also suppresses world placement briefly, so releasing a finger cannot
    /// accidentally drop a structure under the button.
    /// </summary>
    public class ArchitectRotateButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [Header("References")]
        [SerializeField] private ArchitectBuilder builder;
        [SerializeField] private Image targetGraphic;

        [Header("Rotation")]
        [SerializeField] private int direction = 1;
        [SerializeField] private float holdDelay = 0.42f;
        [SerializeField] private float repeatInterval = 0.18f;

        [Header("Feedback")]
        [SerializeField] private Color normalColor = new Color(0.16f, 0.30f, 0.34f, 0.96f);
        [SerializeField] private Color pressedColor = new Color(0.25f, 0.62f, 0.70f, 1f);

        private Coroutine repeatRoutine;
        private bool pointerDown;

        public int Direction => direction;
        public ArchitectBuilder Builder => builder;

        private void Awake()
        {
            if (targetGraphic == null) targetGraphic = GetComponent<Image>();
            if (builder == null) builder = FindFirstObjectByType<ArchitectBuilder>();
            ApplyColor(false);
        }

        private void OnDisable()
        {
            StopRepeat();
            pointerDown = false;
            ApplyColor(false);
        }

        public void Configure(ArchitectBuilder targetBuilder, int rotateDirection)
        {
            builder = targetBuilder;
            direction = rotateDirection < 0 ? -1 : 1;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (builder == null) return;

            pointerDown = true;
            ApplyColor(true);
            RotateOnce();

            StopRepeat();
            repeatRoutine = StartCoroutine(RepeatWhileHeld());
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            StopRepeat();
            pointerDown = false;
            ApplyColor(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            StopRepeat();
            pointerDown = false;
            ApplyColor(false);
        }

        private IEnumerator RepeatWhileHeld()
        {
            yield return new WaitForSecondsRealtime(holdDelay);

            while (pointerDown)
            {
                RotateOnce();
                yield return new WaitForSecondsRealtime(repeatInterval);
            }

            repeatRoutine = null;
        }

        private void RotateOnce()
        {
            if (builder == null) return;

            builder.RotateBlueprint(direction);
            builder.SuppressPlacement(0.35f);
        }

        private void StopRepeat()
        {
            if (repeatRoutine != null)
            {
                StopCoroutine(repeatRoutine);
                repeatRoutine = null;
            }
        }

        private void ApplyColor(bool pressed)
        {
            if (targetGraphic == null) return;
            targetGraphic.color = pressed ? pressedColor : normalColor;
        }
    }
}
