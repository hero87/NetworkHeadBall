using UnityEngine;

namespace HeadBall.Networking.Client
{
    /// <summary>Counts how far predictions were off. Read by the debug overlay and the automated network tests.</summary>
    public sealed class PredictionStats
    {
        public const float NoticeableError = 0.05f;

        public int Reconciles { get; private set; }
        public int ReplayedTicks { get; private set; }
        public Channel Own;
        public Channel Opponent;
        public Channel Ball;

        public struct Channel
        {
            public int Corrections;
            public float ErrorSum;
            public float LargestError;

            public float AverageError(int samples) => samples > 0 ? ErrorSum / samples : 0f;

            internal void Add(float error)
            {
                ErrorSum += error;
                LargestError = Mathf.Max(LargestError, error);
                if (error > NoticeableError) Corrections++;
            }
        }

        internal void AddReconcile(int replayedTicks, float ownError, float opponentError, float ballError)
        {
            Reconciles++;
            ReplayedTicks += replayedTicks;
            Own.Add(ownError);
            Opponent.Add(opponentError);
            Ball.Add(ballError);
        }

        public void Reset()
        {
            Reconciles = 0;
            ReplayedTicks = 0;
            Own = Opponent = Ball = default;
        }
    }
}
