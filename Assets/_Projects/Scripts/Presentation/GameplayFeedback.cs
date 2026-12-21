using HeadBall.Audio;
using HeadBall.Networking.Client;
using HeadBall.Simulation;
using UnityEngine;

namespace HeadBall.Presentation
{
    /// <summary>Maps gameplay events to effects, sound and camera. All tuning of "juice" happens here.</summary>
    [DisallowMultipleComponent]
    public sealed class GameplayFeedback : MonoBehaviour
    {
        private const float FullStrengthSpeed = 20f;

        [SerializeField] private ClientMatchRunner _runner;
        [SerializeField] private MatchEventTracker _match;
        [SerializeField] private WorldPresenter _presenter;
        [SerializeField] private EffectPlayer _effects;
        [SerializeField] private CameraRig _camera;
        [SerializeField] private AudioDirector _audio;

        private float _nextSmokeTime;

        private void OnEnable()
        {
            _runner.EventRaised += OnSimulationEvent;
            _match.CountdownTicked += OnCountdown;
            _match.PlayStarted += OnPlayStarted;
            _match.GoalScored += OnGoal;
            _match.MatchFinished += OnFinished;
        }

        private void OnDisable()
        {
            _runner.EventRaised -= OnSimulationEvent;
            _match.CountdownTicked -= OnCountdown;
            _match.PlayStarted -= OnPlayStarted;
            _match.GoalScored -= OnGoal;
            _match.MatchFinished -= OnFinished;
        }

        private void Update()
        {
            if (!_runner.IsRunning || Time.time < _nextSmokeTime) return;
            TrySkidSmoke(_runner.Current.Blue, TeamSide.Blue);
            TrySkidSmoke(_runner.Current.Red, TeamSide.Red);
        }

        /// <summary>Smoke when a player digs in: pushing against their current direction.</summary>
        private void TrySkidSmoke(in PlayerState player, TeamSide side)
        {
            if (!player.Has(PlayerFlags.Grounded) || Mathf.Abs(player.Velocity.x) < 3f) return;
            if (player.HeldButtons.MoveAxis() * player.Velocity.x >= 0f) return;
            _nextSmokeTime = Time.time + 0.16f;
            Vector2 position = _presenter.GetView(side).transform.position;
            _effects.Play(EffectType.RunSmoke, position + new Vector2(Mathf.Sign(player.Velocity.x) * 0.3f, 0.18f), 0f, 1f, player.Velocity.x > 0f);
        }

