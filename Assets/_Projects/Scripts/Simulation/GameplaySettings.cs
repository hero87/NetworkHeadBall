using System;
using UnityEngine;

namespace HeadBall.Simulation
{
    [Serializable]
    public sealed class PitchSettings
    {
        [Tooltip("Distance from the centre to the side walls.")]
        public float HalfWidth = 9.6f;
        public float CeilingHeight = 8.7f;
        [Tooltip("Distance from the centre to each goal line.")]
        public float GoalLineX = 6.85f;
        [Tooltip("Height of the crossbar centre line at the goal mouth.")]
        public float CrossbarHeight = 2.84f;
        [Tooltip("Height of the goal roof where it meets the wall. Higher than the crossbar so the ball rolls back into play.")]
        public float RoofHeightAtWall = 3.25f;
        public float CrossbarRadius = 0.12f;
        [Tooltip("Minimum speed at which the goal roof throws the ball back into play. Stops it from being juggled up there.")]
        public float RoofEjectSpeed = 4.5f;
        [Tooltip("Distance from the centre to the back of the net.")]
        public float NetBackX = 9.2f;
        [Tooltip("How far from the centre players may walk.")]
        public float PlayerLimitX = 6.7f;
        [Tooltip("A ball that comes to rest in the goal mouth rolls back towards the pitch at this acceleration, so play can never stall.")]
        public float GoalMouthSlope = 3f;
    }

    [Serializable]
    public sealed class MovementSettings
    {
        public float MaxSpeed = 7.2f;
        public float GroundAcceleration = 75f;
        public float GroundDeceleration = 85f;
        [Tooltip("Used while the input opposes the current velocity.")]
        public float TurnAcceleration = 125f;
        public float AirAcceleration = 48f;
        public float AirDeceleration = 22f;

        [Header("Jump")]
        public float JumpVelocity = 12.4f;
        public float Gravity = 31f;
        [Tooltip("Gravity multiplier while falling, for a snappier landing.")]
        public float FallGravityMultiplier = 1.35f;
        public float MaxFallSpeed = 20f;
        [Tooltip("Upward velocity is multiplied by this when jump is released early.")]
        [Range(0.1f, 1f)] public float JumpCutMultiplier = 0.5f;
        [Tooltip("Ticks after leaving the ground during which a jump is still allowed.")]
        [Range(0, 20)] public int CoyoteTicks = 5;
        [Tooltip("Ticks a jump press is remembered before landing.")]
        [Range(0, 20)] public int JumpBufferTicks = 7;

        [Header("Body")]
        public float BodyRadius = 0.32f;
        [Tooltip("Height of the lower and upper end of the body capsule's core segment.")]
        public Vector2 BodySegment = new Vector2(0.32f, 1.05f);
        public float HeadRadius = 0.54f;
        public float HeadHeight = 1.76f;
        [Tooltip("Radius used when players push against each other.")]
        public float PushRadius = 0.52f;
    }

    [Serializable]
    public sealed class KickSettings
    {
        [Tooltip("Ticks of wind-up before the foot can touch the ball.")]
        [Range(0, 10)] public int StartupTicks = 1;
        [Range(1, 30)] public int ActiveTicks = 9;
        [Range(1, 60)] public int TotalTicks = 18;
        [Tooltip("Ticks from the start of one swing to the next.")]
        [Range(1, 60)] public int CooldownTicks = 21;
        [Range(0, 20)] public int BufferTicks = 7;
        [Tooltip("Centre of the foot hitbox relative to the player's feet, facing right.")]
        public Vector2 HitboxOffset = new Vector2(0.62f, 0.45f);
        public float HitboxRadius = 0.58f;

