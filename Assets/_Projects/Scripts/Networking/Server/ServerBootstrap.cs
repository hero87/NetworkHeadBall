using System;
using System.Diagnostics;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using HeadBall.Simulation;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HeadBall.Networking.Server
{
    /// <summary>
    /// Entry point of the dedicated server executable. Never creates a window or a local player.
    /// Arguments: -port &lt;number&gt;, -bind &lt;ipv4&gt;, -matchlog.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ServerBootstrap : MonoBehaviour
    {
        private const int ServerFrameRate = 240;
        private const ushort ClientTimeoutSeconds = 8;

        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private ServerMatchRunner _runner;

        private float _nextReport;
        private int _reportedMisses, _reportedMerges;
        private bool _logMatch;

        private void Start()
        {
            if (!Application.isBatchMode && !Application.isEditor)
            {
                RelaunchHeadless();
                return;
            }

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = ServerFrameRate;
            _logMatch = LaunchOptions.Has("-matchlog");

            ushort port = LaunchOptions.GetPort(LaunchOptions.DefaultPort);
            string bindAddress = LaunchOptions.GetString("-bind", null);
            if (!string.IsNullOrEmpty(bindAddress))
                _networkManager.TransportManager.Transport.SetServerBindAddress(bindAddress, IPAddressType.IPv4);

            _networkManager.ServerManager.SetRemoteClientTimeout(FishNet.Managing.RemoteTimeoutType.Development, ClientTimeoutSeconds);
            _networkManager.ServerManager.OnServerConnectionState += OnServerState;
            _networkManager.ServerManager.OnRemoteConnectionState += OnRemoteState;
            _runner.PhaseChanged += OnPhaseChanged;

            if (!_networkManager.ServerManager.StartConnection(port))
                Fail($"could not open port {port}");
        }

        private void OnDestroy()
        {
            if (_runner != null) _runner.PhaseChanged -= OnPhaseChanged;
            if (_networkManager == null || _networkManager.ServerManager == null) return;
            _networkManager.ServerManager.OnServerConnectionState -= OnServerState;
            _networkManager.ServerManager.OnRemoteConnectionState -= OnRemoteState;
        }

        private void Update()
        {
            if (!_logMatch || Time.unscaledTime < _nextReport) return;
            _nextReport = Time.unscaledTime + 5f;

            WorldState state = _runner.AuthoritativeState;
            int missed = _runner.MissedInputs - _reportedMisses;
            int merged = _runner.MergedInputs - _reportedMerges;
            _reportedMisses = _runner.MissedInputs;
            _reportedMerges = _runner.MergedInputs;
            Debug.Log($"[Server] tick={state.Tick} phase={state.Match.Phase} clock={state.Match.ClockTicks / (float)GameplaySettings.TickRate:0.0}s " +
                      $"score={state.Match.BlueScore}-{state.Match.RedScore} missedInputs5s={missed} mergedInputs5s={merged}");
        }

        private void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
                Debug.Log($"[Server] READY on port {_networkManager.TransportManager.Transport.GetPort()} at {GameplaySettings.TickRate} ticks/s.");
            else if (args.ConnectionState == LocalConnectionState.Stopped)
                Fail("transport stopped (is the port already in use?)");
        }

        private void OnRemoteState(NetworkConnection connection, RemoteConnectionStateArgs args)
            => Debug.Log($"[Server] Client {args.ConnectionId} {(args.ConnectionState == RemoteConnectionState.Started ? "connected" : "disconnected")}.");

        private void OnPhaseChanged(MatchState before, MatchState now)
        {
            if (now.Phase == MatchPhase.GoalScored)
                Debug.Log($"[Server] GOAL {now.LastScorer} -> {now.BlueScore}-{now.RedScore}");
            else if (now.Phase == MatchPhase.Finished)
                Debug.Log($"[Server] FINISHED {now.BlueScore}-{now.RedScore} winner={now.Winner}");
            else
                Debug.Log($"[Server] Phase {before.Phase} -> {now.Phase}");
        }

        private static void Fail(string reason)
        {
            Debug.LogError($"[Server] Stopped: {reason}.");
            if (!Application.isEditor) Application.Quit(1);
        }

        /// <summary>
        /// The regular Windows player opens a window unless told otherwise. If someone double-clicks the server,
        /// start it again without graphics so that it always runs headless.
        /// </summary>
        private static void RelaunchHeadless()
        {
            try
            {
                string[] arguments = Environment.GetCommandLineArgs();
                var startInfo = new ProcessStartInfo
                {
                    FileName = Process.GetCurrentProcess().MainModule.FileName,
                    Arguments = $"-batchmode -nographics -logFile server.log {string.Join(" ", arguments, 1, arguments.Length - 1)}",
                    UseShellExecute = false
                };
                Process.Start(startInfo);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Server] Could not restart headless: {exception.Message}. Use StartServer.bat instead.");
            }

            Application.Quit();
        }
    }
}