        private void OnSimulationEvent(SimulationEvent simulationEvent)
        {
            float strength = Mathf.Clamp01(simulationEvent.Strength / FullStrengthSpeed);
            Vector2 position = simulationEvent.Position;
            switch (simulationEvent.Type)
            {
                case SimulationEventType.Jump:
                    _presenter.GetView(simulationEvent.Side).KickSquash(4.6f);
                    _effects.Play(EffectType.JumpDust, position + Vector2.up * 0.15f, 0f, 0.8f);
                    _audio.Play(SoundId.Jump, 0.6f, 0.06f);
                    break;

                case SimulationEventType.Land:
                    _presenter.GetView(simulationEvent.Side).KickSquash(-Mathf.Lerp(2.5f, 6.5f, strength));
                    _effects.Play(EffectType.LandDust, position + Vector2.up * 0.2f, 0f, Mathf.Lerp(0.7f, 1.1f, strength));
                    _audio.Play(SoundId.Land, Mathf.Lerp(0.3f, 0.7f, strength), 0.08f);
                    break;

                case SimulationEventType.KickSwing:
                    bool mirror = simulationEvent.Side == TeamSide.Red;
                    _effects.Play(EffectType.KickSwoosh, position + new Vector2(simulationEvent.Direction.x * 0.25f, 0.1f), mirror ? 22f : -22f, 1f, mirror);
                    break;

                case SimulationEventType.KickHit:
                    OnKickHit(simulationEvent, strength);
                    break;

                case SimulationEventType.Header:
                    _presenter.GetView(simulationEvent.Side).BobHead(-simulationEvent.Side.Facing() * Mathf.Lerp(1.5f, 4f, strength));
                    _presenter.GetView(simulationEvent.Side).KickSquash(-Mathf.Lerp(1f, 3f, strength));
                    _presenter.Ball.Impact(simulationEvent.Direction, simulationEvent.Strength);
                    _effects.Play(EffectType.HeaderRing, position, Random.Range(0f, 90f), Mathf.Lerp(0.6f, 1.1f, strength));
                    _audio.Play(SoundId.BallBounce, Mathf.Lerp(0.45f, 1f, strength), 0.05f, 1.15f);
                    break;

                case SimulationEventType.BodyBlock:
                    _presenter.Ball.Impact(simulationEvent.Direction, simulationEvent.Strength);
                    _audio.Play(SoundId.BallBounce, Mathf.Lerp(0.15f, 0.8f, strength), 0.05f, 0.85f);
                    break;

                case SimulationEventType.BallGround:
                    _presenter.Ball.Impact(simulationEvent.Direction, simulationEvent.Strength);
                    if (strength > 0.3f) _effects.Play(EffectType.BallDust, position + Vector2.up * 0.1f, 0f, Mathf.Lerp(0.5f, 1f, strength));
                    _audio.Play(SoundId.BallBounce, Mathf.Lerp(0.08f, 0.85f, strength), 0.06f);
                    break;

                case SimulationEventType.BallWall:
                    _presenter.Ball.Impact(simulationEvent.Direction, simulationEvent.Strength);
                    _effects.Play(EffectType.WallRing, position, 0f, Mathf.Lerp(0.5f, 1f, strength));
                    _audio.Play(SoundId.BallBounce, Mathf.Lerp(0.2f, 0.9f, strength), 0.05f, 0.9f);
                    break;

                case SimulationEventType.BallPost:
                    _presenter.Ball.Impact(simulationEvent.Direction, simulationEvent.Strength);
                    _effects.Play(EffectType.WallRing, position, 0f, Mathf.Lerp(0.6f, 1.2f, strength));
                    _camera.Shake(0.35f * strength);
                    _audio.Play(SoundId.BallBounce, Mathf.Lerp(0.3f, 1f, strength), 0.03f, 1.5f);
                    break;

                case SimulationEventType.BallNet:
                    _presenter.Ball.Impact(simulationEvent.Direction, simulationEvent.Strength * 0.5f);
                    break;
            }
        }

        private void OnKickHit(in SimulationEvent simulationEvent, float strength)
        {
            bool isPower = simulationEvent.Strength >= _runner.Settings.Kick.PowerShotSpeed;
            _presenter.Ball.Impact(simulationEvent.Direction, simulationEvent.Strength);
            _effects.Play(isPower ? EffectType.PowerImpact : EffectType.KickImpact, simulationEvent.Position - simulationEvent.Direction * 0.3f, Random.Range(0f, 90f));
            _camera.Shake(isPower ? 0.42f : 0.26f);
            if (isPower) _camera.Punch(0.012f);
            _audio.Play(SoundId.Kick, Mathf.Lerp(0.6f, 1f, strength), 0.05f, isPower ? 0.92f : 1.05f);
        }

        private void OnCountdown(int seconds) => _audio.Play(SoundId.Countdown, 0.8f);

        private void OnPlayStarted() => _audio.Play(SoundId.Whistle, 0.75f);

        private void OnGoal(TeamSide scorer)
        {
            float goalX = scorer.Facing() * _runner.Settings.Pitch.GoalLineX;
            _camera.Shake(0.85f);
            _camera.Punch(0.03f);
            _effects.Play(EffectType.GoalStars, new Vector2(goalX * 1.04f, 2.2f));
            _effects.Play(EffectType.GoalConfetti, new Vector2(goalX * 0.9f, 3.8f));
            _effects.Confetti(new Vector2(goalX * 0.85f, 5f), 60);
            _audio.Play(SoundId.Goal, 1f);
        }

        private void OnFinished(TeamSide winner)
        {
            _audio.Play(SoundId.Whistle, 0.9f);
            if (winner == TeamSide.None) return;
            _effects.Confetti(new Vector2(-4f, 7.5f), 50);
            _effects.Confetti(new Vector2(4f, 7.5f), 50);
            if (winner == _runner.LocalSide) _audio.PlayDelayed(SoundId.Victory, 0.55f, 0.9f);
        }
    }
}
