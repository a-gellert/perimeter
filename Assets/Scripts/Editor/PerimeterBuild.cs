using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Perimeter.Editor
{
    /// <summary>
    /// Reproducible WebGL build entry point. The project is tuned for the
    /// browser, so this is the build that should be smoke-tested on every
    /// release candidate.
    /// </summary>
    public static class PerimeterBuild
    {
        private const string OutputDirectory = "Builds/WebGL";
        private static bool buildQueued;
        private static double buildStartTime;

        /// <summary>
        /// Queues the build for the next editor tick. Returning immediately is
        /// important: a synchronous menu-item build can be cancelled when the
        /// editor automation request that triggered it times out.
        /// </summary>
        [MenuItem("Perimeter/Build/WebGL", false, 200)]
        public static void BuildWebGL()
        {
            if (buildQueued) return;
            buildQueued = true;
            buildStartTime = EditorApplication.timeSinceStartup + 0.5;
            EditorApplication.update += RunQueuedBuildWhenReady;
            Debug.Log("[PerimeterBuild] WebGL build queued.");
        }

        private static void RunQueuedBuildWhenReady()
        {
            if (!buildQueued) return;
            if (EditorApplication.timeSinceStartup < buildStartTime) return;

            EditorApplication.update -= RunQueuedBuildWhenReady;
            buildQueued = false;
            RunQueuedBuild();
        }

        private static void RunQueuedBuild()
        {
            buildQueued = false;
            Directory.CreateDirectory(OutputDirectory);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[]
                {
                    "Assets/Scenes/MainMenu.unity",
                    "Assets/Scenes/Main.unity"
                },
                locationPathName = OutputDirectory,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log(
                    $"[PerimeterBuild] WebGL build succeeded: {OutputDirectory}, " +
                    $"{summary.totalSize / (1024f * 1024f):0.0} MB, " +
                    $"{summary.totalTime.TotalMinutes:0.0} min.");
            }
            else
            {
                Debug.LogError(
                    $"[PerimeterBuild] WebGL build failed: {summary.result}, " +
                    $"{summary.totalErrors} errors.");
            }
        }
    }
}
