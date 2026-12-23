using System;
using Bubba.Online;
using Xunit;

public class ProtocolTests
{
    [Fact]
    public void InputsSurvivePacking()
    {
        uint[] patterns = { 0u, NetInput.AllButtons, 0x15555u, 0x0AAAAu };
        foreach (sbyte move in new sbyte[] { -1, 0, 1 })
            foreach (sbyte special in new sbyte[] { -1, 0, 1 })
            {
                foreach (uint b in patterns) Check(move, b, special);
                for (int bit = 0; bit < NetInput.ButtonCount; bit++) Check(move, 1u << bit, special);
            }
    }

    private static void Check(sbyte move, uint buttons, sbyte special)
    {
        var a = new NetInput { move = move, buttons = buttons, special = special };
        var b = NetInput.Unpack(a.Pack());
        Assert.Equal(move, b.move);
        Assert.Equal(buttons, b.buttons);
        Assert.Equal(special, b.special);
    }

    [Fact]
    public void NoneIsNoButtonsAndNoSpecial()
    {
        Assert.Equal(0, NetInput.None.move);
        Assert.Equal(0u, NetInput.None.buttons);
        Assert.Equal(-1, NetInput.None.special);
        Assert.Equal(17, NetInput.ButtonCount);
    }

    [Fact]
    public void HelloRoundTrips()
    {
        var m = OnlineProtocol.WriteHello(1, "build-9f", 4321);
        Assert.Equal(MsgType.Hello, OnlineProtocol.TypeOf(m));
        Assert.True(OnlineProtocol.TryReadHello(m, out var protocol, out var build, out var clock));
        Assert.Equal(1, protocol); Assert.Equal("build-9f", build); Assert.Equal(4321, clock);
    }

    [Fact]
    public void PickRoundTrips()
    {
        var m = OnlineProtocol.WritePick("megaton", "rocket_fist", "", true, 58);
        Assert.True(OnlineProtocol.TryReadPick(m, out var fighter, out var s0, out var s1, out var ready, out var fps));
        Assert.Equal("megaton", fighter); Assert.Equal("rocket_fist", s0); Assert.Equal("", s1); Assert.True(ready); Assert.Equal(58, fps);
        m[m.Length - 2] = 2; // the ready flag is 0 or 1
        Assert.False(OnlineProtocol.TryReadPick(m, out _, out _, out _, out _, out _));
    }

    [Fact]
    public void StartRoundTrips()
    {
        var s = new StartInfo
        {
            seed = -123456, tickMicros = 16667, delayTicks = 4, arena = 7,
            hostFighter = "gorilla", guestFighter = "icequeen",
            hostSpecial0 = "a", hostSpecial1 = "b", guestSpecial0 = "c", guestSpecial1 = "",
            clockBase = 2048,
        };
        Assert.True(OnlineProtocol.TryReadStart(OnlineProtocol.WriteStart(s), out var r));
        Assert.Equal(s.seed, r.seed); Assert.Equal(s.tickMicros, r.tickMicros); Assert.Equal(s.delayTicks, r.delayTicks);
        Assert.Equal(s.arena, r.arena); Assert.Equal(s.hostFighter, r.hostFighter); Assert.Equal(s.guestFighter, r.guestFighter);
        Assert.Equal(s.hostSpecial0, r.hostSpecial0); Assert.Equal(s.hostSpecial1, r.hostSpecial1);
        Assert.Equal(s.guestSpecial0, r.guestSpecial0); Assert.Equal(s.guestSpecial1, r.guestSpecial1);
        Assert.Equal(s.clockBase, r.clockBase);
    }

    [Fact]
    public void InputMessageRoundTrips()
    {
        var inputs = new[] { new NetInput { move = 1, buttons = 5, special = -1 }, new NetInput { move = -1, buttons = 0, special = 1 } };
        var m = OnlineProtocol.WriteInput(41, inputs, 2);
        Assert.True(OnlineProtocol.TryReadInput(m, out int first, out var got));
        Assert.Equal(41, first);
        Assert.Equal(2, got.Length);
        Assert.Equal(inputs[1].Pack(), got[1].Pack());
    }

