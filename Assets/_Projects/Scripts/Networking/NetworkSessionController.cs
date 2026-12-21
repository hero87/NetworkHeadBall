using System;
using FishNet.Managing;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using NetworkHeadBall.Input;
using UnityEngine;
using UnityEngine.Rendering;

namespace NetworkHeadBall.Networking
{
    /// <summary>
    /// Controls Dedicated Server bootstrap, Client connection lifecycle, CLI arguments,
    /// IP/Port configuration, and connection status reporting.
    /// </summary>
    public class NetworkSessionController : MonoBehaviour
    {
        public static NetworkSessionController Instance { get; private set; }

        [Header("References")]
        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private Tugboat _tugboat;

        [Header("Defaults")]
        [SerializeField] private string _defaultAddress = "127.0.0.1";
        [SerializeField] private ushort _defaultPort = 7770;
        [SerializeField] private int _maxServerClients = 4;

        public event Action<string> OnStatusChanged;
        public event Action<bool> OnClientConnectedChanged;

        public string CurrentAddress { get; private set; }
        public ushort CurrentPort { get; private set; }
        public bool IsDedicatedServerMode { get; private set; }
        public bool IsClientConnected { get; private set; }
        public bool IsAutoTestClient { get; private set; }
        public string StatusMessage { get; private set; } = "Ready to connect";
        public long CurrentPingMs => _networkManager != null && _networkManager.TimeManager != null
            ? _networkManager.TimeManager.RoundTripTime
            : 0;

        private bool _autoConnectOnStart;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;

            if (_networkManager == null)
                _networkManager = FindAnyObjectByType<NetworkManager>();
            if (_tugboat == null && _networkManager != null)
                _tugboat = _networkManager.GetComponent<Tugboat>();

            CurrentAddress = _defaultAddress;
            CurrentPort = _defaultPort;

            ParseCommandLineArguments();
        }

        private void OnEnable()
        {
            if (_networkManager == null)
                return;

            _networkManager.ServerManager.OnServerConnectionState += HandleServerConnectionState;
            _networkManager.ClientManager.OnClientConnectionState += HandleClientConnectionState;
        }

        private void OnDisable()
        {
            if (_networkManager == null)
                return;

            _networkManager.ServerManager.OnServerConnectionState -= HandleServerConnectionState;
            _networkManager.ClientManager.OnClientConnectionState -= HandleClientConnectionState;
        }

        private void Start()
        {
            if (IsDedicatedServerMode)
            {
                ConfigureHeadlessEnvironment();
                StartDedicatedServer(CurrentPort);
            }
            else if (_autoConnectOnStart)
            {
                ConnectClient(CurrentAddress, CurrentPort);
            }
        }

