using UnityEngine;

namespace NetworkHeadBall.Gameplay
{
    public enum TeamSide : byte
    {
        None = 0,
        Blue = 1,
        Red = 2
    }

    public enum MatchState : byte
    {
        WaitingForPlayers = 0,
        Countdown = 1,
        Playing = 2,
        GoalScored = 3,
        MatchEnded = 4
    }

    public static class ArenaBounds
    {
        public const float PitchFloorY = -3.85f;
        public const float CeilingY = 4.90f;
        public const float LeftWallX = -9.15f;
        public const float RightWallX = 9.15f;
        public const float LeftGoalLineX = -7.65f;
        public const float RightGoalLineX = 7.65f;
        public const float GoalCrossbarY = -0.55f;
        public const float PlayerHalfHeight = 1.025f;
        public const float BallRadius = 0.42f;

        public static readonly Vector2 BlueSpawnPosition = new Vector2(-4.2f, PitchFloorY + PlayerHalfHeight + 0.05f);
        public static readonly Vector2 RedSpawnPosition = new Vector2(4.2f, PitchFloorY + PlayerHalfHeight + 0.05f);
        public static readonly Vector2 BallKickoffPosition = new Vector2(0f, 0.85f);
    }
}
