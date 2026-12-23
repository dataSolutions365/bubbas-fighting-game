using System;
using System.Text;

namespace Bubba.Online
{
    public enum MsgType : byte { Hello = 1, Pick = 2, Start = 3, Input = 4, Hash = 5, Ping = 6, Pong = 7, Rematch = 8, Leave = 9, Resync = 10 }

    /// Everything both devices must agree on before the first tick of a fight.
    public struct StartInfo
    {
        public int seed;
        /// Length of one tick, in millionths of a second.
        public int tickMicros;
        /// How many ticks ahead a button press is scheduled.
        public byte delayTicks;
        public byte arena;
        public string hostFighter, guestFighter;
        public string hostSpecial0, hostSpecial1, guestSpecial0, guestSpecial1;
        /// Where the fight clock starts, in whole seconds (later than either device's own clock).
        public int clockBase;
    }

    /// The messages two devices send each other, as bytes. Every TryRead refuses anything
    /// that isn't exactly one well-formed message of its type.
    public static class OnlineProtocol
    {
        /// Bump on any change to what's sent.
        public const int Version = 1;
        public const int MaxName = 32, MaxSpecial = 48, MaxInputs = 8;

        public static MsgType TypeOf(byte[] m) => m == null || m.Length == 0 ? 0 : (MsgType)m[0];

        /// clockSeconds: this device's fight clock right now, so the host can start the shared clock past both.
        public static byte[] WriteHello(int protocol, string build, int clockSeconds)
        {
            var w = new Writer(MsgType.Hello);
            w.U16((ushort)protocol); w.Str(build, MaxName); w.I32(clockSeconds);
            return w.Done();
        }

        public static bool TryReadHello(byte[] m, out int protocol, out string build, out int clockSeconds)
        {
            var r = new Reader(m, MsgType.Hello);
            protocol = r.U16(); build = r.Str(MaxName); clockSeconds = r.I32();
            return r.Ok();
        }

        /// fps: how many frames a second this device is managing in the lobby (decides the fight's tick rate).
        public static byte[] WritePick(string fighter, string special0, string special1, bool ready, byte fps)
        {
            var w = new Writer(MsgType.Pick);
            w.Str(fighter, MaxName); w.Str(special0, MaxSpecial); w.Str(special1, MaxSpecial); w.U8((byte)(ready ? 1 : 0)); w.U8(fps);
            return w.Done();
        }

        public static bool TryReadPick(byte[] m, out string fighter, out string special0, out string special1, out bool ready, out byte fps)
        {
            var r = new Reader(m, MsgType.Pick);
            fighter = r.Str(MaxName); special0 = r.Str(MaxSpecial); special1 = r.Str(MaxSpecial);
            byte flag = r.U8();
            fps = r.U8();
            ready = flag == 1;
            return r.Ok() && flag <= 1;
        }

        public static byte[] WriteStart(StartInfo s)
        {
            var w = new Writer(MsgType.Start);
            w.I32(s.seed); w.I32(s.tickMicros); w.U8(s.delayTicks); w.U8(s.arena);
            w.Str(s.hostFighter, MaxName); w.Str(s.guestFighter, MaxName);
            w.Str(s.hostSpecial0, MaxSpecial); w.Str(s.hostSpecial1, MaxSpecial);
            w.Str(s.guestSpecial0, MaxSpecial); w.Str(s.guestSpecial1, MaxSpecial);
            w.I32(s.clockBase);
            return w.Done();
        }

        public static bool TryReadStart(byte[] m, out StartInfo s)
        {
            var r = new Reader(m, MsgType.Start);
            s = new StartInfo();
            s.seed = r.I32(); s.tickMicros = r.I32(); s.delayTicks = r.U8(); s.arena = r.U8();
            s.hostFighter = r.Str(MaxName); s.guestFighter = r.Str(MaxName);
            s.hostSpecial0 = r.Str(MaxSpecial); s.hostSpecial1 = r.Str(MaxSpecial);
            s.guestSpecial0 = r.Str(MaxSpecial); s.guestSpecial1 = r.Str(MaxSpecial);
            s.clockBase = r.I32();
            return r.Ok();
        }

        /// inputs[0..count) are for ticks firstTick, firstTick+1, ...
        public static byte[] WriteInput(int firstTick, NetInput[] inputs, int count)
        {
            if (inputs == null || count < 1 || count > MaxInputs || count > inputs.Length) throw new ArgumentException("1 to 8 inputs per message");
            var w = new Writer(MsgType.Input);
            w.I32(firstTick); w.U8((byte)count);
            for (int i = 0; i < count; i++) w.U32(inputs[i].Pack());
            return w.Done();
        }

