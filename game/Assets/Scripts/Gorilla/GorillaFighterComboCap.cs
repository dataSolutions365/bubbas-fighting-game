using UnityEngine;

namespace Bubba.Gorilla
{
    /// No endless combos. After maxComboHits clean normal hits in a row (no hit back, no block),
    /// the last one knocks the fighter clear instead: chill, freeze and daze are shaken off, and for a
    /// moment normal strikes can't land on them, so they get a chance to respond.
    /// Not counted: specials (a multi-hit special plays out in full), stomps on someone lying down,
    /// and punches from a mount or the T-Rex's back (those don't go through TakeHit's hit path).
    public partial class GorillaFighter
    {
        [Header("No endless combos")]
        [Range(3, 10)] public int maxComboHits = 5;
        /// Hits further apart than this start a new count.
        [Range(0.5f, 2f)] public float comboHitGap = 1.1f;
        /// After breaking free, normal strikes miss them for this long.
        [Range(0.3f, 2f)] public float breakFreeSeconds = 0.9f;

        private ComboCounter comboTaken;
        /// The hit reaction playing now, if any (it isn't slowed down by chill or slow motion).
        private GorillaMove flinchMove;
        private float breakFreeUntil;

        /// Clean hits taken in the current run (the Ice Queen freezes on the 4th).
        public int HitsInCombo => comboTaken != null ? comboTaken.Count : 0;
        /// Just broke out of a combo: normal strikes don't land yet.
        public bool BreakingFree => GorillaClock.time < breakFreeUntil;

        private ComboCounter ComboTaken => comboTaken ??= new ComboCounter();

        /// A clean normal hit landed on this fighter. True when it is the one that breaks the combo.
        private bool CountComboHit()
        {
            var c = ComboTaken;
            c.MaxHits = maxComboHits;
            c.Gap = comboHitGap;
            return c.Hit(GorillaClock.time);
        }

        private void ResetCombo() => comboTaken?.Reset();

        /// Shakes off everything that was keeping them stuck, and is safe from normal strikes for a moment.
        private void BreakFree()
        {
            breakFreeUntil = GorillaClock.time + breakFreeSeconds;
            slowUntil = 0f;
            stunnedUntil = 0f;
            spinUntil = 0f;
            if (stars != null) Destroy(stars);
            if (iceBlock != null)
            {
                GorillaIce.Shatter(transform.position + Vector3.up * height * 0.35f, height * 0.7f, 14);
                Destroy(iceBlock);
                iceBlock = null;
            }
            // The attacker's hit streak starts over too, or its slow-motion reward would pin them again.
            if (opponent != null) opponent.Streak = 0;
            Said?.Invoke(this, "BREAK FREE!");
        }

        /// The break-free window lasts until the hit reaction ends plus this, so a fast attacker
        /// who closes the gap at once still can't land the next hit before they can act.
        [Range(0.2f, 1f)] public float breakFreeAfterFlinch = 0.5f;

        private void KeepFreeAfterFlinch(float flinchSeconds) =>
            breakFreeUntil = Mathf.Max(breakFreeUntil, GorillaClock.time + Mathf.Min(1.5f, flinchSeconds) + breakFreeAfterFlinch);

        private void ResetComboCap()
        {
            ResetCombo();
            breakFreeUntil = 0f;
        }
    }
}
