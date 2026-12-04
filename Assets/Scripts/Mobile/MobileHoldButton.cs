using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Perimeter.Mobile
{
    /// <summary>Pointer-down/up button for actions that must be held
    /// (sprint, aim, attack). Also gives simple visual feedback.</summary>
    public class MobileHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private MobileHoldAction action = MobileHoldAction.Sprint;
        [SerializeField] private Image background;
        [SerializeField] private Color pressedColor = new Color(0.95f, 0.72f, 0.30f, 0.95f);

        private Color normalColor;
        private bool pressed;

        public void Configure(MobileHoldAction holdAction, Image backgroundImage)
        {
            action = holdAction;
            background = backgroundImage;
            if (background != null) normalColor = background.color;
        }

        private void Awake()
        {
            if (background == null) background = GetComponent<Image>();
            if (background != null) normalColor = background.color;
        }

        private void OnDisable()
        {
            if (pressed) MobileInput.SetHold(action, false);
            pressed = false;
            if (background != null) background.color = normalColor;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            pressed = true;
            MobileInput.SetHold(action, true);
            if (background != null) background.color = pressedColor;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
            MobileInput.SetHold(action, false);
            if (background != null) background.color = normalColor;
        }
    }
}
