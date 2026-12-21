using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using NetworkHeadBall.Config;
using NetworkHeadBall.Gameplay;
using UnityEngine;

namespace NetworkHeadBall.Networking
{
    /// <summary>
    /// Server-authoritative 1v1 match state machine and lifecycle controller.
    /// Owns player spawning, team assignment, ball spawning, countdown, 90-second timer,
    /// goal validation, score tracking, match completion, winner/draw resolution, rematch voting,
    /// and graceful disconnect recovery.
    /// </summary>
    public class MatchNetworkManager : NetworkBehaviour
    {
        public static MatchNetworkManager Instance { get; private set; }

        [Header("Config & Prefabs")]
        [SerializeField] private GameConfig _config;
        [SerializeField] private NetworkObject _bluePlayerPrefab;
        [SerializeField] private NetworkObject _redPlayerPrefab;
        [SerializeField] private NetworkObject _ballPrefab;

        // Authoritative replicated match state
        public readonly SyncVar<MatchState> State = new SyncVar<MatchState>(MatchState.WaitingForPlayers);
        public readonly SyncVar<int> BlueScore = new SyncVar<int>(0);
        public readonly SyncVar<int> RedScore = new SyncVar<int>(0);
        public readonly SyncVar<float> MatchTimeRemaining = new SyncVar<float>(90f);
        public readonly SyncVar<int> CountdownValue = new SyncVar<int>(0);
        public readonly SyncVar<TeamSide> LastScoringTeam = new SyncVar<TeamSide>(TeamSide.None);
        public readonly SyncVar<TeamSide> WinnerTeam = new SyncVar<TeamSide>(TeamSide.None);
        public readonly SyncVar<int> ConnectedPlayersCount = new SyncVar<int>(0);
        public readonly SyncVar<int> RematchReadyCount = new SyncVar<int>(0);
        public readonly SyncVar<int> BlueClientId = new SyncVar<int>(-1);
        public readonly SyncVar<int> RedClientId = new SyncVar<int>(-1);
        public readonly SyncVar<string> StatusBanner = new SyncVar<string>("WAITING FOR PLAYERS (0/2)");

        // Client UI & Audio/VFX events
        public event Action<MatchState> OnMatchStateChanged;
        public event Action<int, int> OnScoreChanged;
        public event Action<float> OnTimerChanged;
        public event Action<int> OnCountdownTicked;
        public event Action<TeamSide, int, int> OnGoalScoredEvent;
        public event Action<TeamSide, int, int> OnMatchEndedEvent;
        public event Action OnWhistleBlown;
        public event Action<int> OnRematchCountChanged;
        public event Action<string> OnStatusBannerChanged;

        public MatchState CurrentMatchState => State.Value;
        public GameConfig Config => _config;

        // Server-only authoritative tracking
        private readonly Dictionary<TeamSide, NetworkConnection> _teamConnections = new Dictionary<TeamSide, NetworkConnection>();
        private readonly Dictionary<int, PlayerController> _spawnedPlayersByClientId = new Dictionary<int, PlayerController>();
        private readonly HashSet<int> _rematchReadyClientIds = new HashSet<int>();
        private BallController _spawnedBall;

        private float _phaseTimer;
        private int _lastBroadcastCountdown = -1;
        private bool _goalLockedForRound;
        private bool _isPostGoalCountdown;
        private float _matchDurationOverride = -1f;

        private float GetEffectiveMatchDuration()
        {
            if (_matchDurationOverride > 0f)
                return _matchDurationOverride;
            return _config != null ? _config.MatchDurationSeconds : 90f;
        }