        [Header("Shots (x = angle in degrees, y = speed)")]
        [Tooltip("No direction held.")]
        public Vector2 NeutralShot = new Vector2(38f, 14f);
        [Tooltip("Holding towards the opponent's goal.")]
        public Vector2 DrivenShot = new Vector2(20f, 17.5f);
        [Tooltip("Holding away from the opponent's goal.")]
        public Vector2 LobShot = new Vector2(62f, 14.5f);
        [Tooltip("Airborne, any direction but backwards.")]
        public Vector2 VolleyShot = new Vector2(4f, 19f);
        [Tooltip("Share of the player's velocity added to the shot.")]
        [Range(0f, 1f)] public float VelocityInheritance = 0.25f;
        [Tooltip("Extra vertical speed per unit the ball is above the foot.")]
        public float HeightInfluence = 2.5f;
        [Tooltip("Vertical speed of the ball when both players strike it in the same tick.")]
        public float ClashPopSpeed = 12f;
        [Tooltip("Shots at or above this speed are presented as power shots.")]
        public float PowerShotSpeed = 17f;
        [Range(0, 120)] public int PowerShotTicks = 40;
    }

    [Serializable]
    public sealed class BallSettings
    {
        public float Radius = 0.42f;
        public float Gravity = 19f;
        public float MaxSpeed = 22f;
        [Tooltip("Fraction of speed lost per second in the air.")]
        public float AirDrag = 0.12f;
        [Tooltip("Horizontal deceleration while rolling.")]
        public float RollDeceleration = 2.4f;
        [Range(0f, 1f)] public float GroundBounce = 0.74f;
        [Range(0f, 1f)] public float GroundGrip = 0.96f;
        [Range(0f, 1f)] public float WallBounce = 0.8f;
        [Range(0f, 1f)] public float PostBounce = 0.65f;
        [Range(0f, 1f)] public float NetBounce = 0.12f;
        [Tooltip("Vertical impacts slower than this stop bouncing.")]
        public float RestSpeed = 1.1f;

        [Header("Against players")]
        [Range(0f, 1f)] public float HeadBounce = 0.62f;
        [Tooltip("Minimum separation speed after a header.")]
        public float HeadMinSpeed = 5.2f;
        [Tooltip("Speed added towards the opponent's goal when heading while jumping upwards.")]
        public float JumpHeaderBoost = 4f;
        [Range(0f, 1f)] public float BodyBounce = 0.42f;
        public float BodyMinSpeed = 1.6f;
        [Tooltip("Upward speed given to a ball that is squeezed with nowhere to go.")]
        public float SqueezePopSpeed = 9f;
    }

    [Serializable]
    public sealed class MatchSettings
    {
        [Range(10, 600)] public int DurationSeconds = 90;
        [Range(1, 10)] public int StartCountdownSeconds = 3;
        [Tooltip("Shorter countdown used after a goal.")]
        [Range(0.5f, 5f)] public float KickoffCountdownSeconds = 1.5f;
        [Range(0.5f, 6f)] public float GoalCelebrationSeconds = 2.4f;
        public Vector2 PlayerSpawn = new Vector2(3.6f, 0f);
        public Vector2 BallSpawn = new Vector2(0f, 4.2f);
        [Tooltip("Horizontal speed of the kickoff ball towards the side that conceded.")]
        public float KickoffBallSpeed = 1.2f;
    }

    /// <summary>
    /// All gameplay tuning in one asset. Server and clients must ship the same values because
    /// clients predict with them; <see cref="ComputeHash"/> is compared when connecting.
    /// </summary>
    [CreateAssetMenu(menuName = "HeadBall/Gameplay Settings", fileName = "GameplaySettings")]
    public sealed class GameplaySettings : ScriptableObject
    {
        public const int TickRate = 60;
        public const float TickDelta = 1f / TickRate;

        public PitchSettings Pitch = new PitchSettings();
        public MovementSettings Movement = new MovementSettings();
        public KickSettings Kick = new KickSettings();
        public BallSettings Ball = new BallSettings();
        public MatchSettings Match = new MatchSettings();

        public static int SecondsToTicks(float seconds) => Mathf.RoundToInt(seconds * TickRate);

        /// <summary>FNV-1a over the serialized values, stable across processes and platforms.</summary>
        public uint ComputeHash()
        {
            string json = JsonUtility.ToJson(this);
            uint hash = 2166136261;
            for (int i = 0; i < json.Length; i++)
                hash = (hash ^ json[i]) * 16777619;
            return hash;
        }
    }
}
