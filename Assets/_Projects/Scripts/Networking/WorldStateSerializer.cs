using FishNet.Serializing;
using HeadBall.Simulation;

namespace HeadBall.Networking
{
    /// <summary>
    /// FishNet custom serializer for <see cref="WorldState"/> (76 bytes). Positions and velocities are sent at full
    /// precision on purpose: the client replays from this state, and rounding it would create corrections on every tick.
    /// </summary>
    public static class WorldStateSerializer
    {
        public static void WriteWorldState(this Writer writer, WorldState value)
        {
            writer.WriteUInt32Unpacked(value.Tick);

            writer.WriteVector2Unpacked(value.Ball.Position);
            writer.WriteVector2Unpacked(value.Ball.Velocity);
            writer.WriteUInt8Unpacked((byte)value.Ball.LastTouch);
            writer.WriteUInt8Unpacked(value.Ball.PowerTicks);

            WritePlayer(writer, value.Blue);
            WritePlayer(writer, value.Red);

            // Phase and scorer share a byte.
            writer.WriteUInt8Unpacked((byte)((byte)value.Match.Phase | ((byte)value.Match.LastScorer << 4)));
            writer.WriteUInt16Unpacked(value.Match.PhaseTicks);
            writer.WriteUInt16Unpacked(value.Match.ClockTicks);
            writer.WriteUInt8Unpacked(value.Match.BlueScore);
            writer.WriteUInt8Unpacked(value.Match.RedScore);
            writer.WriteUInt8Unpacked(value.Match.ResetId);
        }

        public static WorldState ReadWorldState(this Reader reader)
        {
            WorldState value = default;
            value.Tick = reader.ReadUInt32Unpacked();

            value.Ball.Position = reader.ReadVector2Unpacked();
            value.Ball.Velocity = reader.ReadVector2Unpacked();
            value.Ball.LastTouch = (TeamSide)reader.ReadUInt8Unpacked();
            value.Ball.PowerTicks = reader.ReadUInt8Unpacked();

            value.Blue = ReadPlayer(reader);
            value.Red = ReadPlayer(reader);

            byte phaseAndScorer = reader.ReadUInt8Unpacked();
            value.Match.Phase = (MatchPhase)(phaseAndScorer & 0x0F);
            value.Match.LastScorer = (TeamSide)(phaseAndScorer >> 4);
            value.Match.PhaseTicks = reader.ReadUInt16Unpacked();
            value.Match.ClockTicks = reader.ReadUInt16Unpacked();
            value.Match.BlueScore = reader.ReadUInt8Unpacked();
            value.Match.RedScore = reader.ReadUInt8Unpacked();
            value.Match.ResetId = reader.ReadUInt8Unpacked();
            return value;
        }

        private static void WritePlayer(Writer writer, in PlayerState player)
        {
            writer.WriteVector2Unpacked(player.Position);
            writer.WriteVector2Unpacked(player.Velocity);
            writer.WriteUInt8Unpacked((byte)player.Flags);
            writer.WriteUInt8Unpacked((byte)player.HeldButtons);
            writer.WriteUInt8Unpacked(player.KickTick);
            writer.WriteUInt8Unpacked(player.KickCooldown);
            writer.WriteUInt8Unpacked(player.KickBuffer);
            writer.WriteUInt8Unpacked(player.JumpBuffer);
            writer.WriteUInt8Unpacked(player.Coyote);
        }

        private static PlayerState ReadPlayer(Reader reader)
        {
            PlayerState player = default;
            player.Position = reader.ReadVector2Unpacked();
            player.Velocity = reader.ReadVector2Unpacked();
            player.Flags = (PlayerFlags)reader.ReadUInt8Unpacked();
            player.HeldButtons = (PlayerButtons)reader.ReadUInt8Unpacked();
            player.KickTick = reader.ReadUInt8Unpacked();
            player.KickCooldown = reader.ReadUInt8Unpacked();
            player.KickBuffer = reader.ReadUInt8Unpacked();
            player.JumpBuffer = reader.ReadUInt8Unpacked();
            player.Coyote = reader.ReadUInt8Unpacked();
            return player;
        }
    }
}
