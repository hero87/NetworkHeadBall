using UnityEngine;

namespace NetworkHeadBall.Config
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "NetworkHeadBall/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Player Movement")]
        [Tooltip("Maximum horizontal running speed (units/sec).")]
        public float MoveSpeed = 8.4f;
        [Tooltip("Ground horizontal acceleration (units/sec^2).")]
        public float GroundAcceleration = 72f;
        [Tooltip("Ground horizontal deceleration when stopping (units/sec^2).")]
        public float GroundDeceleration = 64f;
        [Tooltip("Ground turn-around deceleration boost when reversing direction.")]
        public float GroundTurnAcceleration = 96f;
        [Tooltip("Air horizontal acceleration (units/sec^2).")]
        public float AirAcceleration = 46f;
        [Tooltip("Air horizontal deceleration (units/sec^2).")]
        public float AirDeceleration = 18f;

        [Header("Player Jumping & Gravity")]
        [Tooltip("Upward velocity applied when jumping.")]
        public float JumpVelocity = 12.6f;
        [Tooltip("Extra downward gravity acceleration when rising (on top of Physics2D gravity).")]
        public float RiseGravityMultiplier = 2.6f;
        [Tooltip("Extra downward gravity acceleration when falling for snappy arcade feel.")]
        public float FallGravityMultiplier = 3.7f;
        [Tooltip("Extra gravity when jump button is released early for variable jump height.")]
        public float LowJumpGravityMultiplier = 4.6f;
        [Tooltip("Maximum downward fall speed.")]
        public float MaxFallSpeed = 19f;
        [Tooltip("Coyote time duration after walking off a surface (seconds).")]
        public float CoyoteTime = 0.10f;
        [Tooltip("Jump input buffer window before landing (seconds).")]
        public float JumpBufferTime = 0.12f;

        [Header("Player Kicking")]
        [Tooltip("Kick input buffer window (seconds).")]
        public float KickBufferTime = 0.10f;
        [Tooltip("Cooldown between kicks (seconds).")]
        public float KickCooldown = 0.34f;
        [Tooltip("Horizontal reach of the kick hitbox in front of the player.")]
        public float KickReachX = 1.65f;
        [Tooltip("Vertical half-extent of the kick hitbox.")]
        public float KickReachY = 1.35f;
        [Tooltip("Forward offset of the kick hitbox center relative to player.")]
        public float KickOffsetX = 0.65f;
        [Tooltip("Vertical offset of the kick hitbox center relative to player.")]
        public float KickOffsetY = -0.25f;
        [Tooltip("Standard forward kick power.")]
        public float GroundKickSpeed = 16.5f;
        [Tooltip("Upward velocity component on a standard forward kick.")]
        public float GroundKickLift = 6.2f;
        [Tooltip("High lob/chip shot horizontal velocity when kicking while backing up.")]
        public float LobKickSpeed = 12.2f;
        [Tooltip("High lob/chip shot upward velocity when kicking while backing up.")]
        public float LobKickLift = 11.4f;
        [Tooltip("Aerial volley horizontal velocity when kicking mid-air.")]
        public float AerialKickSpeed = 18.2f;
        [Tooltip("Aerial volley upward/downward velocity bias.")]
        public float AerialKickLift = 3.8f;
        [Tooltip("Spin (angular velocity deg/s) imparted on a kicked ball.")]
        public float KickSpinSpeed = 720f;
        [Tooltip("Upward velocity boost when heading the ball while jumping upward.")]
        public float HeaderImpulseBoost = 3.2f;

        [Header("Ball Physics")]
        [Tooltip("Gravity scale applied to the football.")]
        public float BallGravityScale = 2.15f;
        [Tooltip("Maximum football speed to prevent tunneling or extreme bounces.")]
        public float BallMaxSpeed = 23.5f;
        [Tooltip("Maximum football angular velocity (deg/s).")]
        public float BallMaxAngularSpeed = 1080f;
        [Tooltip("Minimum bounce speed before damping micro-bounces on pitch.")]
        public float BallBounceFloorThreshold = 0.55f;
        [Tooltip("Linear damping applied to the ball in air.")]
        public float BallLinearDamping = 0.18f;
        [Tooltip("Angular damping applied to the ball.")]
        public float BallAngularDamping = 0.45f;
        [Tooltip("Minimum speed required for ball to show power flame trail.")]
        public float BallPowerTrailSpeed = 12.5f;

        [Header("Match Rules")]
        [Tooltip("Total match duration in seconds.")]
        public float MatchDurationSeconds = 90f;
        [Tooltip("Pre-match countdown duration in seconds.")]
        public float CountdownSeconds = 3f;
        [Tooltip("Celebration pause after scoring a goal before resetting (seconds).")]
        public float GoalCelebrationSeconds = 2.4f;
        [Tooltip("Brief kickoff countdown after a goal reset (seconds).")]
        public float PostGoalCountdownSeconds = 1.5f;

        [Header("Camera & Game Feel")]
        [Tooltip("Camera micro-shake intensity on a power kick.")]
        public float KickShakeIntensity = 0.14f;
        [Tooltip("Camera shake intensity on a goal.")]
        public float GoalShakeIntensity = 0.38f;
        [Tooltip("Camera follow horizontal strength toward ball.")]
        public float CameraFollowStrengthX = 0.08f;
        [Tooltip("Camera max horizontal offset.")]
        public float CameraMaxOffsetX = 0.55f;
    }
}
