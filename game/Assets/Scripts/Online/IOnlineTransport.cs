using System;

namespace Bubba.Online
{
    /// Carries small messages between the two players of one room. Nothing else:
    /// no names, no chat, no list of rooms to browse. The fight itself never touches the network directly.
    public interface IOnlineTransport
    {
        /// Opens a new room with this name and waits there for the other player.
        void Host(string sessionName);
        /// Joins the room with this name, if somebody opened it and it has a free place.
        void Join(string sessionName);
        /// Finds another player who is also looking in this pool, or waits for one: whoever comes first
        /// opens a room, the next one lands in it. Rooms opened with Host() are never found this way.
        void Match(string pool);
        void Leave();
        /// To the other player: arrives whole, once, and in the order sent.
        void Send(byte[] message);
        /// Once per frame, before the fight runs: hands out whatever arrived.
        void Poll();

        /// In the room (alone or not).
        bool Connected { get; }
        bool HasPeer { get; }
        /// True on exactly one of the two devices: the one that was in the room first. Settled by the
        /// time PeerJoined is heard.
        bool Opener { get; }

        event Action PeerJoined;
        event Action PeerLeft;
        event Action<byte[]> Received;
        /// "notfound" (no room with that code), "full", or "offline" (anything else).
        event Action<string> Failed;
    }

    public static class OnlineTransports
    {
        /// Set by the relay's own script when it's part of this build (see FusionTransport.cs).
        public static Func<IOnlineTransport> Factory;
        /// How unevenly this relay's messages arrive, in ms (see LockstepSession.DelayFor). The transport sets it.
        public static int SlackMs = 20;

        /// Null when this build can't play online: the ONLINE button isn't drawn then.
        public static IOnlineTransport Create() => Factory?.Invoke();
        public static bool Available => Factory != null;
    }
}
