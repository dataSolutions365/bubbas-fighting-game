using System;
using System.Text;

namespace Bubba.Online
{
    /// The private code two players share to find each other's fight.
    public static class RoomCode
    {
        /// No vowels (and no Y), so a code can never spell a word.
        public const string Alphabet = "BCDFGHJKLMNPQRSTVWXZ";
        public const int Length = 4;

        public static string New(Random rng)
        {
            var sb = new StringBuilder(Length);
            for (int i = 0; i < Length; i++) sb.Append(Alphabet[rng.Next(Alphabet.Length)]);
            return sb.ToString();
        }

        /// Tidies what somebody typed ("bc-df " is BCDF). False unless it's a real code.
        public static bool TryClean(string typed, out string code)
        {
            code = null;
            if (typed == null) return false;
            var sb = new StringBuilder(Length);
            foreach (char raw in typed)
            {
                if (raw == ' ' || raw == '-') continue;
                char c = char.ToUpperInvariant(raw);
                if (Alphabet.IndexOf(c) < 0 || sb.Length == Length) return false;
                sb.Append(c);
            }
            if (sb.Length != Length) return false;
            code = sb.ToString();
            return true;
        }

        /// The relay's name for the room. Different builds get different rooms, so two
        /// devices on different versions of the game can never end up in one fight.
        public static string SessionName(string code, int protocol, string build) => $"bfg-{protocol}-{build}-{code}";
    }
}
