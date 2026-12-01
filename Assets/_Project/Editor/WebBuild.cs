using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ShutterShift.EditorTools
{
    /// <summary>
    /// Web (WebGL) build for itch.io: 1280×720 page canvas, Gzip with decompression fallback (itch doesn't send the
    /// compression headers), only the Game scene. Output: Builds/Web (zip its contents and upload as HTML).
    /// </summary>
    public static class WebBuild
    {
        public const int Width = 1280, Height = 720;
        const string OutDir = "Builds/Web";

        [MenuItem("Shutter Shift/Web: Apply Build Settings")]
        public static void Apply()
        {
            PlayerSettings.defaultWebScreenWidth = Width;
            PlayerSettings.defaultWebScreenHeight = Height;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            AssetDatabase.SaveAssets();
            Debug.Log($"[Shutter Shift] Web settings: {Width}×{Height}, Gzip + decompression fallback.");
        }

        [MenuItem("Shutter Shift/Web: Build (Builds/Web)")]
        public static void Build()
        {
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Apply();
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/_Project/Scenes/Game.unity" },
                locationPathName = OutDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Shutter Shift] Web build done: {OutDir} ({report.summary.totalSize / (1024 * 1024)} MB). Zip the folder's contents and upload to itch.io as HTML.");
                EditorUtility.RevealInFinder(OutDir + "/index.html");
            }
            else Debug.LogError($"[Shutter Shift] Web build failed: {report.summary.result} ({report.summary.totalErrors} errors). See the Console.");
        }
    }
}