    [Fact]
    public void InputMessageTakesOneToEight()
    {
        var nine = new NetInput[9];
        Assert.Throws<ArgumentException>(() => OnlineProtocol.WriteInput(0, nine, 9));
        Assert.Throws<ArgumentException>(() => OnlineProtocol.WriteInput(0, nine, 0));
        var bad = OnlineProtocol.WriteInput(0, nine, 8);
        bad[5] = 9; // the count byte
        Assert.False(OnlineProtocol.TryReadInput(bad, out _, out _));
    }

    [Fact]
    public void SmallMessagesRoundTrip()
    {
        Assert.True(OnlineProtocol.TryReadHash(OnlineProtocol.WriteHash(900, 0xDEADBEEF), out int tick, out uint hash));
        Assert.Equal(900, tick); Assert.Equal(0xDEADBEEF, hash);
        Assert.True(OnlineProtocol.TryReadPing(OnlineProtocol.WritePing(MsgType.Ping, 77), MsgType.Ping, out int id));
        Assert.Equal(77, id);
        Assert.False(OnlineProtocol.TryReadPing(OnlineProtocol.WritePing(MsgType.Pong, 77), MsgType.Ping, out _));
        Assert.True(OnlineProtocol.TryReadResync(OnlineProtocol.WriteResync(2, 1, 0), out byte round, out byte hw, out byte gw));
        Assert.Equal(2, round); Assert.Equal(1, hw); Assert.Equal(0, gw);
        Assert.Equal(MsgType.Rematch, OnlineProtocol.TypeOf(OnlineProtocol.WriteEmpty(MsgType.Rematch)));
        Assert.Equal(MsgType.Leave, OnlineProtocol.TypeOf(OnlineProtocol.WriteEmpty(MsgType.Leave)));
    }

    [Fact]
    public void BrokenMessagesAreRefused()
    {
        Assert.Equal((MsgType)0, OnlineProtocol.TypeOf(null));
        Assert.Equal((MsgType)0, OnlineProtocol.TypeOf(new byte[0]));
        var hello = OnlineProtocol.WriteHello(1, "b", 60);
        var cut = new byte[hello.Length - 1]; Array.Copy(hello, cut, cut.Length);
        var longer = new byte[hello.Length + 1]; Array.Copy(hello, longer, hello.Length);
        Assert.False(OnlineProtocol.TryReadHello(cut, out _, out _, out _));
        Assert.False(OnlineProtocol.TryReadHello(longer, out _, out _, out _));
        Assert.False(OnlineProtocol.TryReadHello(OnlineProtocol.WriteHash(1, 2), out _, out _, out _));
        Assert.False(OnlineProtocol.TryReadHash(new byte[] { (byte)MsgType.Hash, 1, 2 }, out _, out _));
        Assert.False(OnlineProtocol.TryReadStart(new byte[] { (byte)MsgType.Start, 200 }, out _));
        // a string that says it's longer than the message
        Assert.False(OnlineProtocol.TryReadHello(new byte[] { (byte)MsgType.Hello, 1, 0, 30, (byte)'x', 60, 0, 0, 0 }, out _, out _, out _));
    }

    [Fact]
    public void LongNamesAreRefusedWhenWriting()
    {
        Assert.Throws<ArgumentException>(() => OnlineProtocol.WriteHello(1, new string('x', 33), 60));
        Assert.Throws<ArgumentException>(() => OnlineProtocol.WritePick(new string('x', 33), "", "", false, 60));
        Assert.Throws<ArgumentException>(() => OnlineProtocol.WritePick("a", new string('x', 49), "", false, 60));
    }
}
