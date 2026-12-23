using System;
using FishNet.Managing;
using UnityEngine;

namespace Striker
{
    [RequireComponent(typeof(NetworkManager))]
    public sealed class Session : MonoBehaviour
    {
        public MatchRules rules;
        public bool dedicated;
        public ushort defaultPort = 7777;
        MatchServer server;
        public NetworkManager Network { get; private set; }

        void Awake()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Network = GetComponent<NetworkManager>();
        }

        void Start()
        {
            Network.TimeManager.SetTickRate(MatchRules.Hz);
            Network.ServerManager.SetStartOnHeadless(false);
            Network.ClientManager.SetFrameRate(60);
            if (ushort.TryParse(Launch.Value("-port"),out ushort port) && port != 0) defaultPort = port;
            if (dedicated)
                server = new MatchServer(Network,rules,defaultPort,Launch.Has("-traceMatch"));
        }

        void OnDestroy() => server?.Dispose();
    }

    public static class Launch
    {
        static readonly string[] Args = Environment.GetCommandLineArgs();
        public static bool Has(string key) => Array.IndexOf(Args,key) >= 0;
        public static string Value(string key)
        {
            int i = Array.IndexOf(Args,key);
            return i >= 0 && i+1 < Args.Length ? Args[i+1] : null;
        }
    }

    public static class Diagnostics
    {
        public static void Report(string source, MatchState s)
        {
            var w = s.Field;
            Debug.Log($"{source} tick={s.Tick} round={s.Round} {s.Phase} score={s.Blue}-{s.Red} " +
                $"left={s.TimeLeft} votes={s.Votes} blue={w.Blue.P:F2} red={w.Red.P:F2} " +
                $"ball={w.Ball.P:F2} strikes={w.Ball.StrikeId} bounces={w.Ball.BounceId}");
        }
    }
}
