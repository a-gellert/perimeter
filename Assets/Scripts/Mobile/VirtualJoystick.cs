using UnityEngine;
using UnityEngine.EventSystems;

namespace Perimeter.Mobile
{
    /// <summary>Radial virtual stick. Dragging the knob writes a normalized
    /// vector into <see cref="MobileInput.Move"/>.</summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform knob;
        [SerializeField] private float radius = 72f;
        [SerializeField, Range(0f, 0.5f)] private float deadZone = 0.12f;

        private RectTransform area;
        private int activePointer = -1;

        public void Configure(RectTransform knobRect, float stickRadius)
        {
            knob = knobRect;
            radius = Mathf.Max(10f, stickRadius);
        }

        private void Awake()
        {
            area = (RectTransform)transform;
        }

        private void OnDisable()
        {
            activePointer = -1;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            MobileInput.Move = Vector2.zero;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointer != -1) return;
            activePointer = eventData.pointerId;
            UpdateStick(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointer) return;
            UpdateStick(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointer) return;
            activePointer = -1;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            MobileInput.Move = Vector2.zero;
        }

        private void UpdateStick(PointerEventData eventData)
        {
            if (area == null) area = (RectTransform)transform;
            if (knob == null) return;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    area, eventData.position, eventData.pressEventCamera, out Vector2 local))
            {
                return;
            }

            Vector2 clamped = Vector2.ClampMagnitude(local, radius);
            knob.anchoredPosition = clamped;

            Vector2 value = clamped / radius;
            if (value.magnitude < deadZone) value = Vector2.zero;
            MobileInput.Move = value;
        }
    }
}
