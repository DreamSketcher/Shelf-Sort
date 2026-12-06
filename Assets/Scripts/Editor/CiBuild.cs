using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CozyShelf.EditorTools
{
    /// <summary>
    /// CI entry points for game-ci/unity-builder (the workflow passes
    /// buildMethod: CozyShelf.EditorTools.CiBuild.BuildWebGL / BuildAndroid).
    /// Reads the output location from the BUILD_PATH / BUILD_FILE env vars that
    /// game-ci injects into the container, creates the boot scene on demand and
    /// always terminates the editor with an explicit exit code.
    /// </summary>
    public static class CiBuild
    {
        /// <summary>
        /// Streams Unity log lines into unity-cibuild.log in the workspace so CI
        /// can upload them as an artifact even when the step log is huge.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void InstallCiLogCapture()
        {
            try
            {
                string ws = Environment.GetEnvironmentVariable("GITHUB_WORKSPACE");
                if (string.IsNullOrEmpty(ws)) return;
                string path = Path.Combine(ws, "unity-cibuild.log");
                Application.logMessageReceived += (condition, stackTrace, type) =>
                {
                    try
                    {
                        File.AppendAllText(path, "[" + type + "] " + condition + "\n");
                        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                            File.AppendAllText(path, stackTrace + "\n");
                    }
                    catch { }
                };
                File.AppendAllText(path, "--- CiBuild log capture installed ---\n");
            }
            catch { }
        }

        public static void BuildWebGL()
        {
            Build(BuildTarget.WebGL);
        }

        public static void BuildAndroid()
        {
            Build(BuildTarget.Android);
        }

        private static void Build(BuildTarget target)
        {
            try
            {
                PlayerSettings.productName = "Cozy Shelf";

                if (target == BuildTarget.Android)
                {
                    // The repo ships no ProjectSettings.asset, so factory defaults
                    // apply — they can yield a Mono/armeabi-v7a-only APK that modern
                    // arm64-only phones (Pixel 6+) refuse to install. Force IL2CPP
                    // with both ABIs so any Android 6+ device can install the APK.
                    PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                    PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
                    Debug.Log("[CiBuild] android backend=" + PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) +
                              " arch=" + PlayerSettings.Android.targetArchitectures +
                              " targetSdk=" + PlayerSettings.Android.targetSdkVersion +
                              " minSdk=" + PlayerSettings.Android.minSdkVersion);
                }

                string scenePath = EnsureBootScene();

                // Priority: game-ci (BUILD_PATH/BUILD_FILE) → Unity Build Automation
                // (UNITY_PLAYER_PATH/OUTPUT_DIRECTORY) → default build/<target>.
                string buildPath = (Environment.GetEnvironmentVariable("BUILD_PATH") ?? "").Trim();
                if (buildPath.Length == 0)
                    buildPath = (Environment.GetEnvironmentVariable("UNITY_PLAYER_PATH") ?? "").Trim();
                if (buildPath.Length == 0)
                    buildPath = (Environment.GetEnvironmentVariable("OUTPUT_DIRECTORY") ?? "").Trim();
                string buildFile = (Environment.GetEnvironmentVariable("BUILD_FILE") ?? "").Trim();

                // WebGL: BUILD_PATH is a folder. Android: BUILD_FILE is the .apk;
                // fall back sensibly when game-ci only provides the folder.
                // game-ci semantics: BUILD_PATH = builds folder (build/WebGL, build/Android),
                // BUILD_FILE = bare output name (WebGL: buildName; Android: <name>.apk).
                // Directory targets must use the folder; Android = folder + file.
                string location;
                if (target == BuildTarget.Android)
                {
                    string file = (!string.IsNullOrEmpty(buildFile) &&
                                   (buildFile.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) ||
                                    buildFile.EndsWith(".aab", StringComparison.OrdinalIgnoreCase)))
                        ? buildFile
                        : "CozyShelf.apk";
                    string folder = string.IsNullOrEmpty(buildPath) ? "build/Android" : buildPath;
                    location = folder.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) ||
                               folder.EndsWith(".aab", StringComparison.OrdinalIgnoreCase)
                        ? folder
                        : Path.Combine(folder, file);
                }
                else if (!string.IsNullOrEmpty(buildPath))
                {
                    location = buildPath;
                }
                else if (!string.IsNullOrEmpty(buildFile))
                {
                    location = buildFile;
                }
                else
                {
                    location = "build/" + target;
                }

                string dir = target == BuildTarget.Android ? Path.GetDirectoryName(location) : location;
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                Debug.Log("[CiBuild] target=" + target + " location=" + location);

                var options = new BuildPlayerOptions
                {
                    scenes = new[] { scenePath },
                    locationPathName = location,
                    target = target,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;
                Debug.Log("[CiBuild] result=" + summary.result +
                          " errors=" + summary.totalErrors +
                          " warnings=" + summary.totalWarnings +
                          " size=" + summary.totalSize);

                EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogError("[CiBuild] FAILED: " + e);
                EditorApplication.Exit(1);
            }
        }

        private static string EnsureBootScene()
        {
            const string path = "Assets/Scenes/Boot.unity";
            // In CI always regenerate the scene from code: the committed file was
            // hand-authored, and a stale/broken scene must never fail the build.
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GITHUB_WORKSPACE")) &&
                File.Exists(path))
            {
                File.Delete(path);
            }
            if (!File.Exists(path))
            {
                Debug.Log("[CiBuild] Boot scene missing — creating it.");
                ProjectMenus.CreateBootScene();
                AssetDatabase.Refresh();
            }
            if (!File.Exists(path))
                throw new FileNotFoundException("Boot scene could not be created", path);
            return path;
        }
    }
}
