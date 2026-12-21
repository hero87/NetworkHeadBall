using HeadBall.Networking.Client;
using HeadBall.Simulation;
using UnityEngine;

namespace HeadBall.Presentation
{
    /// <summary>
    /// The only component that moves the visible players and ball. Interpolates between predicted ticks and adds the
    /// decaying correction offset. Never writes to the simulation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldPresenter : MonoBehaviour
    {
        [SerializeField] private ClientMatchRunner _runner;
        [SerializeField] private CharacterView _blue;
        [SerializeField] private CharacterView _red;
        [SerializeField] private BallView _ball;

        [Header("Correction half-life in seconds")]
        [SerializeField, Min(0.01f)] private float _localPlayerHalfLife = 0.05f;
        [SerializeField, Min(0.01f)] private float _opponentHalfLife = 0.07f;
        [SerializeField, Min(0.01f)] private float _ballHalfLife = 0.055f;

        private CorrectionSmoother _blueCorrection;
        private CorrectionSmoother _redCorrection;
        private CorrectionSmoother _ballCorrection;
        private byte _resetId;

        public CharacterView GetView(TeamSide side) => side == TeamSide.Red ? _red : _blue;
        public BallView Ball => _ball;

        private void OnEnable() => _runner.Corrected += OnCorrected;
        private void OnDisable() => _runner.Corrected -= OnCorrected;

        private void OnCorrected(WorldState before, WorldState after)
        {
            if (before.Match.ResetId != after.Match.ResetId)
            {
                _blueCorrection.Clear();
                _redCorrection.Clear();
                _ballCorrection.Clear();
                return;
            }

            _blueCorrection.Add(before.Blue.Position, after.Blue.Position);
            _redCorrection.Add(before.Red.Position, after.Red.Position);
            _ballCorrection.Add(before.Ball.Position, after.Ball.Position);
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            bool blueIsLocal = _runner.LocalSide == TeamSide.Blue;
            _blueCorrection.Advance(deltaTime, blueIsLocal ? _localPlayerHalfLife : _opponentHalfLife);
            _redCorrection.Advance(deltaTime, blueIsLocal ? _opponentHalfLife : _localPlayerHalfLife);
            _ballCorrection.Advance(deltaTime, _ballHalfLife);

            ref readonly WorldState previous = ref _runner.Previous;
            ref readonly WorldState current = ref _runner.Current;
            bool running = _runner.IsRunning;
            float alpha = running ? _runner.TickAlpha : 1f;

            if (current.Match.ResetId != _resetId)
            {
                _resetId = current.Match.ResetId;
                _ball.OnTeleported();
            }

            Present(_blue, previous.Blue, current.Blue, current.Match, _blueCorrection.Offset, alpha, running, deltaTime);
            Present(_red, previous.Red, current.Red, current.Match, _redCorrection.Offset, alpha, running, deltaTime);

            Vector2 ballPosition = Vector2.LerpUnclamped(previous.Ball.Position, current.Ball.Position, alpha) + _ballCorrection.Offset;
            _ball.Present(ballPosition, current.Ball, _runner.Settings.Ball.Radius, deltaTime);
        }

        private static void Present(CharacterView view, in PlayerState previous, in PlayerState current, in MatchState match, Vector2 offset, float alpha, bool running, float deltaTime)
        {
            // Before joining, both characters pose behind the menu.
            view.SetVisible(!running || current.Has(PlayerFlags.Connected));
            Vector2 position = Vector2.LerpUnclamped(previous.Position, current.Position, alpha) + offset;
            position.y = Mathf.Max(position.y, 0f);
            view.Present(position, current, match, alpha, deltaTime);
        }
    }
}
