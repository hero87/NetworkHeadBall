using FishNet.Broadcast;

namespace HeadBall.Networking
{
    public enum ServerNoticeType : byte
    {
        /// <summary>The client got a slot. Carries the server's settings hash for a compatibility check.</summary>
        Welcome = 0,
        /// <summary>Both slots are taken; the connection is closed right after this message.</summary>
        ServerFull = 1
    }

    /// <summary>Rare, reliable server -> client message for everything that is not gameplay state.</summary>
    public struct ServerNotice : IBroadcast
    {
        public ServerNoticeType Type;
        public uint SettingsHash;
    }
}
