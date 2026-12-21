using System.IO;
using FishNet.Configuring;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HeadBall.Editor
{
    /// <summary>
    /// Builds both executables. From the command line:
    /// Unity -batchmode -quit -projectPath . -executeMethod HeadBall.Editor.BuildScript.BuildAll
    /// </summary>
    public static class BuildScript
    {
        private const string ServerPath = "Builds/HeadBall/Server/HeadBallServer.exe";
        private const string ClientPath = "Builds/HeadBall/Client/HeadBall.exe";

        [MenuItem("HeadBall/Build Server and Client", priority = 1)]
        public static void BuildAll()
        {
            BuildServer();
            BuildClient();
        }

        [MenuItem("HeadBall/Build Dedicated Server", priority = 2)]
        public static void BuildServer()
        {
            bool hasServerModule = HasDedicatedServerModule();
            if (!hasServerModule)
            {
                Debug.Log("[Build] Windows Dedicated Server module is not installed. Building the headless-only server from the regular player instead.");
                RequireUnstrippedNetworking();
            }

            Build(ServerPath, ContentPaths.ServerScene, hasServerModule ? StandaloneBuildSubtarget.Server : StandaloneBuildSubtarget.Player);
        }

        [MenuItem("HeadBall/Build Client", priority = 3)]
        public static void BuildClient() => Build(ClientPath, ContentPaths.ClientScene, StandaloneBuildSubtarget.Player);

        private static void Build(string path, string scene, StandaloneBuildSubtarget subtarget)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                subtarget = (int)subtarget,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Building {path} failed with {report.summary.totalErrors} error(s).");
            Debug.Log($"[Build] {path}: {report.summary.totalSize / (1024 * 1024)} MB in {report.summary.totalTime.TotalSeconds:0} s.");
        }

        private static bool HasDedicatedServerModule()
        {
            string variations = Path.Combine(BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.StandaloneWindows64, BuildOptions.None), "Variations");
            return Directory.Exists(variations) && Directory.GetDirectories(variations, "win64_server_*").Length > 0;
        }

        /// <summary>
        /// FishNet's release stripping removes server callbacks from everything that is not built with the server
        /// subtarget. That would silently break a server built from the regular player.
        /// </summary>
        private static void RequireUnstrippedNetworking()
        {
            if (Configuration.Configurations.CodeStripping.StripReleaseBuilds)
                throw new BuildFailedException("Turn off 'Strip Release Builds' in the FishNet settings, or install the Windows Dedicated Server module.");
        }
    }
}
