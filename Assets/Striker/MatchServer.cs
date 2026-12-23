using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

namespace Striker
{
    public sealed class MatchServer : System.IDisposable
    {
        readonly NetworkManager net;
        readonly NetworkConnection[] seats = new NetworkConnection[2];
        readonly InputStream[] streams = { new InputStream(), new InputStream() };
        readonly Contest game;
        uint round;
        bool dirty;
        readonly bool trace;

        public MatchServer(NetworkManager net, MatchRules rules, ushort port, bool trace)
        {
            this.net = net;
            this.trace = trace;
            game = new Contest(rules);
            var server = net.ServerManager;
            server.SetFrameRate(120);
            server.SetRemoteClientTimeout(RemoteTimeoutType.Development,6);
            net.TransportManager.Transport.SetTimeout(6,true);
            server.OnAuthenticationResult += Admit;
            server.OnRemoteConnectionState += ConnectionChanged;
            server.OnServerConnectionState += Listening;
            server.RegisterBroadcast<PlayInput>(Input);
            server.RegisterBroadcast<ReplayVote>(Vote);
            net.TimeManager.OnTick += Tick;
            Debug.Log($"Striker server starting on UDP {port} at {MatchRules.Hz} Hz");
            if (!server.StartConnection(port)) Debug.LogError("Server could not start");
        }

        public void Dispose()
        {
            var server = net.ServerManager;
            server.OnAuthenticationResult -= Admit;
            server.OnRemoteConnectionState -= ConnectionChanged;
            server.OnServerConnectionState -= Listening;
            server.UnregisterBroadcast<PlayInput>(Input);
            server.UnregisterBroadcast<ReplayVote>(Vote);
            net.TimeManager.OnTick -= Tick;
        }

        void Listening(ServerConnectionStateArgs e) => Debug.Log($"Server transport {e.ConnectionState}");

        int Seat(NetworkConnection conn) => seats[0] == conn ? 0 : seats[1] == conn ? 1 : -1;

        void Admit(NetworkConnection conn, bool authenticated)
        {
            if (!authenticated || Seat(conn) >= 0) return;
            int index = seats[0] == null ? 0 : seats[1] == null ? 1 : -1;
            if (index < 0) { conn.Disconnect(false); return; }
            seats[index] = conn;
            Debug.Log($"Admitted client {conn.ClientId} on side {index}");
            game.Reset(seats[1-index] != null);
            dirty = true;
        }

        void ConnectionChanged(NetworkConnection conn, RemoteConnectionStateArgs e)
        {
            if (e.ConnectionState != RemoteConnectionState.Stopped) return;
            int index = Seat(conn);
            if (index < 0) return;
            seats[index] = null;
            Debug.Log($"Vacated side {index}");
            game.Reset(false);
            dirty = true;
        }

        void Input(NetworkConnection conn, PlayInput input, Channel channel)
        {
            int side = Seat(conn);
            if (side >= 0 && game.State.Phase == Phase.Live && input.Round == game.State.Round)
                streams[side].Receive(input);
        }

        void Vote(NetworkConnection conn, ReplayVote vote, Channel channel)
        {
            int side = Seat(conn);
            if (side < 0 || vote.Round != game.State.Round || game.State.Phase != Phase.Final) return;
            game.Vote(side);
            dirty = true;
        }

        void Tick()
        {
            if (!net.ServerManager.Started || (seats[0] == null && seats[1] == null)) return;
            Phase before = game.State.Phase;
            game.Tick(streams[0].Consume(), streams[1].Consume());
            MatchState state = game.State;
            if (round != state.Round)
            {
                round = state.Round;
                streams[0].Clear();
                streams[1].Clear();
            }
            bool change = dirty || state.Phase != before;
            dirty = false;
            if (change || (trace && state.Tick % 300 == 0)) Diagnostics.Report("Server",state);
            if (!change && state.Tick % (state.Phase == Phase.Live ? 2 : 6) != 0) return;
            for (byte i = 0; i < 2; i++)
            {
                if (seats[i] == null) continue;
                var snapshot = new Snapshot { State = state, Side = i, Ack = streams[i].Ack };
                net.ServerManager.Broadcast(seats[i],snapshot,true,change ? Channel.Reliable : Channel.Unreliable);
            }
        }
    }
}
