using HeadBall.Simulation;

namespace HeadBall.Networking.Client
{
    /// <summary>
    /// Replays run the same ticks many times, so the same jump or kick is raised over and over. This filter lets each
    /// real occurrence through exactly once: an event is new only if nothing similar was reported around the same tick.
    /// It also lets events surface that were first discovered during a replay, such as the opponent's kick.
    /// </summary>
    internal sealed class PredictedEventFilter
    {
        /// <summary>Events older than this are not worth showing any more (a third of a second).</summary>
        private const uint MaximumAge = GameplaySettings.TickRate / 3;

        private const int Sides = 3;
        private readonly uint[] _lastTicks = new uint[(int)SimulationEventType.Count * Sides];

        public void Reset() => System.Array.Clear(_lastTicks, 0, _lastTicks.Length);

        public bool Accept(in SimulationEvent simulationEvent, uint presentTick)
        {
            if (simulationEvent.Tick + MaximumAge < presentTick) return false;

            int index = (int)simulationEvent.Type * Sides + (int)simulationEvent.Side;
            uint last = _lastTicks[index];
            if (last != 0 && simulationEvent.Tick <= last + GetWindow(simulationEvent.Type)) return false;

            _lastTicks[index] = simulationEvent.Tick;
            return true;
        }

        /// <summary>
        /// Smallest number of ticks between two genuine events of a type. Corrections may move an event by a few
        /// ticks, so the window has to be larger than that and smaller than the fastest legitimate repetition.
        /// </summary>
        private static uint GetWindow(SimulationEventType type)
        {
            switch (type)
            {
                case SimulationEventType.Jump:
                case SimulationEventType.Land:
                case SimulationEventType.KickSwing:
                case SimulationEventType.KickHit:
                    return 14;
                default:
                    return 7;
            }
        }
    }
}
