using System;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// How fights feel: snappy starts, soft recoveries, hit reactions that snap in on the
    /// frame the hit lands, and a whoosh when an attack starts.
    public partial class GorillaFighter
    {
        /// attacker, the attack it just started (for the whoosh)
        public event Action<GorillaFighter, GorillaMove> Swung;

        /// Snaps the body on a hit and shakes it during the freeze. Added by the arena.
        public GorillaHitFeel feel;

        [Tooltip("Seconds to fade into an attack from the stance. Short = snappy start.")]
        public float attackBlend = 0.07f;
        [Tooltip("Seconds to fade from one combo hit into the next.")]
        public float comboBlend = 0.1f;
        [Tooltip("Seconds to fade into a hit reaction. Very short so the hit reads on the frame it lands.")]
        public float reactBlend = 0.035f;
        [Tooltip("Seconds to ease from the end of a move back into the stance.")]
        public float recoverBlend = 0.22f;
        [Tooltip("Hit reactions start this far in (0 to 1), at the moment the body snaps back.")]
        [Range(0f, 0.4f)] public float reactSkip = 0.14f;
        [Tooltip("A queued combo hit starts this far (0 to 1 of the move) after a punch lands. Lower = faster combos.")]
        [Range(0.05f, 0.5f)] public float comboCancelHand = 0.16f;
        [Tooltip("The same for kicks (legs take longer to come back).")]
        [Range(0.05f, 0.5f)] public float comboCancelKick = 0.28f;

        /// Set while TakeHit starts the reaction.
        private bool reacting;

        /// The dino's moves are made for a longer blend: everything scales with the fighter's own default.
        private float BlendScale => anim != null ? anim.DefaultBlend / 0.12f : 1f;

        /// The blend for a move that's starting now.
        private float StartBlend(GorillaMove m)
        {
            if (settling && m == moves.getUp) return 0.18f; // up off the mat after a paired move: no snap
            // Light hits ease in a touch (a jolt, not a pop); heavy ones snap in on the frame they land.
            if (reacting) return m.endAt < 0.65f ? reactBlend * 1.8f : reactBlend;
            if (m.damage <= 0f) return -1f; // taunts, getting up, specials' own moves: the fighter's normal blend
            bool chained = lastMove != null && GorillaClock.time - lastMoveEnd < 0.05f;
            return (chained ? comboBlend : attackBlend) * BlendScale;
        }

        /// Called at the end of Begin.
        private void AfterBegin(GorillaMove m)
        {
            ShapeTiming(m);
            if (reacting)
            {
                // Start the reaction at the moment the head or body is thrown back, so the
                // freeze shows the hit instead of the pose from before it. Light hits start
                // earlier in the reaction, so they read as a small jolt.
                float part = reactSkip * Mathf.Clamp01(m.endAt) * (m == moves.knockdown ? 0.5f : m.endAt < 0.65f ? 0.6f : 1f);
                anim.Skip(part, keepBlend: true);
                moveElapsed = moveDuration * part;
                return;
            }
            // A re-timed strike whooshes when the snap starts, not during the wind-up.
            if (m.damage > 0f) { if (warped) whooshPending = true; else Swung?.Invoke(this, m); }
            QueenBegan(m);
        }

        private string lastFlinchClip;

        /// A hit reaction this fighter has, not the same one twice in a row when there's a choice.
        private string PickFlinch(string[] set)
        {
            var have = new System.Collections.Generic.List<string>();
            foreach (var c in set) if (anim.Has(c)) have.Add(c);
            if (have.Count == 0) return anim.Has("HitHead") ? "HitHead" : anim.Has("Punch") ? "Punch" : "HitHead";
            if (have.Count > 1) have.Remove(lastFlinchClip);
            return lastFlinchClip = have[UnityEngine.Random.Range(0, have.Count)];
        }

        /// The hit freeze for a strike that just landed: longer for heavier hits.
        private float HitstopFor(GorillaMove m, bool big)
        {
            float stop = big ? 0.17f : m.damage < 5f ? 0.08f : 0.115f;
            // Heavy fighters' big hits hang a little longer, so you feel the mass behind them.
            float weight = m.damage >= 6f || big ? 1f + 0.3f * Heft : 1f;
            return stop * (impact > 1.5f ? 1.25f : 1f) * weight;
        }

        private int hitsInRow;
        private float lastTakenAt = -99f;

        /// Counts clean hits taken close together. True when a heavy one finishes a run of three or more:
        /// the combo ender that puts them on the floor. Bosses only go down this way once they are worn out.
        private bool Crumples(float force)
        {
            hitsInRow = GorillaClock.time - lastTakenAt < 0.9f ? hitsInRow + 1 : 1;
            lastTakenAt = GorillaClock.time;
            if (hitsInRow < 3 || force < 9f) return false;
            if (tough && Health > moves.maxHealth * 0.35f) return false;
            hitsInRow = 0;
            return true;
        }
    }
}
