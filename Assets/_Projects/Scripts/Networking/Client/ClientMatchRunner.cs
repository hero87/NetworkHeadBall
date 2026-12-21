using System;
using FishNet.Managing;
using FishNet.Managing.Predicting;
using HeadBall.Simulation;
using UnityEngine;

namespace HeadBall.Networking.Client
{
    /// <summary>
    /// Predicts the whole world on the client. Every tick:
    /// 1. If a server snapshot is due, FishNet rewinds to it and replays the local inputs since then.
    /// 2. The new local input is sent and simulated immediately.
    /// The opponent is extrapolated from their last known buttons, so ball and both players always share one timeline and
    /// a collision looks the same as it is computed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ClientMatchRunner : MonoBehaviour, IMatchRunner
    {
        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private PredictionManager _predictionManager;
        [SerializeField] private GameplaySettings _settings;

        private readonly PredictedEventFilter _eventFilter = new PredictedEventFilter();
        private MatchSimulation _simulation;
        private NetworkPlayer _localPlayer;
        private IPlayerInputSource _inputSource;

        private WorldState _previous;
        private WorldState _current;
        private WorldState _beforeCorrection;
        private PlayerButtons _blueInput;
        private PlayerButtons _redInput;
        private bool _snapshotApplied;
        private int _replayedTicks;

        /// <summary>A one-off occurrence in the predicted world, already filtered for duplicates.</summary>
        public event Action<SimulationEvent> EventRaised;

        /// <summary>The prediction was corrected. Arguments: old and new state for the same tick.</summary>
        public event Action<WorldState, WorldState> Corrected;

        /// <summary>True once the local player exists and the first server snapshot arrived.</summary>
        public bool IsRunning { get; private set; }

        public TeamSide LocalSide => _localPlayer != null ? _localPlayer.Side : TeamSide.None;
        public GameplaySettings Settings => _settings;
        public PredictionStats Stats { get; } = new PredictionStats();

        /// <summary>World one tick before <see cref="Current"/>, for interpolation between ticks.</summary>
        public ref readonly WorldState Previous => ref _previous;

        /// <summary>Latest predicted world.</summary>
        public ref readonly WorldState Current => ref _current;

        /// <summary>Latest snapshot received from the server.</summary>
        public WorldState AuthoritativeState { get; private set; }

        /// <summary>Progress from <see cref="Previous"/> to <see cref="Current"/> at this moment.</summary>
        public float TickAlpha => Mathf.Clamp01((float)_networkManager.TimeManager.GetTickPercentAsDouble());

        public long RoundTripTime => _networkManager.TimeManager.RoundTripTime;

        private void Awake()
        {
            _simulation = new MatchSimulation(_settings, isAuthoritative: false);
            ResetWorld();
        }

        private void OnEnable()
        {
            _networkManager.RegisterInstance(this);
            _networkManager.TimeManager.OnTick += OnTick;
            _predictionManager.OnPreReconcile += OnPreReconcile;
            _predictionManager.OnPostReplicateReplay += OnPostReplicateReplay;
            _predictionManager.OnPostReconcile += OnPostReconcile;
        }

        private void OnDisable()
        {
            if (_networkManager == null) return;
            _networkManager.UnregisterInstance<ClientMatchRunner>();
            if (_networkManager.TimeManager != null) _networkManager.TimeManager.OnTick -= OnTick;
            if (_predictionManager == null) return;
            _predictionManager.OnPreReconcile -= OnPreReconcile;
            _predictionManager.OnPostReplicateReplay -= OnPostReplicateReplay;
            _predictionManager.OnPostReconcile -= OnPostReconcile;
        }

        public void SetInputSource(IPlayerInputSource source) => _inputSource = source;

        public void AddPlayer(NetworkPlayer player)
        {
            if (!player.IsOwner) return;
            _localPlayer = player;
            ResetWorld();
        }

        public void RemovePlayer(NetworkPlayer player)
        {
            if (_localPlayer != player) return;
            _localPlayer = null;
            ResetWorld();
        }

        public void ApplyInput(TeamSide side, PlayerButtons buttons)
        {
            if (side == TeamSide.Red) _redInput = buttons;
            else _blueInput = buttons;
        }

        public void ApplyAuthoritativeState(in WorldState state)
        {
            AuthoritativeState = state;
            _current = state;
            // Until a replayed input says otherwise, both players keep holding what they held in the snapshot.
            _blueInput = state.Blue.HeldButtons;
            _redInput = state.Red.HeldButtons;
            _snapshotApplied = true;
        }

        private void OnTick()
        {
            if (_localPlayer == null || !_networkManager.IsClientStarted) return;

            PlayerButtons input = _inputSource != null ? _inputSource.ConsumeTickInput() : PlayerButtons.None;
            // Sending starts right away, even before the first snapshot, so the server can fill its input buffer.
            _localPlayer.SimulateInput(input);
            if (!IsRunning) return;

            _previous = _current;
            Step();
        }

        private void OnPreReconcile(uint clientTick, uint serverTick)
        {
            _beforeCorrection = _current;
            _snapshotApplied = false;
            _replayedTicks = 0;
        }

        private void OnPostReplicateReplay(uint clientTick, uint serverTick)
        {
            if (!_snapshotApplied) return;
            _replayedTicks++;
            Step();
        }

        private void OnPostReconcile(uint clientTick, uint serverTick)
        {
            if (!_snapshotApplied) return;
            if (!IsRunning)
            {
                IsRunning = true;
                _previous = _current;
                return;
            }

            bool teleported = _beforeCorrection.Match.ResetId != _current.Match.ResetId;
            if (!teleported) RecordStats();
            Corrected?.Invoke(_beforeCorrection, _current);
        }

        private void Step()
        {
            _simulation.Step(ref _current, _blueInput, _redInput);
            _blueInput &= PlayerButtons.HeldMask;
            _redInput &= PlayerButtons.HeldMask;

            SimulationEventBuffer events = _simulation.Events;
            for (int i = 0; i < events.Count; i++)
                if (IsRunning && _eventFilter.Accept(events[i], _current.Tick))
                    EventRaised?.Invoke(events[i]);
        }

        private void RecordStats()
        {
            bool localIsRed = LocalSide == TeamSide.Red;
            float blue = Vector2.Distance(_beforeCorrection.Blue.Position, _current.Blue.Position);
            float red = Vector2.Distance(_beforeCorrection.Red.Position, _current.Red.Position);
            float ball = Vector2.Distance(_beforeCorrection.Ball.Position, _current.Ball.Position);
            Stats.AddReconcile(_replayedTicks, localIsRed ? red : blue, localIsRed ? blue : red, ball);
        }

        private void ResetWorld()
        {
            IsRunning = false;
            _snapshotApplied = false;
            _current = _simulation.CreateInitialState();
            _previous = _current;
            AuthoritativeState = _current;
            _blueInput = _redInput = PlayerButtons.None;
            _eventFilter.Reset();
            Stats.Reset();
        }
    }
}
