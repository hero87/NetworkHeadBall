using HeadBall.Networking.Client;
using HeadBall.Simulation;
using UnityEngine;

namespace HeadBall.App
{
    /// <summary>
    /// Simple automatic player for unattended network tests. It only sees what a human sees (the predicted world) and only
    /// produces button input, so it exercises exactly the same path as a real player.
    /// </summary>
    public sealed class BotInput : MonoBehaviour, IPlayerInputSource
    {
        private ClientMatchRunner _runner;
        private System.Random _random;
        private int _ticksUntilDecision;
        private float _aimOffset;
        private bool _lob;
        private int _finishedTicks;

        public void Initialize(ClientMatchRunner runner)
        {
            _runner = runner;
            _random = new System.Random(System.Diagnostics.Process.GetCurrentProcess().Id);
        }

        public PlayerButtons ConsumeTickInput()
        {
            if (!_runner.IsRunning) return PlayerButtons.None;

            WorldState state = _runner.Current;
            if (state.Match.Phase == MatchPhase.Finished)
                return ++_finishedTicks == 240 ? PlayerButtons.RematchPressed : PlayerButtons.None;
            _finishedTicks = 0;

            TeamSide side = _runner.LocalSide;
            PlayerState me = state.GetPlayer(side);
            float facing = side.Facing();

            if (--_ticksUntilDecision <= 0)
            {
                // Imperfect and slightly slow on purpose, otherwise two bots would never score.
                _ticksUntilDecision = _random.Next(8, 22);
                _aimOffset = (float)_random.NextDouble() * 0.9f + 0.25f;
                _lob = _random.Next(6) == 0;
            }

            Vector2 ball = state.Ball.Position + state.Ball.Velocity * 0.12f;
            float target = ball.x - facing * _aimOffset;
            bool ballIsBehind = (ball.x - me.Position.x) * facing < -0.1f;
            if (ballIsBehind) target = ball.x - facing * 1.6f;

            PlayerButtons result = PlayerButtons.None;
            float delta = target - me.Position.x;
            if (Mathf.Abs(delta) > 0.15f) result |= delta > 0f ? PlayerButtons.Right : PlayerButtons.Left;

            Vector2 toBall = state.Ball.Position - me.Position;
            bool inFront = toBall.x * facing > -0.2f && toBall.x * facing < 1.7f;
            if (inFront && toBall.y < 1.5f && _random.Next(4) == 0)
            {
                result |= PlayerButtons.KickPressed;
                if (_lob) result = result & ~PlayerButtons.HeldMask | (facing > 0f ? PlayerButtons.Left : PlayerButtons.Right);
            }

            bool aboveGoal = Mathf.Abs(ball.x) > _runner.Settings.Pitch.GoalLineX;
            bool wantsJump = !aboveGoal && (Mathf.Abs(toBall.x) < 1.5f && toBall.y > 1.9f && toBall.y < 4f || ballIsBehind && Mathf.Abs(toBall.x) < 1.2f);
            if (wantsJump)
            {
                result |= PlayerButtons.JumpHeld;
                if (me.Has(PlayerFlags.Grounded) && _random.Next(5) == 0) result |= PlayerButtons.JumpPressed;
            }

            return result;
        }
    }
}
