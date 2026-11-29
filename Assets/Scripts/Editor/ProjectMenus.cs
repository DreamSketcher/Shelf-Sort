using CozyShelf.Core;
using CozyShelf.Generation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CozyShelf.EditorTools
{
    /// <summary>
    /// Project utilities. The game itself boots from ANY scene via
    /// RuntimeInitializeOnLoadMethod, so the boot scene is a convenience
    /// (empty scene + camera), not a requirement.
    /// </summary>
    public static class ProjectMenus
    {
        [MenuItem("Shelf Sort/Create Boot Scene")]
        public static void CreateBootScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.96f, 0.9f, 0.82f);
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            const string path = "Assets/Scenes/Boot.unity";
            EditorSceneManager.SaveScene(scene, path);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };

            Debug.Log("[Shelf Sort] Boot scene created at " + path +
                      " and added to Build Settings. Press Play to start.");
        }

        [MenuItem("Shelf Sort/Validate Levels (generator self-check)")]
        public static void ValidateLevels()
        {
            int ok = 0;
            for (int i = 1; i <= 50; i++)
            {
                LevelDto dto = LevelGenerator.GenerateForLevel(i);
                if (dto != null) ok++;
                else Debug.LogError("[Shelf Sort] Level " + i + " FAILED generation/validation.");
            }
            Debug.Log("[Shelf Sort] Validation complete: " + ok + "/50 levels OK.");
        }
    }
}
