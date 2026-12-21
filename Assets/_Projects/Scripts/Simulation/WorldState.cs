using System;
using UnityEngine;

namespace HeadBall.Simulation
{
    public enum MatchPhase : byte
    {
        /// <summary>Fewer than two players. Free practice, goals do not count.</summary>
        Warmup = 0,
        /// <summary>Players and ball are locked on their kickoff spots.</summary>
        Countdown = 1,
        Playing = 2,
        /// <summary>A goal was just scored, the ball settles in the net.</summary>
        GoalScored = 3,
        Finished = 4
    }

    [Flags]
    public enum PlayerFlags : byte
    {
        None = 0,
        Connected = 1 << 0,
        Grounded = 1 << 1,
        /// <summary>Set once the current swing has struck the ball, so one press can never hit twice.</summary>
        KickConnected = 1 << 2,
        /// <summary>The current jump has not been cut short by releasing the button yet.</summary>
        JumpRising = 1 << 3,
        WantsRematch = 1 << 4
    }

    /// <summary>Complete simulation state of one footballer. <see cref="Position"/> is at the feet.</summary>
    public struct PlayerState
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public PlayerFlags Flags;
        /// <summary>Held buttons of the last simulated input. Used to extrapolate players whose input is unknown.</summary>
        public PlayerButtons HeldButtons;
        /// <summary>Ticks since the current swing started, 0 when not kicking.</summary>
        public byte KickTick;
        public byte KickCooldown;
        public byte KickBuffer;
        public byte JumpBuffer;
        public byte Coyote;

        public bool Has(PlayerFlags flag) => (Flags & flag) != 0;

        public void Set(PlayerFlags flag, bool value)
        {
            if (value) Flags |= flag;
            else Flags &= ~flag;
        }
    }

    public struct BallState
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public TeamSide LastTouch;
        /// <summary>Remaining ticks during which the ball counts as a power shot. Presentation only.</summary>
        public byte PowerTicks;
    }

    public struct MatchState
    {
        public MatchPhase Phase;
        /// <summary>Remaining ticks of a timed phase (countdown, goal celebration).</summary>
        public ushort PhaseTicks;
        /// <summary>Remaining match clock.</summary>
        public ushort ClockTicks;
        public byte BlueScore;
        public byte RedScore;
        public TeamSide LastScorer;
        /// <summary>Increments whenever everything is teleported. Lets presentation snap instead of smoothing.</summary>
        public byte ResetId;

        public TeamSide Winner =>
            BlueScore == RedScore ? TeamSide.None : BlueScore > RedScore ? TeamSide.Blue : TeamSide.Red;

        public byte GetScore(TeamSide side) => side == TeamSide.Red ? RedScore : BlueScore;
    }

    /// <summary>
    /// Everything that matters to gameplay, as one plain value. It is copied for prediction, sent as a
    /// single atomic snapshot for reconciliation, and compared in tests.
    /// </summary>
    public struct WorldState
    {
        public uint Tick;
        public BallState Ball;
        public PlayerState Blue;
        public PlayerState Red;
        public MatchState Match;

        public readonly PlayerState GetPlayer(TeamSide side) => side == TeamSide.Red ? Red : Blue;

        public readonly int ConnectedPlayers =>
            (Blue.Has(PlayerFlags.Connected) ? 1 : 0) + (Red.Has(PlayerFlags.Connected) ? 1 : 0);
    }
}