        public static bool TryReadInput(byte[] m, out int firstTick, out NetInput[] inputs)
        {
            var r = new Reader(m, MsgType.Input);
            firstTick = r.I32();
            int count = r.U8();
            inputs = null;
            if (count < 1 || count > MaxInputs) return false;
            var got = new NetInput[count];
            for (int i = 0; i < count; i++) got[i] = NetInput.Unpack(r.U32());
            if (!r.Ok()) return false;
            inputs = got;
            return true;
        }

        public static byte[] WriteHash(int tick, uint hash)
        {
            var w = new Writer(MsgType.Hash);
            w.I32(tick); w.U32(hash);
            return w.Done();
        }

        public static bool TryReadHash(byte[] m, out int tick, out uint hash)
        {
            var r = new Reader(m, MsgType.Hash);
            tick = r.I32(); hash = r.U32();
            return r.Ok();
        }

        /// Ping and Pong carry the same number, so the sender can time the round trip.
        public static byte[] WritePing(MsgType type, int id)
        {
            var w = new Writer(type);
            w.I32(id);
            return w.Done();
        }

        public static bool TryReadPing(byte[] m, MsgType type, out int id)
        {
            var r = new Reader(m, type);
            id = r.I32();
            return r.Ok();
        }

        /// The host's word on the score, sent when the two devices stopped agreeing: the round starts over.
        public static byte[] WriteResync(byte round, byte hostWins, byte guestWins)
        {
            var w = new Writer(MsgType.Resync);
            w.U8(round); w.U8(hostWins); w.U8(guestWins);
            return w.Done();
        }

        public static bool TryReadResync(byte[] m, out byte round, out byte hostWins, out byte guestWins)
        {
            var r = new Reader(m, MsgType.Resync);
            round = r.U8(); hostWins = r.U8(); guestWins = r.U8();
            return r.Ok();
        }

        /// Rematch and Leave say everything with their type.
        public static byte[] WriteEmpty(MsgType type) => new[] { (byte)type };

        private struct Writer
        {
            private byte[] buf;
            private int n;

            public Writer(MsgType type) { buf = new byte[64]; n = 0; U8((byte)type); }

            private void Room(int more) { if (n + more > buf.Length) Array.Resize(ref buf, Math.Max(buf.Length * 2, n + more)); }
            public void U8(byte v) { Room(1); buf[n++] = v; }
            public void U16(ushort v) { U8((byte)v); U8((byte)(v >> 8)); }
            public void U32(uint v) { U16((ushort)v); U16((ushort)(v >> 16)); }
            public void I32(int v) => U32(unchecked((uint)v));

            public void Str(string s, int max)
            {
                var bytes = Encoding.UTF8.GetBytes(s ?? "");
                if (bytes.Length > max) throw new ArgumentException($"\"{s}\" is longer than {max} bytes");
                U8((byte)bytes.Length);
                Room(bytes.Length);
                Array.Copy(bytes, 0, buf, n, bytes.Length);
                n += bytes.Length;
            }

            public byte[] Done() { var m = new byte[n]; Array.Copy(buf, m, n); return m; }
        }

        /// Reads past the end, or a wrong first byte, only mark the reader bad: check Ok() last.
        private struct Reader
        {
            private readonly byte[] buf;
            private int n;
            private bool bad;

            public Reader(byte[] m, MsgType type)
            {
                buf = m ?? new byte[0];
                n = 1;
                bad = buf.Length == 0 || buf[0] != (byte)type;
            }

            public byte U8()
            {
                if (bad || n >= buf.Length) { bad = true; return 0; }
                return buf[n++];
            }
            public ushort U16() { uint lo = U8(), hi = U8(); return (ushort)(lo | (hi << 8)); }
            public uint U32() { uint lo = U16(), hi = U16(); return lo | (hi << 16); }
            public int I32() => unchecked((int)U32());

            public string Str(int max)
            {
                int len = U8();
                if (bad || len > max || n + len > buf.Length) { bad = true; return ""; }
                string s = Encoding.UTF8.GetString(buf, n, len);
                n += len;
                return s;
            }

            /// True when every read fitted and nothing is left over.
            public bool Ok() => !bad && n == buf.Length;
        }
    }
}
