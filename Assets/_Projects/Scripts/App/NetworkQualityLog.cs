using HeadBall.Networking.Client;
using HeadBall.Simulation;
using UnityEngine;

namespace HeadBall.App
{
    /// <summary>Prints prediction quality and authoritative match state every five seconds for the automated tests.</summary>
    public sealed class NetworkQualityLog : MonoBehaviour
    {
        private const float Interval = 5f;

        private ClientMatchRunner _runner;
        private float _next;
        private int _frames;
        private float _longestFrame;
        private MatchPhase _lastPhase;
        private int _goals, _hits, _swings;

        public void Initialize(ClientMatchRunner runner)
        {
            _runner = runner;
            _next = Time.unscaledTime + Interval;
            _runner.EventRaised += OnEvent;
        }

        private void OnDestroy()
        {
            if (_runner != null) _runner.EventRaised -= OnEvent;
        }

        private void OnEvent(SimulationEvent simulationEvent)
        {
            if (simulationEvent.Type == SimulationEventType.KickHit) _hits++;
            else if (simulationEvent.Type == SimulationEventType.KickSwing) _swings++;
        }

        private void Update()
        {
            _frames++;
            _longestFrame = Mathf.Max(_longestFrame, Time.unscaledDeltaTime);
            if (!_runner.IsRunning) return;

            MatchState match = _runner.AuthoritativeState.Match;
            if (match.Phase != _lastPhase)
            {
                _lastPhase = match.Phase;
                if (match.Phase == MatchPhase.GoalScored) _goals++;
                Debug.Log($"[Client {_runner.LocalSide}] phase={match.Phase} tick={_runner.AuthoritativeState.Tick} score={match.BlueScore}-{match.RedScore} goalsSeen={_goals}");
            }

            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + Interval;

            PredictionStats stats = _runner.Stats;
            int samples = Mathf.Max(stats.Reconciles, 1);
            Debug.Log($"[Client {_runner.LocalSide}] rtt={_runner.RoundTripTime}ms fps={_frames / Interval:0} worstFrame={_longestFrame * 1000f:0}ms " +
                      $"snapshots/s={stats.Reconciles / Interval:0.0} replay={stats.ReplayedTicks / (float)samples:0.0} ticks | " +
                      $"own {Describe(stats.Own, samples)} | rival {Describe(stats.Opponent, samples)} | ball {Describe(stats.Ball, samples)} | swings={_swings} hits={_hits}");
            stats.Reset();
            _frames = 0;
            _longestFrame = 0f;
        }

        private static string Describe(in PredictionStats.Channel channel, int samples)
            => $"corrected={100f * channel.Corrections / samples:0.0}% avg={channel.AverageError(samples):0.0000} max={channel.LargestError:0.00}";
    }
}
