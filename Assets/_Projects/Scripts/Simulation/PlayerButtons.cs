using System;

namespace HeadBall.Simulation
{
    /// <summary>
    /// One tick of player intent. This is the only gameplay data a client ever sends to the server.
    /// "Held" bits describe the current button state, "Pressed" bits are edges that must be consumed exactly once.
    /// </summary>
    [Flags]
    public enum PlayerButtons : byte
    {
        None = 0,
        Left = 1 << 0,
        Right = 1 << 1,
        JumpHeld = 1 << 2,
        JumpPressed = 1 << 3,
        KickPressed = 1 << 4,
        RematchPressed = 1 << 5,

        /// <summary>Always set by a real client so that a missing input can be told apart from an idle one.</summary>
        Valid = 1 << 7,

        HeldMask = Left | Right | JumpHeld,
        PressedMask = JumpPressed | KickPressed | RematchPressed
    }

    public static class PlayerButtonsExtensions
    {
        public static bool Has(this PlayerButtons value, PlayerButtons flag) => (value & flag) != 0;

        /// <summary>-1, 0 or 1. Opposite directions cancel out.</summary>
        public static float MoveAxis(this PlayerButtons value)
        {
            float axis = 0f;
            if (value.Has(PlayerButtons.Left)) axis -= 1f;
            if (value.Has(PlayerButtons.Right)) axis += 1f;
            return axis;
        }

        /// <summary>
        /// Folds a newer input into one that has not been simulated yet.
        /// Held state is replaced, edges are kept so a press is never lost.
        /// </summary>
        public static PlayerButtons Merge(PlayerButtons pending, PlayerButtons newer)
            => (newer & PlayerButtons.HeldMask) | ((pending | newer) & PlayerButtons.PressedMask);
    }
}
