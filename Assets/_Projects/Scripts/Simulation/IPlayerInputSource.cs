namespace HeadBall.Simulation
{
    /// <summary>Provides the local player's intent. Implemented by keyboard/touch input and by the test bot.</summary>
    public interface IPlayerInputSource
    {
        /// <summary>Returns the input for the next tick and clears all latched presses.</summary>
        PlayerButtons ConsumeTickInput();
    }
}