        private void OnApplicationQuit()
        {
            Disconnect();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void ParseCommandLineArguments()
        {
#if UNITY_SERVER || NETWORKHEADBALL_DEDICATED_SERVER
            IsDedicatedServerMode = true;
#else
            IsDedicatedServerMode = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
#endif
            string[] args = Environment.GetCommandLineArgs();
            bool explicitClient = false;
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (string.Equals(arg, "-server", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--server", StringComparison.OrdinalIgnoreCase))
                {
                    IsDedicatedServerMode = true;
                }
                else if (string.Equals(arg, "-client", StringComparison.OrdinalIgnoreCase))
                {
                    explicitClient = true;
                }
                else if (string.Equals(arg, "-autoconnect", StringComparison.OrdinalIgnoreCase))
                {
                    explicitClient = true;
                    _autoConnectOnStart = true;
                }
                else if (string.Equals(arg, "-autotest", StringComparison.OrdinalIgnoreCase))
                {
                    explicitClient = true;
                    IsAutoTestClient = true;
                    _autoConnectOnStart = true;
                }
                else if ((string.Equals(arg, "-port", StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(arg, "--port", StringComparison.OrdinalIgnoreCase)) &&
                         i + 1 < args.Length &&
                         ushort.TryParse(args[i + 1], out ushort parsedPort))
                {
                    CurrentPort = parsedPort;
                }
                else if ((string.Equals(arg, "-ip", StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(arg, "--ip", StringComparison.OrdinalIgnoreCase)) &&
                         i + 1 < args.Length &&
                         !string.IsNullOrWhiteSpace(args[i + 1]))
                {
                    CurrentAddress = args[i + 1].Trim();
                }
            }

            if (explicitClient)
                IsDedicatedServerMode = false;
        }

        private void ConfigureHeadlessEnvironment()
        {
            // Disable audio & UI rendering overhead on dedicated server
            var listener = FindAnyObjectByType<AudioListener>();
            if (listener != null)
                listener.enabled = false;

            foreach (Canvas canvas in FindObjectsByType<Canvas>())
                canvas.gameObject.SetActive(false);

            Debug.Log($"[NetworkSession] Starting Dedicated Server on port {CurrentPort}...");
        }

        public void StartDedicatedServer(ushort port)
        {
            if (_networkManager == null || _tugboat == null)
            {
                Debug.LogError("[NetworkSession] Missing NetworkManager or Tugboat component!");
                return;
            }

            CurrentPort = port;
            _tugboat.SetPort(port);
            _tugboat.SetMaximumClients(_maxServerClients);
            _tugboat.SetTimeout(10f, asServer: true);
            SetStatus($"Starting server on port {port}...");
            _networkManager.ServerManager.StartConnection();
        }

        public void ConnectClient(string ipAddress, ushort port)
        {
            if (_networkManager == null || _tugboat == null)
            {
                SetStatus("NetworkManager missing.");
                return;
            }

            if (string.IsNullOrWhiteSpace(ipAddress))
                ipAddress = _defaultAddress;

            CurrentAddress = ipAddress.Trim();
            CurrentPort = port;

            if (_networkManager.IsClientStarted)
                _networkManager.ClientManager.StopConnection();

            _tugboat.SetClientAddress(CurrentAddress);
            _tugboat.SetPort(CurrentPort);
            _tugboat.SetTimeout(10f, asServer: false);

            SetStatus($"Connecting to {CurrentAddress}:{CurrentPort}...");
            Debug.Log($"[NetworkSession] Client connecting to {CurrentAddress}:{CurrentPort}");
            _networkManager.ClientManager.StartConnection();
        }

        public void StartLocalHost(ushort port)
        {
            if (_networkManager == null || _tugboat == null)
                return;

            CurrentAddress = "127.0.0.1";
            CurrentPort = port;
            _tugboat.SetPort(port);
            _tugboat.SetClientAddress("127.0.0.1");
            _tugboat.SetMaximumClients(_maxServerClients);
            _tugboat.SetTimeout(10f, asServer: true);
            _tugboat.SetTimeout(10f, asServer: false);

            SetStatus($"Starting local host on port {port}...");
            _networkManager.ServerManager.StartConnection();
            _networkManager.ClientManager.StartConnection();
        }

        public void Disconnect()
        {
            InputCollector.Instance?.ClearAll();

            if (_networkManager == null)
                return;

            if (_networkManager.IsClientStarted)
                _networkManager.ClientManager.StopConnection();

            if (_networkManager.IsServerStarted && !IsDedicatedServerMode)
                _networkManager.ServerManager.StopConnection(true);

            SetStatus("Disconnected");
        }

        private void HandleServerConnectionState(ServerConnectionStateArgs args)
        {
            switch (args.ConnectionState)
            {
                case LocalConnectionState.Starting:
                    SetStatus($"Server starting on port {CurrentPort}...");
                    break;
                case LocalConnectionState.Started:
                    SetStatus($"Dedicated Server listening on port {CurrentPort}");
                    Debug.Log($"[NetworkSession] SERVER_STARTED port={CurrentPort}");
                    break;
                case LocalConnectionState.Stopping:
                    SetStatus("Server stopping...");
                    break;
                case LocalConnectionState.Stopped:
                    SetStatus("Server stopped");
                    Debug.Log("[NetworkSession] SERVER_STOPPED");
                    break;
            }
        }

        private void HandleClientConnectionState(ClientConnectionStateArgs args)
        {
            switch (args.ConnectionState)
            {
                case LocalConnectionState.Starting:
                    SetStatus($"Connecting to {CurrentAddress}:{CurrentPort}...");
                    break;
                case LocalConnectionState.Started:
                    IsClientConnected = true;
                    SetStatus($"Connected to {CurrentAddress}:{CurrentPort}");
                    Debug.Log($"[NetworkSession] CLIENT_CONNECTED address={CurrentAddress}:{CurrentPort}");
                    OnClientConnectedChanged?.Invoke(true);
                    break;
                case LocalConnectionState.Stopping:
                    SetStatus("Disconnecting...");
                    break;
                case LocalConnectionState.Stopped:
                    bool wasConnected = IsClientConnected;
                    IsClientConnected = false;
                    SetStatus(wasConnected ? "Disconnected from server" : $"Connection failed ({CurrentAddress}:{CurrentPort})");
                    Debug.Log($"[NetworkSession] CLIENT_DISCONNECTED wasConnected={wasConnected}");
                    InputCollector.Instance?.ClearAll();
                    OnClientConnectedChanged?.Invoke(false);
                    break;
            }
        }

        private void SetStatus(string status)
        {
            StatusMessage = status;
            OnStatusChanged?.Invoke(status);
        }

        public void SetReferences(NetworkManager nm, Tugboat tugboat)
        {
            _networkManager = nm;
            _tugboat = tugboat;
        }
    }
}
