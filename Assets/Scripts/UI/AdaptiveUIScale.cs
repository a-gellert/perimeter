using UnityEngine;
using UnityEngine.UI;

namespace Perimeter.UI
{
    /// <summary>
    /// Keeps the HUD readable when the game window is not 1920x1080.
    /// The stock CanvasScaler with "Scale With Screen Size" shrinks legacy
    /// bitmap fonts to 7-9 px in small windows, which makes every label look
    /// blurred. Instead we scale the canvas by whole-screen height, with a
    /// minimum of 1x so text is always rasterised at its authored size.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public class AdaptiveUIScale : MonoBehaviour
    {
        [SerializeField] private float referenceHeight = 1080.0f;
        [SerializeField] private float referenceWidth = 1920.0f;
        [SerializeField, Range(0.5f, 1f)] private float minimumScale = 1f;
        [SerializeField] private float maximumScale = 3.0f;

        private CanvasScaler scaler;
        private int lastWidth;
        private int lastHeight;

        private void Awake()
        {
            scaler = GetComponent<CanvasScaler>();
            Apply();
        }

        private void OnEnable()
        {
            if (scaler == null) scaler = GetComponent<CanvasScaler>();
            Apply();
        }

        private void Update()
        {
            if (Screen.width != lastWidth || Screen.height != lastHeight)
            {
                Apply();
            }
        }

        private void Apply()
        {
            if (scaler == null) return;

            lastWidth = Screen.width;
            lastHeight = Screen.height;

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

            float heightScale = Screen.height / Mathf.Max(1f, referenceHeight);
            float widthScale = Screen.width / Mathf.Max(1f, referenceWidth);
            float scale = Mathf.Min(heightScale, widthScale);
            scale = Mathf.Clamp(scale, minimumScale, maximumScale);

            // Keep the factor on a small grid so the HUD does not shimmer while
            // the window is being resized.
            scale = Mathf.Round(scale * 20f) / 20f;
            scaler.scaleFactor = Mathf.Max(minimumScale, scale);
        }

        public void SetMinimumScale(float value)
        {
            minimumScale = Mathf.Clamp(value, 0.5f, 1f);
            Apply();
        }
    }
}
