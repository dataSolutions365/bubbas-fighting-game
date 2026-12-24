using System;
using System.Collections.Generic;

namespace Bubba.Online
{
    /// Two ends joined inside one program, for checks without a network: what one sends, the other
    /// receives `delayPolls` Poll() calls later.
    public sealed class LoopbackTransport : IOnlineTransport
    {
        private readonly Queue<(int due, byte[] message)> inbox = new Queue<(int, byte[])>();
        private LoopbackTransport other;
        private int polls;
        private bool joinedSeen;
        public int delayPolls;

        public static void Pair(out LoopbackTransport a, out LoopbackTransport b, int delayPolls = 0)
        {
            a = new LoopbackTransport { delayPolls = delayPolls };
            b = new LoopbackTransport { delayPolls = delayPolls };
            a.other = b;
            b.other = a;
        }

        public bool Connected { get; private set; }
        public bool HasPeer => Connected && other != null && other.Connected;
        public bool Opener { get; private set; }

        public event Action PeerJoined;
        public event Action PeerLeft;
        public event Action<byte[]> Received;
#pragma warning disable 67 // a loopback can't fail
        public event Action<string> Failed;
#pragma warning restore 67

        public void Host(string sessionName) { Opener = true; Connected = true; }
        public void Join(string sessionName) { Opener = false; Connected = true; }
        public void Match(string pool) { Opener = other == null || !other.Connected; Connected = true; }

        public void Leave()
        {
            if (!Connected) return;
            Connected = false;
            joinedSeen = false;
            inbox.Clear();
            if (other != null && other.Connected) { other.joinedSeen = false; other.PeerLeft?.Invoke(); }
        }

        public void Send(byte[] message)
        {
            if (!HasPeer) return;
            other.inbox.Enqueue((other.polls + other.delayPolls, (byte[])message.Clone()));
        }

        public void Poll()
        {
            polls++;
            if (HasPeer && !joinedSeen) { joinedSeen = true; PeerJoined?.Invoke(); }
            while (inbox.Count > 0 && inbox.Peek().due <= polls) Received?.Invoke(inbox.Dequeue().message);
        }
    }
}
