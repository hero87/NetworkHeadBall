namespace HeadBall.Simulation
{
    /// <summary>
    /// The entire game as a function: state + two inputs -> next state. The server and every client run this
    /// exact code. It touches no scene objects, allocates nothing and keeps no state between calls, so it can
    /// be rewound and replayed freely during reconciliation.
    /// </summary>
    public sealed class MatchSimulation
    {
        private readonly PlayerMotor _motor;
        private readonly KickResolver _kicks;
        private readonly BallSimulator _ball;
        private readonly MatchFlow _flow;

        /// <summary>Events raised by the most recent <see cref="Step"/>.</summary>
        public SimulationEventBuffer Events { get; } = new SimulationEventBuffer();

        /// <param name="isAuthoritative">True on the server. Only then are goals, results and resets decided.</param>
        public MatchSimulation(GameplaySettings settings, bool isAuthoritative)
        {
            _motor = new PlayerMotor(settings, Events);
            _kicks = new KickResolver(settings, Events);
            _ball = new BallSimulator(settings, Events);
            _flow = new MatchFlow(settings, isAuthoritative);
        }

        public WorldState CreateInitialState()
        {
            WorldState state = default;
            _flow.StartWarmup(ref state);
            return state;
        }

        /// <summary>Server only: a player joined or left. Two players start a match, fewer fall back to warm-up.</summary>
        public void SetConnected(ref WorldState state, TeamSide side, bool connected)
        {
            if (side == TeamSide.Red) state.Red.Set(PlayerFlags.Connected, connected);
            else state.Blue.Set(PlayerFlags.Connected, connected);

            if (state.ConnectedPlayers == 2) _flow.StartMatch(ref state);
            else _flow.StartWarmup(ref state);
        }

        public void Step(ref WorldState state, PlayerButtons blueInput, PlayerButtons redInput)
        {
            Events.Clear();
            state.Tick++;

            _flow.UpdateTimers(ref state);
            _flow.HandleRematchInput(ref state, blueInput, redInput);

            state.Blue.HeldButtons = blueInput & PlayerButtons.HeldMask;
            state.Red.HeldButtons = redInput & PlayerButtons.HeldMask;

            if (state.Match.Phase == MatchPhase.Countdown) return;

            if (!MatchFlow.AcceptsInput(state.Match.Phase))
            {
                blueInput = PlayerButtons.None;
                redInput = PlayerButtons.None;
            }

            StepPlayer(ref state.Blue, TeamSide.Blue, blueInput, state.Tick);
            StepPlayer(ref state.Red, TeamSide.Red, redInput, state.Tick);
            if (state.ConnectedPlayers == 2) _motor.Separate(ref state.Blue, ref state.Red);

            _kicks.ResolveHits(ref state, blueInput, redInput);
            _ball.Step(ref state);

            if (state.Match.Phase == MatchPhase.GoalScored) _ball.HoldInNet(ref state.Ball);
            _flow.UpdatePlay(ref state, _ball.DetectGoal(state.Ball));
        }

        private void StepPlayer(ref PlayerState player, TeamSide side, PlayerButtons input, uint tick)
        {
            if (!player.Has(PlayerFlags.Connected)) return;
            _motor.Move(ref player, side, input, tick);
            _kicks.UpdateSwing(ref player, side, input, tick);
        }
    }
}
