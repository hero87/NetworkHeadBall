using UnityEngine;

namespace HeadBall.Simulation
{
    /// <summary>Moves footballers: running, jumping and shoving each other. Holds no state of its own.</summary>
    internal sealed class PlayerMotor
    {
        private const float Dt = GameplaySettings.TickDelta;

        private readonly MovementSettings _movement;
        private readonly PitchSettings _pitch;
        private readonly SimulationEventBuffer _events;

        public PlayerMotor(GameplaySettings settings, SimulationEventBuffer events)
        {
            _movement = settings.Movement;
            _pitch = settings.Pitch;
            _events = events;
        }

        public void Move(ref PlayerState player, TeamSide side, PlayerButtons input, uint tick)
        {
            UpdateHorizontal(ref player, input.MoveAxis());
            UpdateJump(ref player, side, input, tick);
            Integrate(ref player, side, tick);
        }

        private void UpdateHorizontal(ref PlayerState player, float axis)
        {
            bool grounded = player.Has(PlayerFlags.Grounded);
            float acceleration;
            if (axis == 0f)
                acceleration = grounded ? _movement.GroundDeceleration : _movement.AirDeceleration;
            else if (axis * player.Velocity.x < 0f)
                acceleration = grounded ? _movement.TurnAcceleration : _movement.AirAcceleration;
            else
                acceleration = grounded ? _movement.GroundAcceleration : _movement.AirAcceleration;

            player.Velocity.x = Mathf.MoveTowards(player.Velocity.x, axis * _movement.MaxSpeed, acceleration * Dt);
        }

        private void UpdateJump(ref PlayerState player, TeamSide side, PlayerButtons input, uint tick)
        {
            if (player.Has(PlayerFlags.Grounded)) player.Coyote = (byte)_movement.CoyoteTicks;
            else if (player.Coyote > 0) player.Coyote--;

            if (input.Has(PlayerButtons.JumpPressed)) player.JumpBuffer = (byte)_movement.JumpBufferTicks;
            else if (player.JumpBuffer > 0) player.JumpBuffer--;

            bool canJump = player.Has(PlayerFlags.Grounded) || player.Coyote > 0;
            if (player.JumpBuffer > 0 && canJump)
            {
                player.Velocity.y = _movement.JumpVelocity;
                player.JumpBuffer = 0;
                player.Coyote = 0;
                player.Set(PlayerFlags.Grounded, false);
                player.Set(PlayerFlags.JumpRising, true);
                _events.Add(new SimulationEvent(SimulationEventType.Jump, side, tick, player.Position, Vector2.up, _movement.JumpVelocity));
            }

            if (player.Has(PlayerFlags.JumpRising))
            {
                if (player.Velocity.y <= 0f)
                {
                    player.Set(PlayerFlags.JumpRising, false);
                }
                else if (!input.Has(PlayerButtons.JumpHeld) && !input.Has(PlayerButtons.JumpPressed))
                {
                    player.Velocity.y *= _movement.JumpCutMultiplier;
                    player.Set(PlayerFlags.JumpRising, false);
                }
            }
        }

        private void Integrate(ref PlayerState player, TeamSide side, uint tick)
        {
            bool wasGrounded = player.Has(PlayerFlags.Grounded);
            if (!wasGrounded)
            {
                float gravity = _movement.Gravity * (player.Velocity.y < 0f ? _movement.FallGravityMultiplier : 1f);
                player.Velocity.y = Mathf.Max(player.Velocity.y - gravity * Dt, -_movement.MaxFallSpeed);
            }

            player.Position += player.Velocity * Dt;

            if (player.Position.y <= 0f && player.Velocity.y <= 0f)
            {
                if (!wasGrounded)
                    _events.Add(new SimulationEvent(SimulationEventType.Land, side, tick, new Vector2(player.Position.x, 0f), Vector2.up, -player.Velocity.y));

                player.Position.y = 0f;
                player.Velocity.y = 0f;
                player.Set(PlayerFlags.Grounded, true);
            }
            else if (player.Position.y > 0f)
            {
                player.Set(PlayerFlags.Grounded, false);
            }

            ClampToPitch(ref player);
        }

        /// <summary>Two players can never overlap; the push is split evenly so neither side has an advantage.</summary>
        public void Separate(ref PlayerState blue, ref PlayerState red)
        {
            float radius = _movement.PushRadius;
            float low = radius;
            float high = _movement.HeadHeight + _movement.HeadRadius - radius;

            // Closest points of two vertical segments.
            float blueLow = blue.Position.y + low, blueHigh = blue.Position.y + high;
            float redLow = red.Position.y + low, redHigh = red.Position.y + high;
            float dy = 0f;
            if (redLow > blueHigh) dy = redLow - blueHigh;
            else if (blueLow > redHigh) dy = redHigh - blueLow;

            float dx = red.Position.x - blue.Position.x;
            float minimum = radius * 2f;
            float distanceSqr = dx * dx + dy * dy;
            if (distanceSqr >= minimum * minimum) return;

            float distance = Mathf.Sqrt(distanceSqr);
            Vector2 normal = distance > 1e-4f ? new Vector2(dx, dy) / distance : Vector2.right;
            // Never balance on top of the opponent, always slide off.
            if (Mathf.Abs(normal.x) < 0.35f)
                normal = new Vector2(dx >= 0f ? 0.35f : -0.35f, normal.y >= 0f ? 0.937f : -0.937f);

            Vector2 push = normal * ((minimum - distance) * 0.5f);
            blue.Position -= push;
            red.Position += push;
            blue.Position.y = Mathf.Max(blue.Position.y, 0f);
            red.Position.y = Mathf.Max(red.Position.y, 0f);

            float approach = (blue.Velocity.x - red.Velocity.x) * normal.x + (blue.Velocity.y - red.Velocity.y) * normal.y;
            if (approach > 0f)
            {
                Vector2 impulse = normal * (approach * 0.5f);
                blue.Velocity -= impulse;
                red.Velocity += impulse;
                if (blue.Has(PlayerFlags.Grounded)) blue.Velocity.y = Mathf.Max(blue.Velocity.y, 0f);
                if (red.Has(PlayerFlags.Grounded)) red.Velocity.y = Mathf.Max(red.Velocity.y, 0f);
            }

            ClampToPitch(ref blue);
            ClampToPitch(ref red);
        }

        private void ClampToPitch(ref PlayerState player)
        {
            float limit = _pitch.PlayerLimitX;
            if (player.Position.x > limit)
            {
                player.Position.x = limit;
                player.Velocity.x = Mathf.Min(player.Velocity.x, 0f);
            }
            else if (player.Position.x < -limit)
            {
                player.Position.x = -limit;
                player.Velocity.x = Mathf.Max(player.Velocity.x, 0f);
            }
        }
    }
}
