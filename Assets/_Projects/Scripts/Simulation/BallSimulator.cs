using UnityEngine;

namespace HeadBall.Simulation
{
    /// <summary>
    /// Integrates the football and collides it with the pitch, the goals and both players.
    /// Players are treated as much heavier than the ball: they move it, it does not move them.
    /// </summary>
    internal sealed class BallSimulator
    {
        private const int Substeps = 2;
        private const float Dt = GameplaySettings.TickDelta / Substeps;
        private const float EventSpeed = 1.8f;
        private const float StompEjectSpeed = 6f;
        private const float StompEjectStep = 0.12f;

        private readonly BallSettings _ball;
        private readonly PitchSettings _pitch;
        private readonly MovementSettings _body;
        private readonly SimulationEventBuffer _events;

        public BallSimulator(GameplaySettings settings, SimulationEventBuffer events)
        {
            _ball = settings.Ball;
            _pitch = settings.Pitch;
            _body = settings.Movement;
            _events = events;
        }

        public void Step(ref WorldState state)
        {
            ref BallState ball = ref state.Ball;
            if (ball.PowerTicks > 0) ball.PowerTicks--;

            for (int i = 0; i < Substeps; i++)
            {
                Integrate(ref ball);
                CollideWithPitch(ref ball, state.Tick);
                CollideWithPlayers(ref state);
            }

            ball.Velocity = Vector2.ClampMagnitude(ball.Velocity, _ball.MaxSpeed);
        }

        /// <summary>Side that scored, or <see cref="TeamSide.None"/>. The whole ball must cross the line.</summary>
        public TeamSide DetectGoal(in BallState ball)
        {
            if (ball.Position.y > _pitch.CrossbarHeight) return TeamSide.None;
            float line = _pitch.GoalLineX + _ball.Radius;
            if (ball.Position.x > line) return TeamSide.Blue;
            return ball.Position.x < -line ? TeamSide.Red : TeamSide.None;
        }

        /// <summary>Keeps a scored ball inside the net while the goal is being celebrated.</summary>
        public void HoldInNet(ref BallState ball)
        {
            if (DetectGoal(ball) == TeamSide.None) return;
            float line = _pitch.GoalLineX + _ball.Radius + 0.05f;
            ball.Velocity.x *= 0.94f;
            if (Mathf.Abs(ball.Position.x) < line + 0.1f && ball.Velocity.x * ball.Position.x < 0f)
                ball.Velocity.x = 0f;
        }

        private void Integrate(ref BallState ball)
        {
            ball.Velocity.y -= _ball.Gravity * Dt;
            ball.Velocity *= 1f - _ball.AirDrag * Dt;
            ball.Position += ball.Velocity * Dt;
        }

        private void CollideWithPitch(ref BallState ball, uint tick)
        {
            float radius = _ball.Radius;

            if (ball.Position.y < radius)
            {
                ball.Position.y = radius;
                float impact = -ball.Velocity.y;
                if (impact > _ball.RestSpeed)
                {
                    ball.Velocity.y = impact * _ball.GroundBounce;
                    ball.Velocity.x *= _ball.GroundGrip;
                    Emit(SimulationEventType.BallGround, tick, new Vector2(ball.Position.x, 0f), Vector2.up, impact);
                }
                else if (impact > 0f)
                {
                    ball.Velocity.y = 0f;
                    ball.Velocity.x = Mathf.MoveTowards(ball.Velocity.x, 0f, _ball.RollDeceleration * Dt);
                    ReleaseFromGoalMouth(ref ball);
                }
            }
            else if (ball.Position.y > _pitch.CeilingHeight - radius && ball.Velocity.y > 0f)
            {
                ball.Position.y = _pitch.CeilingHeight - radius;
                ball.Velocity.y *= -0.5f;
            }

            float side = ball.Position.x >= 0f ? 1f : -1f;
            float distance = ball.Position.x * side;

            // The net only exists below the roof; above it the ball reaches the side wall.
            bool insideGoal = distance > _pitch.GoalLineX && ball.Position.y < _pitch.CrossbarHeight;
            float wall = (insideGoal ? _pitch.NetBackX : _pitch.HalfWidth) - radius;
            if (distance > wall)
            {
                ball.Position.x = wall * side;
                float impact = ball.Velocity.x * side;
                if (impact > 0f)
                {
                    ball.Velocity.x = -impact * side * (insideGoal ? _ball.NetBounce : _ball.WallBounce);
                    if (insideGoal) ball.Velocity.y *= 0.5f;
                    Emit(insideGoal ? SimulationEventType.BallNet : SimulationEventType.BallWall, tick,
                        new Vector2(ball.Position.x + radius * side, ball.Position.y), new Vector2(-side, 0f), impact);
                }
            }

            var postTip = new Vector2(_pitch.GoalLineX * side, _pitch.CrossbarHeight);
            var roofEnd = new Vector2(_pitch.HalfWidth * side, _pitch.RoofHeightAtWall);
            if (BallCollision.Separate(ref ball.Position, radius, postTip, roofEnd, _pitch.CrossbarRadius, Vector2.up, out Vector2 normal))
            {
                float impact = BallCollision.Reflect(ref ball.Velocity, Vector2.zero, normal, _ball.PostBounce, 0f);
                bool onRoof = normal.y > 0.3f && ball.Position.x * side > _pitch.GoalLineX;
                if (onRoof) ball.Velocity.x = -side * Mathf.Max(-ball.Velocity.x * side, _pitch.RoofEjectSpeed);
                Emit(SimulationEventType.BallPost, tick, ball.Position - normal * radius, normal, impact);
            }
        }

