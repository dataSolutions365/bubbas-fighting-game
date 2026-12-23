using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Weight in every strike, the way hand-animated fighting games do it. Motion-capture moves play at
    /// one even speed, which looks floaty. Here each strike is re-timed in four beats:
    ///   1. wind-up: the arm or leg draws back and slows into the loaded pose,
    ///   2. hold: a short pause there (long for the gorilla, tiny for the hedgehog),
    ///   3. snap: the strike itself plays very fast, still speeding up when it lands,
    ///   4. follow-through: the limb drags on past the hit and settles, then the fighter recovers.
    /// The whole move still takes about as long as before, so combos and the CPU keep working.
    /// GorillaWeight adds the body behind it (shoulders coil and turn through, the head stays on the target).
    public partial class GorillaFighter
    {
        [Header("Weight")]
        [Tooltip("0 = light and snappy, 1 = huge and heavy. Below 0: worked out from the fighter (tough fighters are heavy).")]
        public float heft = -1f;
        [Tooltip("Re-time strikes into wind-up, hold, snap and follow-through.")]
        public bool shapeTiming = true;

        /// Standing on the floor, free, and not in a special: its drawn body should never go through the other fighter's.
        public bool Solid => !jumping && !IsAirborne && !Helpless && !IsGrappling && !IsDown && !IsKO && !sigActive && popSpeed == 0f;

        /// 0 light to 1 heavy.
        public float Heft => heft >= 0f ? heft : tough ? Mathf.Clamp01(0.35f + impact * 0.33f) : 0.2f;

        // Where in each strike's start-up the limb is drawn furthest back (0 to 1 of the start-up), measured from the clips.
        private readonly Dictionary<string, float> cock = new Dictionary<string, float>();

        private bool warped;
        private readonly float[] warpU = new float[6], warpP = new float[6], warpIn = new float[5], warpOut = new float[5];

        /// The strike being thrown now, for the body layer and the motion streaks. side: 1 right, -1 left, 0 none.
        public struct StrikeInfo
        {
            public float side, p, hitAt, cockAt, followTo, heavy;
            public bool kick, weapon;
            public string limb;
        }

        public StrikeInfo Strike
        {
            get
            {
                var s = new StrikeInfo();
                if (Current == null || !warped || IsKO) return s;
                s.side = Current.limb.StartsWith("Left") ? -1f : 1f;
                s.p = Progress;
                s.hitAt = warpP[3];
                s.cockAt = warpP[1];
                s.followTo = warpP[4];
                s.kick = Current.limb.EndsWith("Foot") || Current.limb.EndsWith("Leg");
                s.weapon = Current.limb == "SwordTip" || Current.weaponReach > 0f;
                s.limb = Current.limb;
                s.heavy = Mathf.Clamp01((Current.damage - 4f) / 7f);
                return s;
            }
        }

        /// Called while measuring reach: finds the wind-up peak of a strike (the limb furthest back before it lands).
        private void MeasureCock(GorillaMove m, AnimationClip c, GameObject model)
        {
            var limb = Bone(m.limb);
            if (limb == null || m.hitAt <= 0.05f) return;
            float best = float.MaxValue, at = 0f;
            const int steps = 14;
            for (int i = 0; i <= steps; i++)
            {
                float p = m.hitAt * i / steps;
                c.SampleAnimation(model, c.length * p);
                float f = Vector3.Dot(limb.position - transform.position, Forward);
                if (f < best - 0.004f * scale) { best = f; at = p; }
            }
            cock[m.clip] = at / m.hitAt;
        }

        /// Sets up the four beats for a strike that's starting (called from AfterBegin).
        private void ShapeTiming(GorillaMove m)
        {
            warped = false;
            whooshPending = false;
            if (anim != null) anim.Driven = false;
            if (!shapeTiming || reacting || m.damage <= 0f || m.limb == "" || m.special || sigActive || jumping || IsClampMove(m) || m.hitAt < 0.12f || m.hitAt > 0.8f) return;
            float H = Heft, h = m.hitAt;
            bool chained = lastMove != null && Time.time - lastMoveEnd < 0.05f;
            // A clip with no real wind-up of its own still gets a short one: the body layer draws the shoulder back.
            float c = cock.TryGetValue(m.clip, out var k) ? Mathf.Clamp(k, 0.35f, 0.82f) : 0.6f;
            float pc = h * c;                      // loaded pose
            float hold = h * 0.05f;                // the little bit of clip played during the pause
            float f = Mathf.Min(0.15f, (1f - h) * 0.3f); // follow-through, in clip
            float uA = pc * (chained ? 0.7f : 0.85f);
            float uB = uA + h * (0.1f + 0.24f * H) * (chained ? 0.45f : 1f);
            float uC = uB + (h - pc - hold) * (0.42f - 0.12f * H);
            float uD = uC + f * (1.5f + 1f * H);
            if (uD > 0.93f) return;
            warpU[0] = 0f; warpU[1] = uA; warpU[2] = uB; warpU[3] = uC; warpU[4] = uD; warpU[5] = 1f;
            warpP[0] = 0f; warpP[1] = pc; warpP[2] = pc + hold; warpP[3] = h; warpP[4] = h + f; warpP[5] = 1f;
            var d = new float[5];
            for (int i = 0; i < 5; i++) d[i] = (warpP[i + 1] - warpP[i]) / Mathf.Max(1e-4f, warpU[i + 1] - warpU[i]);
            // Speeds at each end of each beat (in clip per move), shaped so nothing runs backward.
            warpIn[0] = 1.2f * d[0]; warpOut[0] = 0.45f * d[0];    // ease into the loaded pose
            warpIn[1] = 0.45f * d[0]; warpOut[1] = 0.6f * d[1];    // the pause
            warpIn[2] = 0.6f * d[1]; warpOut[2] = 1.8f * d[2];     // the snap speeds up all the way to the hit
            warpIn[3] = 2.5f * d[3]; warpOut[3] = 0.5f * d[3];     // the hit stops it short, then it drags on
            warpIn[4] = 0.5f * d[3]; warpOut[4] = d[4];            // recover
            for (int i = 0; i < 5; i++)
            {
                float a = warpIn[i] / Mathf.Max(1e-4f, d[i]), b = warpOut[i] / Mathf.Max(1e-4f, d[i]);
                float len = Mathf.Sqrt(a * a + b * b);
                if (len > 2.9f) { warpIn[i] *= 2.9f / len; warpOut[i] *= 2.9f / len; }
            }
            warped = true;
            if (anim != null) { anim.Driven = true; anim.DrivenPart = 0f; }
        }

        /// Linear time through the move (0 to 1) to where the clip is (0 to 1).
        private float Warp(float u)
        {
            if (!warped) return u;
            // The ends are exact: the curve's sum can land a hair short of 1 (0.99999994), and a move
            // that ends at 1 then never finished: the fighter stood frozen in it until something hit them.
            if (u >= 1f) return 1f;
            if (u <= 0f) return 0f;
            int i = 0;
            while (i < 4 && u > warpU[i + 1]) i++;
            float w = warpU[i + 1] - warpU[i];
            if (w <= 1e-5f) return warpP[i + 1];
            float t = (u - warpU[i]) / w, t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * warpP[i] + (t3 - 2f * t2 + t) * w * warpIn[i]
                 + (-2f * t3 + 3f * t2) * warpP[i + 1] + (t3 - t2) * w * warpOut[i];
        }

        /// Shows the re-timed pose (called every frame of a move).
        private void DriveTiming()
        {
            if (!warped) return;
            float p = Progress;
            if (anim != null && anim.Driven) anim.DrivenPart = p;
            if (whooshPending && p >= warpP[2])
            {
                whooshPending = false;
                Swung?.Invoke(this, Current);
            }
        }

        private bool whooshPending;
        private GorillaWeight weightLayer;

        /// How much of the step in has been taken: weight goes forward with the snap, not during the wind-up.
        private float StepCurve(float p, float hitAt)
        {
            if (!warped) return Mathf.SmoothStep(0f, 1f, p / Mathf.Max(0.05f, hitAt));
            float from = warpP[1] * 0.5f;
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, hitAt, p));
        }
    }
}
