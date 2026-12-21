using UnityEngine;

namespace HeadBall.Simulation
{
    /// <summary>Runs kick timing for both players and turns foot/ball contacts into shots.</summary>
    internal sealed class KickResolver
    {
        private readonly struct Shot
        {
            public readonly Vector2 Direction;
            public readonly float Speed;

            public Shot(Vector2 angleAndSpeed)
            {
                float radians = angleAndSpeed.x * Mathf.Deg2Rad;
                Direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
                Speed = angleAndSpeed.y;
            }

            public Vector2 ToVelocity(float facing) => new Vector2(Direction.x * facing, Direction.y) * Speed;
        }

        private readonly KickSettings _kick;
        private readonly BallSettings _ball;
        private readonly SimulationEventBuffer _events;
        private readonly Shot _neutral, _driven, _lob, _volley;

        public KickResolver(GameplaySettings settings, SimulationEventBuffer events)
        {
            _kick = settings.Kick;
            _ball = settings.Ball;
            _events = events;
            _neutral = new Shot(_kick.NeutralShot);
            _driven = new Shot(_kick.DrivenShot);
            _lob = new Shot(_kick.LobShot);
            _volley = new Shot(_kick.VolleyShot);
        }

        public void UpdateSwing(ref PlayerState player, TeamSide side, PlayerButtons input, uint tick)
        {
            if (player.KickCooldown > 0) player.KickCooldown--;

            if (input.Has(PlayerButtons.KickPressed)) player.KickBuffer = (byte)_kick.BufferTicks;
            else if (player.KickBuffer > 0) player.KickBuffer--;

            if (player.KickTick > 0)
            {
                player.KickTick++;
                if (player.KickTick > _kick.TotalTicks)
                {
                    player.KickTick = 0;
                    player.Set(PlayerFlags.KickConnected, false);
                }
            }

            if (player.KickBuffer > 0 && player.KickCooldown == 0)
            {
                player.KickBuffer = 0;
                player.KickTick = 1;
                player.KickCooldown = (byte)_kick.CooldownTicks;
                player.Set(PlayerFlags.KickConnected, false);
                _events.Add(new SimulationEvent(SimulationEventType.KickSwing, side, tick, FootPosition(player, side), new Vector2(side.Facing(), 0f), 0f));
            }
        }

        /// <summary>Applies kicks. Both feet are tested before the ball changes, so tick order never favours a side.</summary>
        public void ResolveHits(ref WorldState state, PlayerButtons blueInput, PlayerButtons redInput)
        {
            bool blueHits = TouchesBall(state.Blue, TeamSide.Blue, state.Ball);
            bool redHits = TouchesBall(state.Red, TeamSide.Red, state.Ball);
            if (!blueHits && !redHits) return;

            Vector2 velocity;
            if (blueHits && redHits)
            {
                velocity = (BuildShot(state.Blue, TeamSide.Blue, blueInput, state.Ball) + BuildShot(state.Red, TeamSide.Red, redInput, state.Ball)) * 0.5f;
                velocity.y = Mathf.Max(velocity.y, _kick.ClashPopSpeed);
                RegisterHit(ref state.Blue, ref state.Ball, TeamSide.Blue, velocity, state.Tick);
                RegisterHit(ref state.Red, ref state.Ball, TeamSide.Red, velocity, state.Tick);
                state.Ball.LastTouch = TeamSide.None;
            }
            else if (blueHits)
            {
                velocity = BuildShot(state.Blue, TeamSide.Blue, blueInput, state.Ball);
                RegisterHit(ref state.Blue, ref state.Ball, TeamSide.Blue, velocity, state.Tick);
            }
            else
            {
                velocity = BuildShot(state.Red, TeamSide.Red, redInput, state.Ball);
                RegisterHit(ref state.Red, ref state.Ball, TeamSide.Red, velocity, state.Tick);
            }

            state.Ball.Velocity = velocity;
            state.Ball.PowerTicks = velocity.magnitude >= _kick.PowerShotSpeed ? (byte)_kick.PowerShotTicks : (byte)0;
        }

        private bool TouchesBall(in PlayerState player, TeamSide side, in BallState ball)
        {
            if (!player.Has(PlayerFlags.Connected) || player.Has(PlayerFlags.KickConnected)) return false;
            if (player.KickTick <= _kick.StartupTicks || player.KickTick > _kick.StartupTicks + _kick.ActiveTicks) return false;

            Vector2 delta = ball.Position - FootPosition(player, side);
            float reach = _kick.HitboxRadius + _ball.Radius;
            return delta.sqrMagnitude <= reach * reach;
        }

        private Vector2 BuildShot(in PlayerState player, TeamSide side, PlayerButtons input, in BallState ball)
        {
            float facing = side.Facing();
            float aim = input.MoveAxis() * facing;
            Shot shot;
            if (aim < 0f) shot = _lob;
            else if (!player.Has(PlayerFlags.Grounded)) shot = _volley;
            else shot = aim > 0f ? _driven : _neutral;

            Vector2 velocity = shot.ToVelocity(facing) + player.Velocity * _kick.VelocityInheritance;
            velocity.y += (ball.Position.y - FootPosition(player, side).y) * _kick.HeightInfluence;
            return velocity;
        }

        private void RegisterHit(ref PlayerState player, ref BallState ball, TeamSide side, Vector2 velocity, uint tick)
        {
            player.Set(PlayerFlags.KickConnected, true);
            ball.LastTouch = side;
            float speed = velocity.magnitude;
            _events.Add(new SimulationEvent(SimulationEventType.KickHit, side, tick, ball.Position, velocity / Mathf.Max(speed, 0.01f), speed));
        }

        private Vector2 FootPosition(in PlayerState player, TeamSide side)
            => new Vector2(player.Position.x + _kick.HitboxOffset.x * side.Facing(), player.Position.y + _kick.HitboxOffset.y);
    }
}
