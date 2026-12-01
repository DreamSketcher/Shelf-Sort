using System;
using System.IO;
using UnityEditor;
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
                string location;
                if (!string.IsNullOrEmpty(buildFile))
                {
                    location = buildFile;
                }
                else if (target == BuildTarget.Android)
                {
                    string folder = string.IsNullOrEmpty(buildPath) ? "build/Android" : buildPath;
                    if (folder.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) ||
                        folder.EndsWith(".aab", StringComparison.OrdinalIgnoreCase))
                    {
                        location = folder;
                    }
                    else
                    {
                        location = Path.Combine(folder, "CozyShelf.apk");
                    }
                }
                else
                {
                    location = string.IsNullOrEmpty(buildPath) ? "build/" + target : buildPath;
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
