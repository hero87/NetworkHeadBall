using FishNet.Object.Prediction;
using HeadBall.Simulation;

namespace HeadBall.Networking
{
    /// <summary>Client -> server, once per tick, with redundancy. A single byte of intent.</summary>
    public struct PlayerInputData : IReplicateData
    {
        public PlayerButtons Buttons;
        private uint _tick;

        public PlayerInputData(PlayerButtons buttons)
        {
            Buttons = buttons;
            _tick = 0;
        }

        public uint GetTick() => _tick;
        public void SetTick(uint value) => _tick = value;
        public void Dispose() { }
    }

    /// <summary>
    /// Server -> client, once per tick, unreliable. Contains the whole world so that ball, players and
    /// score can never be corrected to different moments in time.
    /// </summary>
    public struct WorldReconcileData : IReconcileData
    {
        public WorldState State;
        private uint _tick;

        public WorldReconcileData(in WorldState state)
        {
            State = state;
            _tick = 0;
        }

        public uint GetTick() => _tick;
        public void SetTick(uint value) => _tick = value;
        public void Dispose() { }
    }
}
