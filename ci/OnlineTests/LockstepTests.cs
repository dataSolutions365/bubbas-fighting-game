using System;
using System.Collections.Generic;
using Bubba.Online;
using Xunit;

public class LockstepTests
{
    /// Two sessions and the wire between them, which the test holds, drops, doubles and shuffles.
    private class Pair
    {
        public readonly LockstepSession host, guest;
        public readonly List<byte[]> toGuest = new List<byte[]>(), toHost = new List<byte[]>();
        public readonly List<(uint h, uint g)> hostPlayed = new List<(uint, uint)>(), guestPlayed = new List<(uint, uint)>();
        public double now;

        public Pair(int delay = 3)
        {
            host = new LockstepSession(true, delay, m => toGuest.Add(m));
            guest = new LockstepSession(false, delay, m => toHost.Add(m));
        }

        public void Deliver()
        {
            foreach (var m in toGuest) guest.Receive(m, now);
            foreach (var m in toHost) host.Receive(m, now);
            toGuest.Clear(); toHost.Clear();
        }

        /// One frame on one device: play a tick if it can, then queue what the player is pressing.
        public bool Step(LockstepSession s, uint buttons, Func<int, uint> hashOf = null)
        {
            if (!s.CanAdvance) return false;
            s.Advance(out var h, out var g);
            (s == host ? hostPlayed : guestPlayed).Add((h.Pack(), g.Pack()));
            s.ReportHash(hashOf != null ? hashOf(s.Tick) : (uint)(s.Tick * 31 + 7));
            s.QueueLocal(new NetInput { buttons = buttons, special = -1 });
            return true;
        }
    }

    [Fact]
    public void BothPlayTheSameInputsOnTheSameTicks()
    {
        var p = new Pair(delay: 3);
        for (int i = 0; i < 200; i++)
        {
            Assert.True(p.Step(p.host, (uint)(i % 7)));
            Assert.True(p.Step(p.guest, (uint)(i % 5) << 3));
            p.Deliver();
        }
        Assert.Equal(199, p.host.Tick);
        Assert.Equal(p.hostPlayed, p.guestPlayed);
        // The first `delay` ticks have nobody's buttons; a press made on tick t plays on tick t + delay.
        for (int t = 0; t < 3; t++) Assert.Equal((NetInput.None.Pack(), NetInput.None.Pack()), p.hostPlayed[t]);
        Assert.Equal(new NetInput { buttons = 0, special = -1 }.Pack(), p.hostPlayed[3].h);
        Assert.Equal(new NetInput { buttons = 4u % 7u, special = -1 }.Pack(), p.hostPlayed[7].h);
        Assert.Equal(new NetInput { buttons = (4u % 5u) << 3, special = -1 }.Pack(), p.hostPlayed[7].g);
        Assert.False(p.host.Desynced);
        Assert.False(p.guest.Desynced);
    }

    [Fact]
    public void WaitsWhenTheOtherPlayersButtonsHaventArrived()
    {
        var p = new Pair(delay: 2);
        // Nothing is delivered: each side can play only the opening ticks that need nobody's buttons.
        int hostSteps = 0;
        for (int i = 0; i < 10; i++) if (p.Step(p.host, 1)) hostSteps++;
        Assert.Equal(2, hostSteps);
        Assert.False(p.host.CanAdvance);
        Assert.Throws<InvalidOperationException>(() => p.host.Advance(out _, out _));
        // The guest catches up and its messages arrive: the host carries on.
        for (int i = 0; i < 5; i++) p.Step(p.guest, 2);
        p.Deliver();
        Assert.True(p.host.CanAdvance);
    }

    [Fact]
    public void ALostMessageIsCoveredByTheNextOne()
    {
        var p = new Pair(delay: 3);
        for (int i = 0; i < 60; i++)
        {
            p.Step(p.host, (uint)i & 0xFF);
            p.Step(p.guest, (uint)(i * 3) & 0xFF);
            if (i % 4 == 1) { p.toGuest.Clear(); p.toHost.Clear(); } // lost on the way
            else p.Deliver();
        }
        for (int i = 0; i < 10; i++) { p.Step(p.host, 0); p.Step(p.guest, 0); p.Deliver(); }
        Assert.True(p.host.Tick > 50);
        int n = Math.Min(p.hostPlayed.Count, p.guestPlayed.Count);
        Assert.Equal(p.hostPlayed.GetRange(0, n), p.guestPlayed.GetRange(0, n));
    }

