using System;
using FishNet.Managing;
using HeadBall.Simulation;
using UnityEngine;

namespace HeadBall.Networking.Server
{
    /// <summary>
    /// Owns the one true world. Each network tick it collects at most one step worth of input per player, advances the
    /// simulation exactly once and hands the result to FishNet. Because the step is driven by the server clock and not
    /// by received packets, sending inputs faster cannot make a player faster.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ServerMatchRunner : MonoBehaviour, IMatchRunner
    {
        /// <summary>After this many ticks without input a player is considered to have let go of all buttons.</summary>
        private const int InputTimeoutTicks = 20;

        private sealed class Slot
        {
            public NetworkPlayer Player;
            public PlayerButtons Input;
            public int TicksWithoutInput;
            public bool HasInputForThisTick;

            public void Clear()
            {
                Player = null;
                Input = PlayerButtons.None;
                TicksWithoutInput = 0;
                HasInputForThisTick = false;
            }
        }

        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private GameplaySettings _settings;

        private readonly Slot _blue = new Slot();
        private readonly Slot _red = new Slot();
        private MatchSimulation _simulation;
        private WorldState _state;

        /// <summary>Raised when the phase changes. Arguments: previous state, new state.</summary>
        public event Action<MatchState, MatchState> PhaseChanged;

        public GameplaySettings Settings => _settings;
        public WorldState AuthoritativeState => _state;

        /// <summary>Ticks in which a connected player had no input ready. Diagnostic for connection quality.</summary>
        public int MissedInputs { get; private set; }

        /// <summary>Inputs that shared a tick with another one because too many were waiting. Diagnostic as well.</summary>
        public int MergedInputs { get; private set; }

        private void Awake()
        {
            _simulation = new MatchSimulation(_settings, isAuthoritative: true);
            _state = _simulation.CreateInitialState();
        }

        private void OnEnable()
        {
            _networkManager.RegisterInstance(this);
            _networkManager.TimeManager.OnTick += OnTick;
        }

        private void OnDisable()
        {
            if (_networkManager == null) return;
            _networkManager.UnregisterInstance<ServerMatchRunner>();
            if (_networkManager.TimeManager != null) _networkManager.TimeManager.OnTick -= OnTick;
        }

        public bool TryGetFreeSide(out TeamSide side)
        {
            side = _blue.Player == null ? TeamSide.Blue : _red.Player == null ? TeamSide.Red : TeamSide.None;
            return side != TeamSide.None;
        }

        public void AddPlayer(NetworkPlayer player)
        {
            Slot slot = GetSlot(player.Side);
            slot.Clear();
            slot.Player = player;
            ChangeConnected(player.Side, true);
        }

        public void RemovePlayer(NetworkPlayer player)
        {
            Slot slot = GetSlot(player.Side);
            if (slot.Player != player) return;
            slot.Clear();
            ChangeConnected(player.Side, false);
        }

        public void ApplyInput(TeamSide side, PlayerButtons buttons)
        {
            // FishNet also calls this with empty data when nothing arrived; CollectInput deals with that.
            if (!buttons.Has(PlayerButtons.Valid)) return;
            Slot slot = GetSlot(side);
            if (slot.HasInputForThisTick) MergedInputs++;
            slot.HasInputForThisTick = true;
            slot.Input = PlayerButtonsExtensions.Merge(slot.Input, buttons);
        }

        public void ApplyAuthoritativeState(in WorldState state)
        {
            // Never called: this side produces the authoritative state.
        }

        private void OnTick()
        {
            if (!_networkManager.IsServerStarted) return;

            CollectInput(_blue);
            CollectInput(_red);

            MatchState before = _state.Match;
            _simulation.Step(ref _state, _blue.Input, _red.Input);
            _blue.Input &= PlayerButtons.HeldMask;
            _red.Input &= PlayerButtons.HeldMask;

            if (_blue.Player != null) _blue.Player.CreateReconcile();
            if (_red.Player != null) _red.Player.CreateReconcile();

            if (before.Phase != _state.Match.Phase) PhaseChanged?.Invoke(before, _state.Match);
        }

        /// <summary>Takes the next buffered input of a player, or bridges the gap if there is none.</summary>
        private void CollectInput(Slot slot)
        {
            if (slot.Player == null) return;

            slot.HasInputForThisTick = false;
            slot.Player.SimulateInput(PlayerButtons.None);
            if (slot.HasInputForThisTick)
            {
                slot.TicksWithoutInput = 0;
                return;
            }

            // Keep doing what the player was doing, which is also what clients predict.
            MissedInputs++;
            if (++slot.TicksWithoutInput > InputTimeoutTicks) slot.Input = PlayerButtons.None;
        }

        private void ChangeConnected(TeamSide side, bool connected)
        {
            MatchState before = _state.Match;
            _simulation.SetConnected(ref _state, side, connected);
            if (before.Phase != _state.Match.Phase) PhaseChanged?.Invoke(before, _state.Match);
        }

        private Slot GetSlot(TeamSide side) => side == TeamSide.Red ? _red : _blue;
    }
}
