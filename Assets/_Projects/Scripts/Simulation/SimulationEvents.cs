using UnityEngine;

namespace HeadBall.Simulation
{
    public enum SimulationEventType : byte
    {
        Jump,
        Land,
        KickSwing,
        KickHit,
        Header,
        BodyBlock,
        BallGround,
        BallWall,
        BallPost,
        BallNet,
        Count
    }

    /// <summary>Something that happened inside a tick that presentation may want to react to.</summary>
    public readonly struct SimulationEvent
    {
        public readonly SimulationEventType Type;
        public readonly TeamSide Side;
        public readonly uint Tick;
        public readonly Vector2 Position;
        /// <summary>Surface normal or shot direction, depending on the type.</summary>
        public readonly Vector2 Direction;
        /// <summary>Impact speed in units per second.</summary>
        public readonly float Strength;

        public SimulationEvent(SimulationEventType type, TeamSide side, uint tick, Vector2 position, Vector2 direction, float strength)
        {
            Type = type;
            Side = side;
            Tick = tick;
            Position = position;
            Direction = direction;
            Strength = strength;
        }
    }

    /// <summary>Fixed-size, allocation-free event list that is reused every tick.</summary>
    public sealed class SimulationEventBuffer
    {
        private const int Capacity = 32;
        private readonly SimulationEvent[] _events = new SimulationEvent[Capacity];

        public int Count { get; private set; }

        public ref readonly SimulationEvent this[int index] => ref _events[index];

        public void Clear() => Count = 0;

        public void Add(in SimulationEvent simulationEvent)
        {
            if (Count < Capacity)
                _events[Count++] = simulationEvent;
        }
    }
}