        /// <summary>Players cannot get behind a ball that stops on the goal line, so it is eased back into play.</summary>
        private void ReleaseFromGoalMouth(ref BallState ball)
        {
            float side = ball.Position.x >= 0f ? 1f : -1f;
            float distance = ball.Position.x * side;
            bool onLine = distance > _pitch.GoalLineX - _ball.Radius && distance < _pitch.GoalLineX + _ball.Radius;
            if (onLine && Mathf.Abs(ball.Velocity.x) < 1f)
                ball.Velocity.x -= side * (_pitch.GoalMouthSlope + _ball.RollDeceleration) * Dt;
        }

        private void CollideWithPlayers(ref WorldState state)
        {
            // Alternate the order so that neither side is systematically resolved first.
            bool blueFirst = (state.Tick & 1) == 0;
            bool first = blueFirst
                ? CollideWithPlayer(ref state.Ball, state.Blue, TeamSide.Blue, state.Tick)
                : CollideWithPlayer(ref state.Ball, state.Red, TeamSide.Red, state.Tick);
            bool second = blueFirst
                ? CollideWithPlayer(ref state.Ball, state.Red, TeamSide.Red, state.Tick)
                : CollideWithPlayer(ref state.Ball, state.Blue, TeamSide.Blue, state.Tick);

            // Touching both players at once means the ball is trapped between them: let it squirt upwards.
            if (first && second)
                state.Ball.Velocity.y = Mathf.Max(state.Ball.Velocity.y, _ball.SqueezePopSpeed);

            state.Ball.Position.y = Mathf.Max(state.Ball.Position.y, _ball.Radius);
        }

        private bool CollideWithPlayer(ref BallState ball, in PlayerState player, TeamSide side, uint tick)
        {
            if (!player.Has(PlayerFlags.Connected)) return false;

            float facing = side.Facing();
            // A ball that was just struck leaves through the kicker's own leg.
            if (player.Has(PlayerFlags.KickConnected) && ball.Velocity.x * facing > 0f) return false;

            Vector2 head = new Vector2(player.Position.x, player.Position.y + _body.HeadHeight);
            Vector2 fallback = new Vector2(facing, 0f);
            bool touched = false;

            if (BallCollision.Separate(ref ball.Position, _ball.Radius, head, head, _body.HeadRadius, Vector2.up, out Vector2 normal))
            {
                touched = true;
                float impact = BallCollision.Reflect(ref ball.Velocity, player.Velocity, normal, _ball.HeadBounce, _ball.HeadMinSpeed);
                if (impact > 0f)
                {
                    if (player.Velocity.y > 2f)
                        ball.Velocity += new Vector2(facing * 0.85f, 0.35f) * _ball.JumpHeaderBoost;
                    ball.LastTouch = side;
                    ball.PowerTicks = 0;
                    Emit(SimulationEventType.Header, side, tick, ball.Position - normal * _ball.Radius, normal, impact);
                }
            }

            Vector2 low = new Vector2(player.Position.x, player.Position.y + _body.BodySegment.x);
            Vector2 high = new Vector2(player.Position.x, player.Position.y + _body.BodySegment.y);
            Vector2 before = ball.Position;
            if (BallCollision.Separate(ref ball.Position, _ball.Radius, low, high, _body.BodyRadius, fallback, out normal))
            {
                if (normal.y < -0.4f && before.y < _ball.Radius * 1.6f)
                {
                    // Landing on a grounded ball: roll it out sideways instead of crushing it into the pitch.
                    float direction = Mathf.Abs(before.x - player.Position.x) > 0.02f ? Mathf.Sign(before.x - player.Position.x) : facing;
                    ball.Position = before + new Vector2(direction * StompEjectStep, 0f);
                    ball.Velocity.x = direction * Mathf.Max(ball.Velocity.x * direction, StompEjectSpeed);
                    ball.LastTouch = side;
                    return false;
                }

                touched = true;
                float impact = BallCollision.Reflect(ref ball.Velocity, player.Velocity, normal, _ball.BodyBounce, _ball.BodyMinSpeed);
                if (impact > 0f)
                {
                    ball.LastTouch = side;
                    ball.PowerTicks = 0;
                    Emit(SimulationEventType.BodyBlock, side, tick, ball.Position - normal * _ball.Radius, normal, impact);
                }
            }

            return touched;
        }

        private void Emit(SimulationEventType type, uint tick, Vector2 position, Vector2 normal, float speed)
            => Emit(type, TeamSide.None, tick, position, normal, speed);

        private void Emit(SimulationEventType type, TeamSide side, uint tick, Vector2 position, Vector2 normal, float speed)
        {
            if (speed >= EventSpeed)
                _events.Add(new SimulationEvent(type, side, tick, position, normal, speed));
        }
    }
}
