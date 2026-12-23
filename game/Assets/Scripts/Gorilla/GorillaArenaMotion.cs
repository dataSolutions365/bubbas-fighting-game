using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Fighting-game motion inputs for Megaton's specials, on the joystick or the keys (the special buttons still
    /// work as one tap, which is the easy way on a phone):
    ///   quarter-circle forward (down, down-forward, forward) + PUNCH            Spark Plug   (Q)
    ///   two quarter-circles forward + PUNCH                                    Rocket Fist  (G)
    ///   quarter-circle back (down, down-back, back), then forward + PUNCH      Overclock Barrage (V)
    /// Only when there's meter for it: otherwise the punch is just a punch.
    public partial class GorillaArena
    {
        private const float MotionWindow = 0.6f; // seconds the whole motion may take, up to the punch
        private readonly List<int> motionDirs = new List<int>();
        private readonly List<float> motionAt = new List<float>();

        /// The stick or keys as a number-pad direction, from the player's side: 6 toward the other fighter,
        /// 4 away, 2 down, 3 down-toward, 1 down-away, 5 nothing.
        private int PadDir(float h, float v)
        {
            float toward = rival != null && player != null && rival.transform.position.x < player.transform.position.x ? -h : h;
            int x = toward > 0.4f ? 1 : toward < -0.4f ? -1 : 0;
            int y = v < -0.4f ? -1 : v > 0.4f ? 1 : 0;
            return 5 + x + 3 * y;
        }

        private void MotionSpecials(ref GorillaCommand c, float h, float v)
        {
            var player = Mine; // online, the right-hand player's own fighter
            if (!flat || player == null || player.fighterId != "megaton") return;
            int d = PadDir(h, v);
            if (motionDirs.Count == 0 || motionDirs[motionDirs.Count - 1] != d) { motionDirs.Add(d); motionAt.Add(GorillaClock.time); }
            while (motionAt.Count > 0 && GorillaClock.time - motionAt[0] > MotionWindow) { motionAt.RemoveAt(0); motionDirs.RemoveAt(0); }
            if (!c.swing) return;
            // The longest motion that fits wins (two quarter-circles also end in one).
            bool qcb = Ends(new[] { 2, 1, 4, 6 }) || Ends(new[] { 2, 1, 4, 5, 6 });
            int qcf = Count(new[] { 2, 3, 6 });
            if (qcb && player.SuperReady) { c.super = true; c.swing = false; }
            else if (qcf >= 2 && player.CanAfford(2)) { c.ultimate = true; c.swing = false; }
            else if (qcf >= 1 && player.CanAfford(1)) { c.signature = true; c.swing = false; }
            if (!c.swing) { motionDirs.Clear(); motionAt.Clear(); }
        }

        /// The motion is the last thing the stick did (a little slack: a neutral in between is fine).
        private bool Ends(int[] seq)
        {
            int i = motionDirs.Count - 1;
            while (i >= 0 && motionDirs[i] == 5) i--; // let go of the stick before pressing punch
            for (int k = seq.Length - 1; k >= 0; k--, i--)
                if (i < 0 || motionDirs[i] != seq[k]) return false;
            return true;
        }

        /// How many times the motion appears in a row, back from the end.
        private int Count(int[] seq)
        {
            int n = 0, i = motionDirs.Count - 1;
            while (i >= 0 && motionDirs[i] == 5) i--;
            while (true)
            {
                int j = i;
                bool ok = true;
                for (int k = seq.Length - 1; k >= 0; k--, j--)
                    if (j < 0 || motionDirs[j] != seq[k]) { ok = false; break; }
                if (!ok) return n;
                n++;
                i = j;
                while (i >= 0 && motionDirs[i] == 5) i--;
            }
        }
    }
}
