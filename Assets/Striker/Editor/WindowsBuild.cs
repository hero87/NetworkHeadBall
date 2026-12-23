using System;
using System.IO;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Managing.Server;
using FishNet.Managing.Timing;
using FishNet.Transporting.Tugboat;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Striker.Editor
{
    public static partial class WindowsBuild
    {
        const string Root = "Assets/Striker/";
        const string ServerScene = Root + "MatchServer.unity";
        const string GameScene = Root + "Stadium.unity";
        const string Output = "Builds/Striker/";

        static T Asset<T>(string name) where T : ScriptableObject
        {
            string path = Root + name + ".asset";
            var data = AssetDatabase.LoadAssetAtPath<T>(path);
            if (data) return data;
            data = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(data,path);
            return data;
        }

        static Session CreateSession(bool dedicated)
        {
            var go = new GameObject("Match • FishNet");
            go.AddComponent<Tugboat>();
            go.AddComponent<ServerManager>().SetStartOnHeadless(false);
            go.AddComponent<TimeManager>().SetTickRate(MatchRules.Hz);
            go.AddComponent<NetworkManager>().SpawnablePrefabs = Asset<SinglePrefabObjects>("EmptyRegistry");
            var session = go.AddComponent<Session>();
            session.rules = Asset<MatchRules>("Arcade");
            session.dedicated = dedicated;
            return session;
        }

        [MenuItem("Striker/Build Windows server")]
        public static void Server()
        {
            if (!File.Exists(ServerScene))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                CreateSession(true);
                EditorSceneManager.SaveScene(scene,ServerScene);
            }
            AssetDatabase.SaveAssets();
            Build(ServerScene,"Server/StrikerServer.exe",true);
        }

        static void Build(string scene, string file, bool server)
        {
            var native = server && BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,BuildTarget.StandaloneWindows64)
                && Directory.Exists(Path.Combine(EditorApplication.applicationContentsPath,
                    "PlaybackEngines/WindowsStandaloneSupport/Variations/win64_server_nondevelopment_mono"));
            var settings = new BuildPlayerOptions {
                scenes = new[] { scene },
                target = BuildTarget.StandaloneWindows64,
                subtarget = (int)(native ? StandaloneBuildSubtarget.Server : StandaloneBuildSubtarget.Player),
                locationPathName = Output + file,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(settings);
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("Build failed for " + file);
            Debug.Log($"Built {file} ({report.summary.totalSize} bytes)");
        }
    }
}
