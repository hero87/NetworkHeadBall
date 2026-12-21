using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NetworkHeadBall.Editor
{
    /// <summary>
    /// Automated Windows Dedicated Server and Windows Client build pipeline + launch script generator.
    /// </summary>
    public static class BuildAutomation
    {
        private const string ScenePath = "Assets/_Projects/Scenes/GameScene.unity";
        private const string BuildsRoot = "Builds";
        private const string ServerOutputDir = BuildsRoot + "/Server";
        private const string ClientOutputDir = BuildsRoot + "/Client";
        private const string ServerExePath = ServerOutputDir + "/NetworkHeadBallServer.exe";
        private const string ClientExePath = ClientOutputDir + "/NetworkHeadBall.exe";

        [MenuItem("NetworkHeadBall/2. Build Windows Dedicated Server + Client")]
        public static void BuildAll()
        {
            bool serverOk = BuildServer();
            bool clientOk = BuildClient();
            WriteLaunchScripts();

            if (!serverOk || !clientOk)
            {
                string msg = $"[BuildAutomation] Build failed! ServerOk={serverOk}, ClientOk={clientOk}";
                Debug.LogError(msg);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                return;
            }

            Debug.Log("[BuildAutomation] Both Dedicated Server and Windows Client builds succeeded!");
        }

        [MenuItem("NetworkHeadBall/Build Windows Dedicated Server Only")]
        public static bool BuildServer()
        {
            EnsureSceneExists();
            Directory.CreateDirectory(ServerOutputDir);

            bool hasNativeServerSubtarget = HasDedicatedServerModule();
            Debug.Log($"[BuildAutomation] Building Windows Dedicated Server (nativeServerModule={hasNativeServerSubtarget}) -> {ServerExePath}");

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = ServerExePath,
                target = BuildTarget.StandaloneWindows64,
                subtarget = hasNativeServerSubtarget
                    ? (int)StandaloneBuildSubtarget.Server
                    : (int)StandaloneBuildSubtarget.Player,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { "NETWORKHEADBALL_DEDICATED_SERVER" }
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            return LogBuildReport("Dedicated Server", report);
        }

        [MenuItem("NetworkHeadBall/Build Windows Client Only")]
        public static bool BuildClient()
        {
            EnsureSceneExists();
            Directory.CreateDirectory(ClientOutputDir);

            Debug.Log($"[BuildAutomation] Building Windows Client -> {ClientExePath}");

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = ClientExePath,
                target = BuildTarget.StandaloneWindows64,
                subtarget = (int)StandaloneBuildSubtarget.Player,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            return LogBuildReport("Windows Client", report);
        }

        public static void BuildAllFromCommandLine()
        {
            ProjectSetupBuilder.BuildAll();
            BuildAll();
        }

        public static void BuildClientFromCommandLine()
        {
            if (!BuildClient())
                EditorApplication.Exit(1);
        }

        private static bool HasDedicatedServerModule()
        {
            string editorDir = Path.GetDirectoryName(EditorApplication.applicationPath);
            if (string.IsNullOrEmpty(editorDir))
                return false;

            string variationsDir = Path.Combine(editorDir, "Data", "PlaybackEngines", "windowsstandalonesupport", "Variations");
            if (!Directory.Exists(variationsDir))
                return false;

            foreach (string dir in Directory.GetDirectories(variationsDir))
            {
                string name = Path.GetFileName(dir);
                if (name.IndexOf("server", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static void EnsureSceneExists()
        {
            if (!File.Exists(ScenePath))
                ProjectSetupBuilder.BuildAll();
        }

        private static bool LogBuildReport(string label, BuildReport report)
        {
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[BuildAutomation] {label} build SUCCEEDED ({summary.totalSize / (1024f * 1024f):F2} MB, {summary.totalTime.TotalSeconds:F1}s) -> {summary.outputPath}");
                return true;
            }

            Debug.LogError($"[BuildAutomation] {label} build FAILED: {summary.result} (Errors: {summary.totalErrors})");
            return false;
        }

        private static void WriteLaunchScripts()
        {
            Directory.CreateDirectory(BuildsRoot);

            File.WriteAllText(Path.Combine(BuildsRoot, "Launch_Server.bat"),
@"@echo off
title NetworkHeadBall - Dedicated Server (Port 7770)
echo Starting NetworkHeadBall Dedicated Server on port 7770...
""%~dp0Server\NetworkHeadBallServer.exe"" -batchmode -nographics -server -port 7770 -logfile ""%~dp0Server\ServerLog.txt""
");

            File.WriteAllText(Path.Combine(BuildsRoot, "Launch_Client1.bat"),
@"@echo off
start ""NetworkHeadBall Client 1"" ""%~dp0Client\NetworkHeadBall.exe"" -screen-fullscreen 0 -screen-width 1100 -screen-height 620 -ip 127.0.0.1 -port 7770 -logfile ""%~dp0Client\Client1Log.txt""
");

            File.WriteAllText(Path.Combine(BuildsRoot, "Launch_Client2.bat"),
@"@echo off
start ""NetworkHeadBall Client 2"" ""%~dp0Client\NetworkHeadBall.exe"" -screen-fullscreen 0 -screen-width 1100 -screen-height 620 -ip 127.0.0.1 -port 7770 -logfile ""%~dp0Client\Client2Log.txt""
");

            File.WriteAllText(Path.Combine(BuildsRoot, "Launch_All_3_Processes.bat"),
@"@echo off
echo Launching Dedicated Server (headless) + Player 1 Client + Player 2 Client...
start ""NetworkHeadBall Dedicated Server"" /min ""%~dp0Server\NetworkHeadBallServer.exe"" -batchmode -nographics -server -port 7770 -logfile ""%~dp0Server\ServerLog.txt""
timeout /t 2 /nobreak >nul
start ""NetworkHeadBall Player 1"" ""%~dp0Client\NetworkHeadBall.exe"" -screen-fullscreen 0 -screen-width 1024 -screen-height 576 -ip 127.0.0.1 -port 7770 -logfile ""%~dp0Client\Client1Log.txt""
start ""NetworkHeadBall Player 2"" ""%~dp0Client\NetworkHeadBall.exe"" -screen-fullscreen 0 -screen-width 1024 -screen-height 576 -ip 127.0.0.1 -port 7770 -logfile ""%~dp0Client\Client2Log.txt""
echo All 3 processes launched!
");

            Debug.Log("[BuildAutomation] Generated Windows launch scripts in Builds/.");
        }
    }
}
