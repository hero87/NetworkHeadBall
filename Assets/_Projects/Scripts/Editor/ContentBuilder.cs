using HeadBall.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HeadBall.Editor
{
    /// <summary>
    /// Creates every prefab and scene from the supplied art. The results are ordinary assets that can be edited by hand;
    /// run this again only to start over. Existing gameplay settings are kept.
    /// </summary>
    public static class ContentBuilder
    {
        [MenuItem("HeadBall/Rebuild Prefabs and Scenes", priority = 100)]
        public static void RebuildFromMenu()
        {
            const string message = "This replaces the prefabs and both scenes with freshly generated ones. Manual changes to them are lost.";
            if (EditorUtility.DisplayDialog("Rebuild HeadBall content", message, "Rebuild", "Cancel") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Rebuild();
        }

        /// <summary>Also callable with -executeMethod HeadBall.Editor.ContentBuilder.Rebuild</summary>
        public static void Rebuild()
        {
            ContentPaths.EnsureFolders();
            ArtPreparation.Run();
            var settings = ContentPaths.LoadOrCreate<GameplaySettings>(ContentPaths.GameplaySettings);

            PrefabBuilder.BuildNetworkManager(PrefabBuilder.BuildNetworkPlayer());
            PrefabBuilder.BuildCharacter(TeamSide.Blue, settings);
            PrefabBuilder.BuildCharacter(TeamSide.Red, settings);
            PrefabBuilder.BuildBall(settings);
            PrefabBuilder.BuildGoal(settings);
            AssetDatabase.SaveAssets();

            SceneBuilder.BuildServer();
            SceneBuilder.BuildClient();

            ConfigureProject();
            AssetDatabase.SaveAssets();
            Debug.Log("[HeadBall] Content rebuilt.");
        }

        private static void ConfigureProject()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ContentPaths.ClientScene, true),
                new EditorBuildSettingsScene(ContentPaths.ServerScene, false)
            };

            PlayerSettings.runInBackground = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.forceSingleInstance = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            // Nothing here needs HDR; it only costs bandwidth on mobile GPUs.
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/UniversalRP.asset");
            if (pipeline == null) return;
            pipeline.supportsHDR = false;
            EditorUtility.SetDirty(pipeline);
        }
    }
}
