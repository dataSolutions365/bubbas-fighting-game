using System;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// What makes the two fighters feel different.
    /// The gorilla is a boss: small hits don't stop his attacks, nothing but a
    /// block stops his specials, and he builds up rage that makes him stronger.
    /// The hedgehog is quick: hits in a row without being hit back give him a
    /// speed boost, and then put the other fighter in slow motion.
    public partial class GorillaFighter
    {
        [Tooltip("Boss: shrugs off small hits while attacking, and gets stronger as the fight goes on.")]
        public bool tough;
        [Tooltip("Gets a speed boost, then slows the other fighter down, for landing hits in a row.")]
        public bool quick;
        [Tooltip("How far this fighter's hits send the other one. 1 = normal.")]
        public float impact = 1f;

        [Header("Hits in a row (quick fighters)")]
        public int hitsForSpeed = 3;
        public int hitsForSlowMotion = 6;
        public float speedSeconds = 4f;
        public float slowSeconds = 2f;
        [Range(0.1f, 1f)] public float slowTo = 0.3f;
        [Header("Rage (tough fighters)")]
        public float ragePerDamageTaken = 1.3f;
        public float ragePerHit = 7f;
        public float rageSeconds = 8f;
        public float ragePower = 1.3f;

        /// who, what to show on screen
        public event Action<GorillaFighter, string> Boosted;
        /// Clean hits in a row. A small hit back takes two off, a big one takes them all.
        public int Streak { get; private set; }
        public float Rage { get; private set; }
        public bool IsRaging => GorillaClock.time < rageUntil && !IsKO && !Spared; // no red glow on someone beaten
        public bool IsSpeedy => GorillaClock.time < speedyUntil;
        public bool IsSlowed => GorillaClock.time < slowUntil;
        /// 0 to 1: how full the boost bar on screen is.
        public float BoostBar => IsRaging ? (rageUntil - GorillaClock.time) / rageSeconds : tough ? Rage / 100f : Streak / (float)hitsForSlowMotion;

        private float rageUntil, speedyUntil, slowUntil, streakAt, steadyUntil, lastFlinch;
        private int flinches;
        private float popSpeed; // thrown up off the floor by a heavy hit

        /// Slowed fighters walk and swing slowly, but shake off a hit at normal speed
        /// (a slowed flinch let fast fighters chain hits with no way out).
        private float SlowMul => IsSlowed && !Helpless && !IsGrappling && (Current == null || Current != flinchMove) ? slowTo : 1f;
        /// This fighter's own time step: smaller in slow motion.
        private float Dt => Time.deltaTime * SlowMul;
        private float Strength => powerMul * (IsRaging ? ragePower : 1f) * homeBoost;
        private float Quickness => speedMul * (IsSpeedy ? 1.3f : 1f) * homeBoost;

        /// Home arena: a fighter in its own arena hits harder, moves quicker and takes
        /// less damage. 1 = away from home. Set by the arena (GorillaArenaHomeTurf).
        [System.NonSerialized] public float homeBoost = 1f;
        public bool AtHome => homeBoost > 1f;

        private void ResetBoost()
        {
            Streak = flinches = 0;
            ResetComboCap();
            Rage = rageUntil = speedyUntil = slowUntil = steadyUntil = popSpeed = wishUntil = 0f;
        }

        /// A normal hit landed cleanly.
        private void LandedHit()
        {
            if (tough) AddRage(ragePerHit);
            if (!quick) return;
            Streak = GorillaClock.time - streakAt > 4f ? 1 : Streak + 1;
            streakAt = GorillaClock.time;
            if (Streak >= hitsForSpeed && Streak < hitsForSlowMotion && !IsSpeedy)
            {
                speedyUntil = GorillaClock.time + speedSeconds;
                Boosted?.Invoke(this, Streak + " HITS IN A ROW! SPEED BOOST!");
            }
            else if (Streak >= hitsForSlowMotion && opponent != null && !opponent.IsKO && !opponent.BreakingFree)
            {
                Streak = 0;
                speedyUntil = GorillaClock.time + slowSeconds;
                opponent.slowUntil = GorillaClock.time + slowSeconds;
                Boosted?.Invoke(this, "TOO FAST! SLOW MOTION!");
            }
        }

        private void AddRage(float amount)
        {
            if (!tough || IsRaging || IsKO) return;
            Rage = Mathf.Min(100f, Rage + amount);
            if (Rage < 100f) return;
            Rage = 0f;
            rageUntil = GorillaClock.time + rageSeconds;
            Boosted?.Invoke(this, "RAGE! STRONGER PUNCHES!");
        }

        /// A boss keeps going through hits like this one.
        private bool ShrugsOff(bool big, bool special)
        {
            if (!tough || special || jumping) return false;
            if (MegatonArmor(out bool megaShrug)) return megaShrug;
            if (InSpecial) return true;
            if (big || IsSlowed) return false;
            return GorillaClock.time < steadyUntil || IsAttacking || charging || grab == Grab.Reach;
        }

        /// A boss can't be kept flinching forever: after a few hits he stands firm for a moment.
        private void CountFlinch()
        {
            flinches = GorillaClock.time - lastFlinch < 1.3f ? flinches + 1 : 1;
            lastFlinch = GorillaClock.time;
            if (!tough || flinches < 3) return;
            flinches = 0;
            steadyUntil = GorillaClock.time + 1.4f;
        }

        // ----- A special you asked for comes out as soon as it can -----

        private GorillaCommand wish;
        private float wishUntil;

        private void RememberSpecial(GorillaCommand cmd)
        {
            if (!cmd.signature && !cmd.ultimate && !cmd.super && cmd.special < 0) return;
            wish = cmd;
            wishUntil = GorillaClock.time + 1.5f;
        }

        private bool WantsSpecial => GorillaClock.time < wishUntil && Bars >= WishBars && !SpecialLocked;

        /// Specials cut short the end of your own attack. A boss also powers out of a flinch.
        private bool CanCutShort => Current != null && !jumping && !InSpecial && !IsDown
            && (Current.damage > 0f ? hitDone : tough);

        private bool StartWish()
        {
            if (!WantsSpecial) return false;
            spendBars = WishBars;
            if (wish.super && superMove != Signature.None) UseSignature(superMove);
            else if (wish.ultimate && ultimate != Signature.None) UseSignature(ultimate);
            else if (wish.signature && signature != Signature.None) UseSignature(signature);
            else if (wish.special >= 0 && wish.special < specials.Length && specials[wish.special] != null) UseSpecial(specials[wish.special]);
            else { wishUntil = 0f; spendBars = -1; return false; }
            wishUntil = bufferedUntil = slowUntil = 0f;
            return true;
        }
    }
}
