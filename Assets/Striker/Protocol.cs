using FishNet.Broadcast;
using UnityEngine;

namespace Striker
{
    public struct PlayInput : IBroadcast
    {
        public uint Round, Sequence;
        public Command Current, Previous, Older;
    }

    public struct ReplayVote : IBroadcast { public uint Round; }

    public struct Snapshot : IBroadcast
    {
        public byte Side;
        public uint Ack;
        public MatchState State;
    }

    // A bounded per-connection jitter buffer. It never advances the simulation.
    public sealed class InputStream
    {
        readonly Command[] commands = new Command[32];
        readonly uint[] ids = new uint[32];
        uint newest;
        int missed;
        sbyte held;
        public uint Ack { get; private set; }

        public void Clear()
        {
            newest = Ack = 0;
            held = 0;
            missed = 0;
            System.Array.Clear(ids,0,ids.Length);
        }

        public void Receive(PlayInput packet)
        {
            uint n = packet.Sequence;
            if (n <= Ack || n > Ack + 600) return;
            if (n > 2) Store(n-2,packet.Older);
            if (n > 1) Store(n-1,packet.Previous);
            Store(n,packet.Current);
            if (n > newest) newest = n;
        }

        void Store(uint n, Command command)
        {
            if (n <= Ack || n + 32 <= newest || ids[n & 31] == n) return;
            ids[n & 31] = n;
            command.Axis = (sbyte)Mathf.Clamp((int)command.Axis,-1,1);
            commands[n & 31] = command;
        }

        public Command Consume()
        {
            if (newest <= Ack)
                return new Command { Axis = ++missed <= 6 ? held : (sbyte)0 };

            // Recover button edges if a stalled client sends a burst. One move per server tick.
            missed = 0;
            if (newest - Ack > 32) Ack = newest - 32;
            Command result = new Command { Axis = held };
            do
            {
                uint index = ++Ack & 31;
                if (ids[index] != Ack) continue;
                result.Buttons |= commands[index].Buttons;
                result.Axis = commands[index].Axis;
            } while (newest - Ack > 3);
            held = result.Axis;
            return result;
        }
    }
}
