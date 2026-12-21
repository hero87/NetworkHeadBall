using UnityEngine;

namespace HeadBall.Simulation
{
    /// <summary>
    /// Match rules: countdowns, clock, scoring, results and rematches. Outcomes (goals, final whistle,
    /// resets) are only ever decided by the authoritative instance; a predicting client merely runs timers.
    /// </summary>
    internal sealed class MatchFlow
    {
        private readonly MatchSettings _match;
        private readonly bool _isAuthoritative;

        public MatchFlow(GameplaySettings settings, bool isAuthoritative)
        {
            _match = settings.Match;
            _isAuthoritative = isAuthoritative;
        }

        public static bool AcceptsInput(MatchPhase phase) => phase == MatchPhase.Playing || phase == MatchPhase.Warmup;

        public void UpdateTimers(ref WorldState state)
        {
            ref MatchState match = ref state.Match;
            switch (match.Phase)
            {
                case MatchPhase.Countdown:
                    if (match.PhaseTicks > 0) match.PhaseTicks--;
                    // Safe to predict: the outcome does not depend on anything a client might not know yet.
                    if (match.PhaseTicks == 0) match.Phase = MatchPhase.Playing;
                    break;

                case MatchPhase.GoalScored:
                    if (match.PhaseTicks > 0) match.PhaseTicks--;
                    if (match.PhaseTicks == 0 && _isAuthoritative)
                        BeginKickoff(ref state, _match.KickoffCountdownSeconds, match.LastScorer.Opponent());
                    break;

                case MatchPhase.Finished:
                    if (_isAuthoritative && state.Blue.Has(PlayerFlags.WantsRematch) && state.Red.Has(PlayerFlags.WantsRematch))
                        StartMatch(ref state);
                    break;
            }
        }

        public void HandleRematchInput(ref WorldState state, PlayerButtons blueInput, PlayerButtons redInput)
        {
            if (!_isAuthoritative || state.Match.Phase != MatchPhase.Finished) return;
            if (blueInput.Has(PlayerButtons.RematchPressed)) state.Blue.Set(PlayerFlags.WantsRematch, true);
            if (redInput.Has(PlayerButtons.RematchPressed)) state.Red.Set(PlayerFlags.WantsRematch, true);
        }

        /// <summary>
        /// Called once per tick after physics. A goal leaves <see cref="MatchPhase.Playing"/> within the same
        /// tick it is detected, which is what makes counting it twice impossible.
        /// </summary>
        public void UpdatePlay(ref WorldState state, TeamSide scorer)
        {
            ref MatchState match = ref state.Match;
            if (match.Phase == MatchPhase.Warmup)
            {
                if (_isAuthoritative && scorer != TeamSide.None) PlaceBall(ref state, TeamSide.None);
                return;
            }

            if (match.Phase != MatchPhase.Playing) return;
            if (match.ClockTicks > 0) match.ClockTicks--;
            if (!_isAuthoritative) return;

            if (scorer != TeamSide.None)
            {
                if (scorer == TeamSide.Blue) match.BlueScore++;
                else match.RedScore++;
                match.LastScorer = scorer;
                match.Phase = MatchPhase.GoalScored;
                match.PhaseTicks = (ushort)GameplaySettings.SecondsToTicks(_match.GoalCelebrationSeconds);
                // A last-second goal is celebrated, then the clock ends the match on the next kickoff.
                return;
            }

            if (match.ClockTicks == 0) match.Phase = MatchPhase.Finished;
        }

        public void StartMatch(ref WorldState state)
        {
            state.Match.BlueScore = 0;
            state.Match.RedScore = 0;
            state.Match.LastScorer = TeamSide.None;
            state.Match.ClockTicks = (ushort)GameplaySettings.SecondsToTicks(_match.DurationSeconds);
            BeginKickoff(ref state, _match.StartCountdownSeconds, TeamSide.None);
        }

        public void StartWarmup(ref WorldState state)
        {
            state.Match = new MatchState { Phase = MatchPhase.Warmup, ResetId = state.Match.ResetId };
            PlacePlayer(ref state.Blue, TeamSide.Blue);
            PlacePlayer(ref state.Red, TeamSide.Red);
            PlaceBall(ref state, TeamSide.None);
        }

        private void BeginKickoff(ref WorldState state, float countdownSeconds, TeamSide receivingSide)
        {
            PlacePlayer(ref state.Blue, TeamSide.Blue);
            PlacePlayer(ref state.Red, TeamSide.Red);
            PlaceBall(ref state, receivingSide);

            if (state.Match.ClockTicks == 0)
            {
                state.Match.Phase = MatchPhase.Finished;
                state.Match.PhaseTicks = 0;
                return;
            }

            state.Match.Phase = MatchPhase.Countdown;
            state.Match.PhaseTicks = (ushort)GameplaySettings.SecondsToTicks(countdownSeconds);
        }

        private void PlacePlayer(ref PlayerState player, TeamSide side)
        {
            PlayerFlags connected = player.Flags & PlayerFlags.Connected;
            player = new PlayerState
            {
                Position = new Vector2(-side.Facing() * _match.PlayerSpawn.x, _match.PlayerSpawn.y),
                Flags = connected | PlayerFlags.Grounded
            };
        }

        private void PlaceBall(ref WorldState state, TeamSide receivingSide)
        {
            float direction = receivingSide == TeamSide.None ? 0f : -receivingSide.Facing();
            state.Ball = new BallState
            {
                Position = _match.BallSpawn,
                Velocity = new Vector2(direction * _match.KickoffBallSpeed, 0f)
            };
            state.Match.ResetId++;
        }
    }
}