    [Fact]
    public void DoubledShuffledAndOldMessagesChangeNothing()
    {
        var p = new Pair(delay: 3);
        var old = new List<byte[]>();
        var rng = new Random(5);
        for (int i = 0; i < 120; i++)
        {
            p.Step(p.host, (uint)rng.Next(1 << 17));
            p.Step(p.guest, (uint)rng.Next(1 << 17));
            old.AddRange(p.toGuest); old.AddRange(p.toHost);
            p.toGuest.Reverse(); p.toHost.Reverse();
            p.toGuest.AddRange(p.toGuest.ToArray()); p.toHost.AddRange(p.toHost.ToArray());
            p.Deliver();
            if (i % 10 == 9) foreach (var m in old) { p.host.Receive(m, 0); p.guest.Receive(m, 0); } // everything again, to both
        }
        int n = Math.Min(p.hostPlayed.Count, p.guestPlayed.Count);
        Assert.True(n > 100);
        Assert.Equal(p.hostPlayed.GetRange(0, n), p.guestPlayed.GetRange(0, n));
        Assert.False(p.host.Desynced);
    }

    [Fact]
    public void RubbishIsIgnored()
    {
        var p = new Pair();
        p.host.Receive(null, 0);
        p.host.Receive(new byte[0], 0);
        p.host.Receive(new byte[] { 4, 1, 2 }, 0);
        p.host.Receive(new byte[] { 99, 1, 2, 3, 4, 5, 6, 7, 8 }, 0);
        p.host.Receive(OnlineProtocol.WriteInput(1_000_000, new[] { NetInput.None }, 1), 0); // far in the future: not kept
        Assert.Equal(0, p.host.Buffered);
        Assert.Equal(-1, p.host.Tick);
    }

    [Fact]
    public void QueueLocalIsOncePerTick()
    {
        var p = new Pair();
        p.host.Advance(out _, out _);
        p.host.QueueLocal(NetInput.None);
        Assert.Throws<InvalidOperationException>(() => p.host.QueueLocal(NetInput.None));
    }

    [Fact]
    public void ADifferentHashIsNoticedOnBothSides()
    {
        var p = new Pair(delay: 2);
        for (int i = 0; i < 100; i++)
        {
            p.Step(p.host, 0, t => (uint)t);
            p.Step(p.guest, 0, t => t >= 60 ? (uint)t + 1u : (uint)t); // the guest's fight went another way from tick 60
            p.Deliver();
        }
        Assert.True(p.host.Desynced);
        Assert.True(p.guest.Desynced);
        Assert.Equal(60, p.host.DesyncTick);
        Assert.Equal(60, p.guest.DesyncTick);
    }

    [Fact]
    public void AHashThatArrivesEarlyIsCheckedWhenWeGetThere()
    {
        var p = new Pair(delay: 2);
        p.guest.Receive(OnlineProtocol.WriteHash(0, 1234u), 0);
        Assert.False(p.guest.Desynced);
        p.guest.Advance(out _, out _);
        p.guest.ReportHash(999u);
        Assert.True(p.guest.Desynced);
        Assert.Equal(0, p.guest.DesyncTick);
    }

    [Fact]
    public void KnowsHowLongSinceTheOtherPlayerWasHeard()
    {
        var p = new Pair();
        p.host.Start(10.0);
        Assert.Equal(2.5, p.host.SecondsSincePeer(12.5), 6);
        p.Step(p.guest, 0);
        p.now = 13.0;
        p.Deliver();
        Assert.Equal(0.5, p.host.SecondsSincePeer(13.5), 6);
    }

    [Fact]
    public void DelayIsKeptSensible()
    {
        Assert.Throws<ArgumentException>(() => new LockstepSession(true, 0, _ => { }));
        Assert.Throws<ArgumentException>(() => new LockstepSession(true, 61, _ => { }));
    }

    [Theory]
    [InlineData(80, 16667, 5)]    // half the ping + 20 ms of slack = 60 ms = 4 ticks, and one spare
    [InlineData(0, 16667, 3)]
    [InlineData(80, 33333, 3)]
    [InlineData(0, 33333, 2)]
    [InlineData(2000, 16667, 24)] // never more than 0.4 s
    [InlineData(2000, 33333, 12)]
    public void DelayComesFromThePing(int pingMs, int tickMicros, int expected)
    {
        Assert.Equal(expected, LockstepSession.DelayFor(pingMs, tickMicros));
    }

    [Theory]
    [InlineData(300, 16667, 70, 15)] // a relay that hands messages on in batches: 150 + 70 ms = 14 ticks, and one spare
    [InlineData(300, 33333, 70, 8)]
    [InlineData(80, 16667, 20, 5)]
    public void ARelayThatBatchesGetsMoreSlack(int pingMs, int tickMicros, int slackMs, int expected)
    {
        Assert.Equal(expected, LockstepSession.DelayFor(pingMs, tickMicros, slackMs));
    }
}
