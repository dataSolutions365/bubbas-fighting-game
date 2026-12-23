using System;
using System.Collections.Generic;

namespace Bubba.Online
{
    /// Keeps two devices playing the same fight. Each device runs the whole fight itself; all that
    /// crosses the wire is each player's buttons. A press is scheduled `delay` ticks ahead, and a
    /// tick is played only once both players' buttons for it are here, so both devices feed the
    /// very same buttons into the very same tick. If the other player's buttons are late, we wait.
    ///
    /// Each frame: if CanAdvance, Advance() and play that tick, ReportHash(), then QueueLocal()
    /// with what the player is pressing now.
    public sealed class LockstepSession
    {
        public const int MinDelay = 1, MaxDelay = 60;
        /// Every this many ticks the two devices compare a checksum of the fight.
        public const int HashEvery = 30;
        private const int History = OnlineProtocol.MaxInputs;
        private const int FarAhead = 600;

        private readonly bool isHost;
        private readonly int delay;
        private readonly Action<byte[]> send;
        private readonly Dictionary<int, NetInput> local = new Dictionary<int, NetInput>();
        private readonly Dictionary<int, NetInput> remote = new Dictionary<int, NetInput>();
        private readonly Dictionary<int, uint> ourHashes = new Dictionary<int, uint>();
        private readonly Dictionary<int, uint> peerHashes = new Dictionary<int, uint>();
        private readonly NetInput[] sendBuffer = new NetInput[History];
        private int queuedThrough; // last tick our own buttons are scheduled for
        private double lastHeard;

        public LockstepSession(bool isHost, int delayTicks, Action<byte[]> send)
        {
            if (delayTicks < MinDelay || delayTicks > MaxDelay) throw new ArgumentException($"delay must be {MinDelay} to {MaxDelay} ticks");
            this.isHost = isHost;
            delay = delayTicks;
            this.send = send ?? throw new ArgumentNullException(nameof(send));
            queuedThrough = delay - 1; // the opening ticks play with nobody's buttons
            DesyncTick = -1;
        }

        /// The last tick played, -1 before the first.
        public int Tick { get; private set; } = -1;
        public bool Desynced { get; private set; }
        /// The first tick whose checksums differed, or -1.
        public int DesyncTick { get; private set; }
        /// How many of the other player's ticks are waiting to be played.
        public int Buffered => remote.Count;

        /// Half the round trip plus the slack, in ticks, and one spare: at least 2 ticks, at most 0.4 s.
        /// The slack covers the wobble in arrival times: 20 ms on a direct route, more through a relay
        /// that hands messages on in batches. Too little and the fight runs in slow motion, waiting.
        public static int DelayFor(int pingMs, int tickMicros, int slackMs = 20)
        {
            double ticks = Math.Ceiling((pingMs / 2.0 + slackMs) * 1000.0 / tickMicros) + 1;
            int most = Math.Max(2, (int)Math.Round(400000.0 / tickMicros));
            return (int)Math.Max(2, Math.Min(most, ticks));
        }

        public void Start(double now) => lastHeard = now;
        public double SecondsSincePeer(double now) => now - lastHeard;

        private bool Has(Dictionary<int, NetInput> from, int tick) => tick < delay || from.ContainsKey(tick);
        private NetInput Get(Dictionary<int, NetInput> from, int tick) => tick < delay ? NetInput.None : from[tick];

        /// Both players' buttons for the next tick are here.
        public bool CanAdvance => Has(local, Tick + 1) && Has(remote, Tick + 1);

        /// Plays the next tick: these are the buttons to feed the fight, the same on both devices.
        public void Advance(out NetInput host, out NetInput guest)
        {
            if (!CanAdvance) throw new InvalidOperationException("the next tick's buttons aren't all here yet");
            int t = ++Tick;
            var mine = Get(local, t);
            var theirs = Get(remote, t);
            host = isHost ? mine : theirs;
            guest = isHost ? theirs : mine;
            remote.Remove(t);
            local.Remove(t - History); // older ones may still be re-sent
        }

        /// What the player is pressing now, once after each tick played. It plays `delay` ticks later.
        public void QueueLocal(NetInput input)
        {
            int t = Tick + delay;
            if (t <= queuedThrough) throw new InvalidOperationException("QueueLocal is once per tick played");
            queuedThrough = t;
            local[t] = input;
            // Send it with the few before it, so one lost or late message holds nothing up.
            int first = Math.Max(delay, t - History + 1), count = 0;
            for (int i = first; i <= t; i++) if (local.TryGetValue(i, out var x)) sendBuffer[count++] = x; else { first = i + 1; count = 0; }
            send(OnlineProtocol.WriteInput(first, sendBuffer, count));
        }

        /// A checksum of the fight after the tick just played. Every HashEvery-th one is compared with the other device's.
        public void ReportHash(uint hash)
        {
            if (Tick < 0 || Tick % HashEvery != 0) return;
            ourHashes[Tick] = hash;
            send(OnlineProtocol.WriteHash(Tick, hash));
            Compare(Tick);
        }

        public void Receive(byte[] message, double now)
        {
            switch (OnlineProtocol.TypeOf(message))
            {
                case MsgType.Input:
                    if (!OnlineProtocol.TryReadInput(message, out int first, out var inputs)) return;
                    lastHeard = now;
                    for (int i = 0; i < inputs.Length; i++)
                    {
                        int t = first + i;
                        // Already played, already here, or nonsense: the first copy of a tick is the only one that counts.
                        if (t <= Tick || t < delay || t > Tick + FarAhead || remote.ContainsKey(t)) continue;
                        remote[t] = inputs[i];
                    }
                    break;
                case MsgType.Hash:
                    if (!OnlineProtocol.TryReadHash(message, out int tick, out uint hash)) return;
                    lastHeard = now;
                    if (tick < 0 || tick > Tick + FarAhead || peerHashes.ContainsKey(tick)) return;
                    peerHashes[tick] = hash;
                    Compare(tick);
                    break;
            }
        }

        private void Compare(int tick)
        {
            if (!ourHashes.TryGetValue(tick, out uint ours) || !peerHashes.TryGetValue(tick, out uint theirs)) return;
            ourHashes.Remove(tick);
            peerHashes.Remove(tick);
            if (ours == theirs || (Desynced && DesyncTick <= tick)) return;
            Desynced = true;
            DesyncTick = tick;
        }
    }
}
