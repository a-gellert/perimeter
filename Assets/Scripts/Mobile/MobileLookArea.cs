using UnityEngine;
using UnityEngine.EventSystems;

namespace Perimeter.Mobile
{
    /// <summary>Invisible drag surface on the right side of the FPV HUD.
    /// Pointer deltas are accumulated and consumed by PlayerController.</summary>
    public class MobileLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public void OnPointerDown(PointerEventData eventData)
        {
            // A tap should not rotate the view; only the drag portion does.
        }

        public void OnDrag(PointerEventData eventData)
        {
            MobileInput.AddLook(eventData.delta);
        }
    }
}
