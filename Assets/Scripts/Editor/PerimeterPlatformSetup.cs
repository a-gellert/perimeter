using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Perimeter.Editor
{
    /// <summary>
    /// Applies the release configuration for the two supported targets:
    /// Android (primary) and WebGL (secondary). No build is started here.
    /// </summary>
    public static class PerimeterPlatformSetup
    {
        private const string MobilePreviewKey = "Perimeter.MobilePreview";

        [MenuItem("Perimeter/Setup/Apply Android and Web Settings", false, 210)]
        public static void ApplySettings()
        {
            PlayerSettings.companyName = "Perimeter Team";
            PlayerSettings.productName = "Perimeter: Warden";
            PlayerSettings.bundleVersion = "0.1.0";

            // Android
            PlayerSettings.SetApplicationIdentifier(
                NamedBuildTarget.Android, "com.perimeter.warden");
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.Android.forceSDCardPermission = false;
            PlayerSettings.Android.androidTVCompatibility = false;

            PlayerSettings.SetScriptingBackend(
                NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCompilerConfiguration(
                NamedBuildTarget.Android, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetManagedStrippingLevel(
                NamedBuildTarget.Android, ManagedStrippingLevel.Medium);

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(
                BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // WebGL: keep the secondary target healthy for desktop browsers.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.template = "APPLICATION:Default";
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport =
                WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;

            AssetDatabase.SaveAssets();
            Debug.Log("[PerimeterPlatformSetup] Android + Web settings applied. No build was started.");
        }

        [MenuItem("Perimeter/UI/Toggle Mobile Controls Preview", false, 211)]
        public static void ToggleMobilePreview()
        {
            bool enabled = PlayerPrefs.GetInt(MobilePreviewKey, 0) == 1;
            PlayerPrefs.SetInt(MobilePreviewKey, enabled ? 0 : 1);
            PlayerPrefs.Save();
            Debug.Log($"[PerimeterPlatformSetup] Mobile controls preview {(enabled ? "OFF" : "ON")}. " +
                      "Re-enter Play Mode to apply.");
        }
    }
}
