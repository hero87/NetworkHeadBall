using System;
using HeadBall.Networking.Client;
using HeadBall.Simulation;
using UnityEngine;

namespace HeadBall.Presentation
{
    /// <summary>
    /// Turns match state into one-off notifications for UI, sound and effects. It compares states instead of relying on
    /// messages, so a lost packet can delay a notification but never drop or repeat it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MatchEventTracker : MonoBehaviour
    {
        [SerializeField] private ClientMatchRunner _runner;

        private MatchState _last;
        private int _lastCountdown;
        private bool _tracking;

        /// <summary>Seconds left: 3, 2, 1.</summary>
        public event Action<int> CountdownTicked;
        public event Action PlayStarted;
        /// <summary>A new match (or rematch) begins.</summary>
        public event Action MatchStarted;
        public event Action<TeamSide> GoalScored;
        /// <summary>Winner, or None for a draw.</summary>
        public event Action<TeamSide> MatchFinished;
        public event Action OpponentLeft;

        private void Update()
        {
            if (!_runner.IsRunning)
            {
                _tracking = false;
                return;
            }

            MatchState now = _runner.Current.Match;
            if (!_tracking)
            {
                _tracking = true;
                _last = now;
                _lastCountdown = 0;
                if (now.Phase == MatchPhase.Countdown) MatchStarted?.Invoke();
            }

            if (now.Phase != _last.Phase) OnPhaseChanged(now);
            if (now.Phase == MatchPhase.Countdown) UpdateCountdown(now);
            _last = now;
        }

        private void OnPhaseChanged(in MatchState now)
        {
            switch (now.Phase)
            {
                case MatchPhase.Countdown:
                    _lastCountdown = 0;
                    if (_last.Phase == MatchPhase.Warmup || _last.Phase == MatchPhase.Finished) MatchStarted?.Invoke();
                    break;
                case MatchPhase.Playing:
                    PlayStarted?.Invoke();
                    break;
                case MatchPhase.GoalScored:
                    GoalScored?.Invoke(now.LastScorer);
                    break;
                case MatchPhase.Finished:
                    MatchFinished?.Invoke(now.Winner);
                    break;
                case MatchPhase.Warmup:
                    OpponentLeft?.Invoke();
                    break;
            }
        }

        private void UpdateCountdown(in MatchState now)
        {
            int seconds = Mathf.CeilToInt(now.PhaseTicks / (float)GameplaySettings.TickRate);
            if (seconds == _lastCountdown || seconds <= 0) return;
            _lastCountdown = seconds;
            CountdownTicked?.Invoke(seconds);
        }
    }
}
