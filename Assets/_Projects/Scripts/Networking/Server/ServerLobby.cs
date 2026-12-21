using FishNet.Connection;
using FishNet.Managing;
using FishNet.Object;
using UnityEngine;

namespace HeadBall.Networking.Server
{
    /// <summary>Admits connections, assigns them a side and spawns their player object.</summary>
    [DisallowMultipleComponent]
    public sealed class ServerLobby : MonoBehaviour
    {
        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private ServerMatchRunner _runner;
        [SerializeField] private NetworkPlayer _playerPrefab;

        private void OnEnable()
        {
            _networkManager.SceneManager.OnClientLoadedStartScenes += OnClientReady;
        }

        private void OnDisable()
        {
            if (_networkManager != null && _networkManager.SceneManager != null)
                _networkManager.SceneManager.OnClientLoadedStartScenes -= OnClientReady;
        }

        private void OnClientReady(NetworkConnection connection, bool asServer)
        {
            if (!asServer) return;

            if (!_runner.TryGetFreeSide(out Simulation.TeamSide side))
            {
                Debug.Log($"[Server] Client {connection.ClientId} rejected: match is full.");
                _networkManager.ServerManager.Broadcast(connection, new ServerNotice { Type = ServerNoticeType.ServerFull });
                connection.Disconnect(immediately: false);
                return;
            }

            _networkManager.ServerManager.Broadcast(connection, new ServerNotice
            {
                Type = ServerNoticeType.Welcome,
                SettingsHash = _runner.Settings.ComputeHash()
            });

            // FishNet despawns owned objects when their connection drops, which frees the slot again.
            NetworkPlayer player = Instantiate(_playerPrefab);
            player.AssignSide(side);
            NetworkObject networkObject = player.NetworkObject;
            _networkManager.ServerManager.Spawn(networkObject, connection);
            Debug.Log($"[Server] Client {connection.ClientId} joined as {side}.");
        }
    }
}
