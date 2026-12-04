using UnityEngine;
using UnityEngine.UI;

namespace Perimeter.UI
{
    /// <summary>
    /// Central font access. Unity's built-in legacy font can lose Cyrillic
    /// glyphs in stripped WebGL builds, so all UI text is switched to the
    /// bundled Noto Sans asset (SIL Open Font License).
    /// </summary>
    public static class PerimeterFonts
    {
        private const string ResourcePath = "Fonts/NotoSans-Regular";
        private static Font cyrillic;

        public static Font Cyrillic
        {
            get
            {
                if (cyrillic == null)
                {
                    cyrillic = Resources.Load<Font>(ResourcePath);
                }

                if (cyrillic == null)
                {
                    cyrillic = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }

                return cyrillic;
            }
        }

        public static void ApplyToScene()
        {
            Font font = Cyrillic;
            if (font == null) return;

            Text[] texts = Object.FindObjectsByType<Text>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Text text in texts)
            {
                if (text != null) text.font = font;
            }
        }
    }

    public static class PerimeterFontBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
            PerimeterFonts.ApplyToScene();
        }

        private static void HandleSceneLoaded(
            UnityEngine.SceneManagement.Scene scene,
            UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            PerimeterFonts.ApplyToScene();
        }
    }
}