        private void ParseServerMatchArgs()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-matchDuration", StringComparison.OrdinalIgnoreCase) &&
                    float.TryParse(args[i + 1], out float parsed) && parsed >= 5f)
                {
                    _matchDurationOverride = parsed;
                    Debug.Log($"[MatchManager] Match duration overridden via CLI: {_matchDurationOverride:F1}s");
                }
            }
        }

        private void Awake()
        {
            Instance = this;

            State.OnChange += HandleStateSyncChanged;
            BlueScore.OnChange += HandleScoreSyncChanged;
            RedScore.OnChange += HandleScoreSyncChanged;
            MatchTimeRemaining.OnChange += HandleTimerSyncChanged;
            CountdownValue.OnChange += HandleCountdownSyncChanged;
            RematchReadyCount.OnChange += HandleRematchSyncChanged;
            StatusBanner.OnChange += HandleStatusBannerSyncChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            State.OnChange -= HandleStateSyncChanged;
            BlueScore.OnChange -= HandleScoreSyncChanged;
            RedScore.OnChange -= HandleScoreSyncChanged;
            MatchTimeRemaining.OnChange -= HandleTimerSyncChanged;
            CountdownValue.OnChange -= HandleCountdownSyncChanged;
            RematchReadyCount.OnChange -= HandleRematchSyncChanged;
            StatusBanner.OnChange -= HandleStatusBannerSyncChanged;
        }

        public void SetReferences(GameConfig config, NetworkObject bluePrefab, NetworkObject redPrefab, NetworkObject ballPrefab)
        {
            _config = config;
            _bluePlayerPrefab = bluePrefab;
            _redPlayerPrefab = redPrefab;
            _ballPrefab = ballPrefab;
        }

        public TeamSide GetLocalPlayerTeam()
        {
            if (ClientManager == null || ClientManager.Connection == null || !ClientManager.Connection.IsValid)
                return TeamSide.None;

            int localId = ClientManager.Connection.ClientId;
            if (BlueClientId.Value == localId) return TeamSide.Blue;
            if (RedClientId.Value == localId) return TeamSide.Red;
            return TeamSide.None;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            ParseServerMatchArgs();

            _teamConnections.Clear();
            _spawnedPlayersByClientId.Clear();
            _rematchReadyClientIds.Clear();

            BlueScore.Value = 0;
            RedScore.Value = 0;
            MatchTimeRemaining.Value = GetEffectiveMatchDuration();
            CountdownValue.Value = 0;
            LastScoringTeam.Value = TeamSide.None;
            WinnerTeam.Value = TeamSide.None;
            ConnectedPlayersCount.Value = 0;
            RematchReadyCount.Value = 0;
            BlueClientId.Value = -1;
            RedClientId.Value = -1;
            State.Value = MatchState.WaitingForPlayers;
            StatusBanner.Value = "WAITING FOR PLAYERS (0/2)";

            ServerManager.OnRemoteConnectionState += ServerManager_OnRemoteConnectionState;
            SceneManager.OnClientLoadedStartScenes += SceneManager_OnClientLoadedStartScenes;
            TimeManager.OnTick += Server_OnTick;

            EnsureBallSpawned();
            Debug.Log("[MatchManager] Server match manager initialized and ready for 2 players.");
        }

        public override void OnStopServer()
        {
            base.OnStopServer();

            if (ServerManager != null)
                ServerManager.OnRemoteConnectionState -= ServerManager_OnRemoteConnectionState;
            if (SceneManager != null)
                SceneManager.OnClientLoadedStartScenes -= SceneManager_OnClientLoadedStartScenes;
            if (TimeManager != null)
                TimeManager.OnTick -= Server_OnTick;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            // Push initial replicated state to UI
            OnMatchStateChanged?.Invoke(State.Value);
            OnScoreChanged?.Invoke(BlueScore.Value, RedScore.Value);
            OnTimerChanged?.Invoke(MatchTimeRemaining.Value);
            OnStatusBannerChanged?.Invoke(StatusBanner.Value);
            OnRematchCountChanged?.Invoke(RematchReadyCount.Value);
        }

        public void RegisterPlayer(PlayerController player)
        {
            if (player != null && player.Owner != null && player.Owner.IsValid)
                _spawnedPlayersByClientId[player.Owner.ClientId] = player;
        }

        public void UnregisterPlayer(PlayerController player)
        {
            if (player == null)
                return;

            int keyToRemove = -1;
            foreach (var kvp in _spawnedPlayersByClientId)
            {
                if (kvp.Value == player)
                {
                    keyToRemove = kvp.Key;
                    break;
                }
            }
            if (keyToRemove != -1)
                _spawnedPlayersByClientId.Remove(keyToRemove);
        }

        private void EnsureBallSpawned()
        {
            if (_spawnedBall != null && _spawnedBall.IsSpawned)
                return;

            if (_ballPrefab == null)
            {
                Debug.LogError("[MatchManager] Ball prefab is not assigned!");
                return;
            }

            NetworkObject ballNob = Instantiate(_ballPrefab, ArenaBounds.BallKickoffPosition, Quaternion.identity);
            ServerManager.Spawn(ballNob);
            _spawnedBall = ballNob.GetComponent<BallController>();
            _spawnedBall?.ServerResetToKickoff(ArenaBounds.BallKickoffPosition, freeze: false);
        }

        private void SceneManager_OnClientLoadedStartScenes(NetworkConnection conn, bool asServer)
        {
            if (!asServer || conn == null || !conn.IsValid)
                return;

            // Prevent duplicate spawn for same client
            if (_spawnedPlayersByClientId.ContainsKey(conn.ClientId))
                return;

            TeamSide assignedTeam = AssignOpenTeamSlot(conn);
            if (assignedTeam == TeamSide.None)
            {
                Debug.LogWarning($"[MatchManager] Match is full; client {conn.ClientId} connected as spectator.");
                return;
            }

            SpawnPlayerForTeam(conn, assignedTeam);
            UpdatePlayerCountsAndMatchStart();
        }

        private TeamSide AssignOpenTeamSlot(NetworkConnection conn)
        {
            if (!_teamConnections.ContainsKey(TeamSide.Blue))
            {
                _teamConnections[TeamSide.Blue] = conn;
                BlueClientId.Value = conn.ClientId;
                return TeamSide.Blue;
            }

            if (!_teamConnections.ContainsKey(TeamSide.Red))
            {
                _teamConnections[TeamSide.Red] = conn;
                RedClientId.Value = conn.ClientId;
                return TeamSide.Red;
            }

            return TeamSide.None;
        }

        private void SpawnPlayerForTeam(NetworkConnection conn, TeamSide team)
        {
            NetworkObject prefab = team == TeamSide.Blue ? _bluePlayerPrefab : _redPlayerPrefab;
            Vector2 spawnPos = team == TeamSide.Blue ? ArenaBounds.BlueSpawnPosition : ArenaBounds.RedSpawnPosition;

            if (prefab == null)
            {
                Debug.LogError($"[MatchManager] Missing prefab for team {team}!");
                return;
            }

            NetworkObject nob = Instantiate(prefab, spawnPos, Quaternion.identity);
            PlayerController pc = nob.GetComponent<PlayerController>();
            if (pc != null)
                pc.Team.Value = team;

            ServerManager.Spawn(nob, conn);
            SceneManager.AddOwnerToDefaultScene(nob);

            if (pc != null)
                _spawnedPlayersByClientId[conn.ClientId] = pc;

            Debug.Log($"[MatchManager] PLAYER_SPAWNED clientId={conn.ClientId} team={team} pos={spawnPos}");
        }

        private void ServerManager_OnRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState != RemoteConnectionState.Stopped)
                return;

            Debug.Log($"[MatchManager] Client disconnected: clientId={conn.ClientId}");
            _rematchReadyClientIds.Remove(conn.ClientId);
            RematchReadyCount.Value = _rematchReadyClientIds.Count;

            TeamSide removedTeam = TeamSide.None;
            if (_teamConnections.TryGetValue(TeamSide.Blue, out var blueConn) && blueConn == conn)
            {
                _teamConnections.Remove(TeamSide.Blue);
                BlueClientId.Value = -1;
                removedTeam = TeamSide.Blue;
            }
            else if (_teamConnections.TryGetValue(TeamSide.Red, out var redConn) && redConn == conn)
            {
                _teamConnections.Remove(TeamSide.Red);
                RedClientId.Value = -1;
                removedTeam = TeamSide.Red;
            }

            if (_spawnedPlayersByClientId.TryGetValue(conn.ClientId, out var player) && player != null)
            {
                if (player.IsSpawned)
                    ServerManager.Despawn(player.NetworkObject);
                _spawnedPlayersByClientId.Remove(conn.ClientId);
            }

            if (removedTeam != TeamSide.None)
            {
                ConnectedPlayersCount.Value = _teamConnections.Count;
                ResetToWaitingAfterDisconnect();
            }
        }

        private void UpdatePlayerCountsAndMatchStart()
        {
            ConnectedPlayersCount.Value = _teamConnections.Count;

            if (_teamConnections.Count < 2)
            {
                State.Value = MatchState.WaitingForPlayers;
                StatusBanner.Value = $"WAITING FOR OPPONENT ({_teamConnections.Count}/2)";
                EnsureBallSpawned();
                return;
            }

            // Both players connected -> Start full match!
            StartNewMatchServer();
        }

        private void ResetToWaitingAfterDisconnect()
        {
            _goalLockedForRound = false;
            _rematchReadyClientIds.Clear();
            RematchReadyCount.Value = 0;
            BlueScore.Value = 0;
            RedScore.Value = 0;
            MatchTimeRemaining.Value = GetEffectiveMatchDuration();
            CountdownValue.Value = 0;
            WinnerTeam.Value = TeamSide.None;
            LastScoringTeam.Value = TeamSide.None;
            State.Value = MatchState.WaitingForPlayers;
            StatusBanner.Value = _teamConnections.Count == 1
                ? "OPPONENT DISCONNECTED - WAITING (1/2)"
                : "WAITING FOR PLAYERS (0/2)";

            ResetPositionsServer(freezeBall: false);
            Debug.Log($"[MatchManager] MATCH_RESET_WAITING connected={_teamConnections.Count}");
        }

        [Server]
        private void StartNewMatchServer()
        {
            EnsureBallSpawned();
            _rematchReadyClientIds.Clear();
            RematchReadyCount.Value = 0;
            BlueScore.Value = 0;
            RedScore.Value = 0;
            WinnerTeam.Value = TeamSide.None;
            LastScoringTeam.Value = TeamSide.None;
            MatchTimeRemaining.Value = GetEffectiveMatchDuration();

            BeginCountdownServer(isPostGoal: false);
            Debug.Log("[MatchManager] MATCH_STARTING_COUNTDOWN");
        }

        [Server]
        private void BeginCountdownServer(bool isPostGoal)
        {
            _goalLockedForRound = false;
            _isPostGoalCountdown = isPostGoal;
            _phaseTimer = _config != null
                ? (isPostGoal ? _config.PostGoalCountdownSeconds : _config.CountdownSeconds)
                : (isPostGoal ? 1.5f : 3f);

            _lastBroadcastCountdown = -1;
            State.Value = MatchState.Countdown;
            StatusBanner.Value = isPostGoal ? "GET READY!" : "MATCH STARTING";
            ResetPositionsServer(freezeBall: true);
        }

        [Server]
        private void ResetPositionsServer(bool freezeBall)
        {
            foreach (var kvp in _spawnedPlayersByClientId)
            {
                PlayerController pc = kvp.Value;
                if (pc == null || !pc.IsSpawned)
                    continue;

                Vector2 spawnPos = pc.Team.Value == TeamSide.Blue
                    ? ArenaBounds.BlueSpawnPosition
                    : ArenaBounds.RedSpawnPosition;
                pc.ServerResetToPosition(spawnPos);
            }

            EnsureBallSpawned();
            _spawnedBall?.ServerResetToKickoff(ArenaBounds.BallKickoffPosition, freeze: freezeBall);
        }

        private void Server_OnTick()
        {
            if (!IsServerInitialized)
                return;

            float dt = (float)TimeManager.TickDelta;

            switch (State.Value)
            {
                case MatchState.Countdown:
                    TickCountdown(dt);
                    break;
                case MatchState.Playing:
                    TickPlaying(dt);
                    break;
                case MatchState.GoalScored:
                    TickGoalCelebration(dt);
                    break;
            }
        }

        private void TickCountdown(float dt)
        {
            _phaseTimer -= dt;
            int ceilSec = Mathf.Max(0, Mathf.CeilToInt(_phaseTimer));
            if (ceilSec != _lastBroadcastCountdown && ceilSec > 0)
            {
                _lastBroadcastCountdown = ceilSec;
                CountdownValue.Value = ceilSec;
                RpcPlayCountdownBeep(ceilSec);
            }

            if (_phaseTimer <= 0f)
            {
                CountdownValue.Value = 0;
                State.Value = MatchState.Playing;
                StatusBanner.Value = string.Empty;
                _goalLockedForRound = false;
                if (_spawnedBall != null)
                    _spawnedBall.ServerResetToKickoff(ArenaBounds.BallKickoffPosition, freeze: false);

                RpcPlayWhistle();
                Debug.Log($"[MatchManager] MATCH_PLAYING timeRemaining={MatchTimeRemaining.Value:F1}");
            }
        }

        private void TickPlaying(float dt)
        {
            float nextTime = Mathf.Max(0f, MatchTimeRemaining.Value - dt);
            MatchTimeRemaining.Value = nextTime;

            if (nextTime <= 0f)
            {
                FinishMatchServer();
            }
        }

        private void TickGoalCelebration(float dt)
        {
            _phaseTimer -= dt;
            if (_phaseTimer <= 0f)
            {
                if (MatchTimeRemaining.Value <= 0f)
                    FinishMatchServer();
                else
                    BeginCountdownServer(isPostGoal: true);
            }
        }

        /// <summary>
        /// Server-only authoritative goal registration with strict anti-duplicate guard.
        /// </summary>
        [Server]
        public void ServerRegisterGoal(TeamSide scoringTeam)
        {
            if (State.Value != MatchState.Playing || _goalLockedForRound || scoringTeam == TeamSide.None)
                return;

            _goalLockedForRound = true;
            LastScoringTeam.Value = scoringTeam;

            if (scoringTeam == TeamSide.Blue)
                BlueScore.Value++;
            else if (scoringTeam == TeamSide.Red)
                RedScore.Value++;

            State.Value = MatchState.GoalScored;
            _phaseTimer = _config != null ? _config.GoalCelebrationSeconds : 2.4f;
            StatusBanner.Value = scoringTeam == TeamSide.Blue ? "BLUE SCORES!" : "RED SCORES!";

            RpcNotifyGoalScored((byte)scoringTeam, BlueScore.Value, RedScore.Value);
            Debug.Log($"[MatchManager] GOAL_SCORED team={scoringTeam} score={BlueScore.Value}-{RedScore.Value}");
        }

        [Server]
        private void FinishMatchServer()
        {
            _goalLockedForRound = true;
            State.Value = MatchState.MatchEnded;
            _rematchReadyClientIds.Clear();
            RematchReadyCount.Value = 0;

            TeamSide winner;
            if (BlueScore.Value > RedScore.Value)
                winner = TeamSide.Blue;
            else if (RedScore.Value > BlueScore.Value)
                winner = TeamSide.Red;
            else
                winner = TeamSide.None; // Draw

            WinnerTeam.Value = winner;
            StatusBanner.Value = winner == TeamSide.None ? "DRAW!" : (winner == TeamSide.Blue ? "BLUE WINS!" : "RED WINS!");

            RpcNotifyMatchEnded((byte)winner, BlueScore.Value, RedScore.Value);
            Debug.Log($"[MatchManager] MATCH_ENDED winner={winner} finalScore={BlueScore.Value}-{RedScore.Value}");
        }

        /// <summary>
        /// Client requests a rematch after MatchEnded. Validated strictly by sender connection on server.
        /// </summary>
        [ServerRpc(RequireOwnership = false)]
        public void ServerRequestRematch(NetworkConnection sender = null)
        {
            if (State.Value != MatchState.MatchEnded)
                return;
            if (sender == null || !sender.IsValid)
                return;

            bool isActivePlayer = (_teamConnections.TryGetValue(TeamSide.Blue, out var b) && b == sender) ||
                                  (_teamConnections.TryGetValue(TeamSide.Red, out var r) && r == sender);
            if (!isActivePlayer)
                return;

            if (_rematchReadyClientIds.Add(sender.ClientId))
            {
                RematchReadyCount.Value = _rematchReadyClientIds.Count;
                Debug.Log($"[MatchManager] REMATCH_VOTE clientId={sender.ClientId} ready={RematchReadyCount.Value}/2");

                if (_rematchReadyClientIds.Count >= 2 && _teamConnections.Count >= 2)
                {
                    StartNewMatchServer();
                }
            }
        }

        #region Client Notifications (RPCs & SyncVar Handlers)

        [ObserversRpc(BufferLast = false)]
        private void RpcPlayCountdownBeep(int number)
        {
            OnCountdownTicked?.Invoke(number);
        }

        [ObserversRpc(BufferLast = false)]
        private void RpcPlayWhistle()
        {
            OnWhistleBlown?.Invoke();
        }

        [ObserversRpc(BufferLast = false)]
        private void RpcNotifyGoalScored(byte scoringTeamByte, int blueScore, int redScore)
        {
            OnGoalScoredEvent?.Invoke((TeamSide)scoringTeamByte, blueScore, redScore);
        }

        [ObserversRpc(BufferLast = false)]
        private void RpcNotifyMatchEnded(byte winnerTeamByte, int blueScore, int redScore)
        {
            OnMatchEndedEvent?.Invoke((TeamSide)winnerTeamByte, blueScore, redScore);
        }

        private void HandleStateSyncChanged(MatchState prev, MatchState next, bool asServer)
        {
            if (!asServer)
                OnMatchStateChanged?.Invoke(next);
        }

        private void HandleScoreSyncChanged(int prev, int next, bool asServer)
        {
            if (!asServer)
                OnScoreChanged?.Invoke(BlueScore.Value, RedScore.Value);
        }

        private void HandleTimerSyncChanged(float prev, float next, bool asServer)
        {
            if (!asServer)
                OnTimerChanged?.Invoke(next);
        }

        private void HandleCountdownSyncChanged(int prev, int next, bool asServer)
        {
            if (!asServer && next == 0)
                OnCountdownTicked?.Invoke(0);
        }

        private void HandleRematchSyncChanged(int prev, int next, bool asServer)
        {
            if (!asServer)
                OnRematchCountChanged?.Invoke(next);
        }

        private void HandleStatusBannerSyncChanged(string prev, string next, bool asServer)
        {
            if (!asServer)
                OnStatusBannerChanged?.Invoke(next);
        }

        #endregion
    }
}
