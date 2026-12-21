using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using HeadBall.Simulation;

namespace HeadBall.Networking
{
    /// <summary>
    /// Network representation of one participant and the only bridge between FishNet prediction and the simulation.
    /// It has no transform, no physics and no visuals: those would compete with the simulation for authority.
    ///
    /// Replicate: owner -> server, the input of one tick.
    /// Reconcile: server -> owner, the complete world after that tick.
    /// </summary>
    public sealed class NetworkPlayer : NetworkBehaviour
    {
        private readonly SyncVar<TeamSide> _side = new SyncVar<TeamSide>();
        private IMatchRunner _runner;

        public TeamSide Side => _side.Value;

        /// <summary>Server only. Must be called before the object is spawned.</summary>
        public void AssignSide(TeamSide side) => _side.Value = side;

        public override void OnStartNetwork()
        {
            _runner = FindRunner();
            _runner?.AddPlayer(this);
        }

        public override void OnStopNetwork()
        {
            _runner?.RemovePlayer(this);
            _runner = null;
        }

        /// <summary>Owner: simulates and sends <paramref name="buttons"/>. Server: consumes the next buffered input.</summary>
        public void SimulateInput(PlayerButtons buttons)
            => ReplicateInput(IsOwner ? new PlayerInputData(buttons | PlayerButtons.Valid) : default);

        public override void CreateReconcile()
        {
            if (_runner != null)
                ReconcileWorld(new WorldReconcileData(_runner.AuthoritativeState));
        }

        [Replicate]
        private void ReplicateInput(PlayerInputData data, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            // An input without the valid bit means "nothing arrived for this tick"; the runner decides how to bridge it.
            _runner?.ApplyInput(Side, data.Buttons);
        }

        [Reconcile]
        private void ReconcileWorld(WorldReconcileData data, Channel channel = Channel.Unreliable)
        {
            _runner?.ApplyAuthoritativeState(data.State);
        }

        private IMatchRunner FindRunner()
        {
            if (IsServerInitialized && NetworkManager.TryGetInstance(out Server.ServerMatchRunner server)) return server;
            return NetworkManager.TryGetInstance(out Client.ClientMatchRunner client) ? client : null;
        }
    }
}
