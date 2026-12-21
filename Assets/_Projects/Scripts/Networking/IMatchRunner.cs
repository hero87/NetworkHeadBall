using HeadBall.Simulation;

namespace HeadBall.Networking
{
    /// <summary>
    /// The side-specific owner of the simulation. <see cref="NetworkPlayer"/> forwards FishNet's prediction
    /// callbacks to it and does not care whether it runs on the server or on a client.
    /// </summary>
    public interface IMatchRunner
    {
        /// <summary>Provides the input <paramref name="side"/> uses in the next simulated tick.</summary>
        void ApplyInput(TeamSide side, PlayerButtons buttons);

        /// <summary>Client only: replaces the predicted world with the server's.</summary>
        void ApplyAuthoritativeState(in WorldState state);

        /// <summary>Server only: the state to send to clients.</summary>
        WorldState AuthoritativeState { get; }

        void AddPlayer(NetworkPlayer player);
        void RemovePlayer(NetworkPlayer player);
    }
}
