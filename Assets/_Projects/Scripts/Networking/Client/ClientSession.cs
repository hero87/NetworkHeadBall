using System;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

namespace HeadBall.Networking.Client
{
    public enum SessionState
    {
        Offline,
        Connecting,
        Connected
    }

    /// <summary>Connects to a dedicated server and reports, in plain words, how that is going.</summary>
    [DisallowMultipleComponent]
    public sealed class ClientSession : MonoBehaviour
    {
        private const float ConnectTimeoutSeconds = 8f;
        private const ushort ServerTimeoutSeconds = 8;

        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private ClientMatchRunner _runner;

        private float _connectDeadline;
        private bool _leaving;
        private string _pendingMessage;

        /// <summary>State and a message suitable for display. The message may be empty.</summary>
        public event Action<SessionState, string> StateChanged;

        public SessionState State { get; private set; } = SessionState.Offline;

        private void OnEnable()
        {
            _networkManager.ClientManager.SetRemoteServerTimeout(RemoteTimeoutType.Development, ServerTimeoutSeconds);
            _networkManager.ClientManager.OnClientConnectionState += OnConnectionState;
            _networkManager.ClientManager.RegisterBroadcast<ServerNotice>(OnServerNotice);
        }

        private void OnDisable()
        {
            if (_networkManager == null || _networkManager.ClientManager == null) return;
            _networkManager.ClientManager.OnClientConnectionState -= OnConnectionState;
            _networkManager.ClientManager.UnregisterBroadcast<ServerNotice>(OnServerNotice);
        }

        private void Update()
        {
            if (State == SessionState.Connecting && Time.unscaledTime > _connectDeadline)
                Close("No answer from the server.");
        }

        public void Connect(string address, ushort port)
        {
            if (State != SessionState.Offline) return;

            _leaving = false;
            _pendingMessage = null;
            _connectDeadline = Time.unscaledTime + ConnectTimeoutSeconds;
            SetState(SessionState.Connecting, $"Connecting to {address}:{port}...");

            if (!_networkManager.ClientManager.StartConnection(address, port))
                SetState(SessionState.Offline, "Still closing the last connection. Try again.");
        }

        public void Disconnect()
        {
            if (State == SessionState.Offline) return;
            Close(string.Empty);
        }

        private void Close(string message)
        {
            _leaving = true;
            _pendingMessage = message;
            if (!_networkManager.ClientManager.StopConnection())
                SetState(SessionState.Offline, message);
        }

        private void OnConnectionState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState != LocalConnectionState.Stopped || State == SessionState.Offline) return;

            string message = _pendingMessage;
            if (message == null)
                message = State == SessionState.Connecting ? "Could not reach the server." : "Connection to the server was lost.";
            else if (!_leaving && message.Length == 0)
                message = "Disconnected.";
            SetState(SessionState.Offline, message);
        }

        private void OnServerNotice(ServerNotice notice, Channel channel)
        {
            if (notice.Type == ServerNoticeType.ServerFull)
            {
                _pendingMessage = "This match already has two players.";
                return;
            }

            if (notice.SettingsHash != _runner.Settings.ComputeHash())
            {
                Close("The server runs a different game version.");
                return;
            }

            SetState(SessionState.Connected, "Connected");
        }

        private void SetState(SessionState state, string message)
        {
            State = state;
            if (!string.IsNullOrEmpty(message)) Debug.Log($"[Session] {state}: {message}");
            StateChanged?.Invoke(state, message);
        }
    }
}
