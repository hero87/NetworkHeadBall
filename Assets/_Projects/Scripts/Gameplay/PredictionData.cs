using FishNet.Object.Prediction;
using UnityEngine;

namespace NetworkHeadBall.Gameplay
{
    public struct PlayerReplicateData : IReplicateData
    {
        public sbyte Horizontal;
        public byte Flags; // bit 0 = JumpHeld, bit 1 = JumpPressed, bit 2 = KickPressed

        private uint _tick;

        public const byte FlagJumpHeld = 1 << 0;
        public const byte FlagJumpPressed = 1 << 1;
        public const byte FlagKickPressed = 1 << 2;

        public bool JumpHeld => (Flags & FlagJumpHeld) != 0;
        public bool JumpPressed => (Flags & FlagJumpPressed) != 0;
        public bool KickPressed => (Flags & FlagKickPressed) != 0;

        public PlayerReplicateData(sbyte horizontal, bool jumpHeld, bool jumpPressed, bool kickPressed)
        {
            Horizontal = horizontal;
            Flags = 0;
            if (jumpHeld) Flags |= FlagJumpHeld;
            if (jumpPressed) Flags |= FlagJumpPressed;
            if (kickPressed) Flags |= FlagKickPressed;
            _tick = 0;
        }

        public void Dispose() { }
        public uint GetTick() => _tick;
        public void SetTick(uint value) => _tick = value;
    }

    public struct PlayerReconcileData : IReconcileData
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public byte Grounded;
        public byte CoyoteTicks;
        public byte JumpBufferTicks;
        public byte KickBufferTicks;
        public byte KickCooldownTicks;
        public byte KickAnimTicks;

        private uint _tick;

        public PlayerReconcileData(
            Vector2 position,
            Vector2 velocity,
            bool grounded,
            byte coyoteTicks,
            byte jumpBufferTicks,
            byte kickBufferTicks,
            byte kickCooldownTicks,
            byte kickAnimTicks)
        {
            Position = position;
            Velocity = velocity;
            Grounded = grounded ? (byte)1 : (byte)0;
            CoyoteTicks = coyoteTicks;
            JumpBufferTicks = jumpBufferTicks;
            KickBufferTicks = kickBufferTicks;
            KickCooldownTicks = kickCooldownTicks;
            KickAnimTicks = kickAnimTicks;
            _tick = 0;
        }

        public void Dispose() { }
        public uint GetTick() => _tick;
        public void SetTick(uint value) => _tick = value;
    }

    public struct BallReplicateData : IReplicateData
    {
        public byte Active;
        public byte ResetVersion;

        private uint _tick;

        public BallReplicateData(bool active, byte resetVersion)
        {
            Active = active ? (byte)1 : (byte)0;
            ResetVersion = resetVersion;
            _tick = 0;
        }

        public void Dispose() { }
        public uint GetTick() => _tick;
        public void SetTick(uint value) => _tick = value;
    }

    public struct BallReconcileData : IReconcileData
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Rotation;
        public float AngularVelocity;
        public byte LastKickTeam;
        public byte ResetVersion;
        public uint LastKickTick;

        private uint _tick;

        public BallReconcileData(
            Vector2 position,
            Vector2 velocity,
            float rotation,
            float angularVelocity,
            byte lastKickTeam,
            byte resetVersion,
            uint lastKickTick)
        {
            Position = position;
            Velocity = velocity;
            Rotation = rotation;
            AngularVelocity = angularVelocity;
            LastKickTeam = lastKickTeam;
            ResetVersion = resetVersion;
            LastKickTick = lastKickTick;
            _tick = 0;
        }

        public void Dispose() { }
        public uint GetTick() => _tick;
        public void SetTick(uint value) => _tick = value;
    }
}
