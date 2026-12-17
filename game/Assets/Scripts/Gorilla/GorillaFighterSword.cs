using UnityEngine;

namespace Bubba.Gorilla
{
    /// The hooded warrior's sword specials: Shadow Step (Q), Blade Storm (G),
    /// and Whirlwind and Sky Cutter, which he can bring on 1 and 2 (Shuriken and Hurricane Kick are in GorillaFighterNinja).
    public partial class GorillaFighter
    {
        /// The cuts of the Blade Storm, one after another.
        private static readonly string[] Cuts = { "SwordOutward", "SwordChop", "Cross", "Uppercut" };

        private static bool IsSword(Signature s) =>
            s == Signature.ShadowStep || s == Signature.BladeStorm || s == Signature.Whirlwind || s == Signature.SkyCutter || s == Signature.Shuriken || s == Signature.HurricaneKick;

        /// A sword move is happening right now (for the trail behind the blade).
        public bool SwordOut => Current != null && (Current.limb == "SwordTip" || Current.clip == "FlipSlash" || Current.clip == "SlideSlash" || (sigActive && IsSword(activeSig) && wildPhase > 0) || (sigActive && IsFireSig(activeSig)));

        private void StartSword()
        {
            if (activeSig == Signature.Shuriken || activeSig == Signature.HurricaneKick) { StartNinja(); return; }
            if (activeSig == Signature.ShadowStep)
            {
                Begin(new GorillaMove(moves.guardClip, 1f) { passThrough = true, airFrom = -1f, airTo = 2f });
                Vanish();
                wildPhase = 1;
            }
            else if (activeSig == Signature.Whirlwind)
            {
                Begin(new GorillaMove("Whirlwind", 1f) { passThrough = true, airFrom = -1f, airTo = 2f });
                anim.Play("Whirlwind", false, 1.2f);
                wildDir = ToOpponent;
                if (flat) wildDir = Vector3.right * (wildDir.x < 0f ? -1f : 1f);
                wildPhase = 1;
            }
            else
            {
                // Blade Storm and Sky Cutter: run at them first.
                Begin(new GorillaMove(anim.Has(moves.runClip) ? moves.runClip : moves.walkClip, 1f));
                anim.Play(Current.clip, true, 2.4f);
            }
        }

        private void RunSword()
        {
            if (activeSig == Signature.Shuriken || activeSig == Signature.HurricaneKick) RunNinja();
            else if (activeSig == Signature.ShadowStep) RunShadowStep();
            else if (activeSig == Signature.Whirlwind) RunWhirlwind();
            else if (activeSig == Signature.BladeStorm) RunBladeStorm();
            else RunSkyCutter();
        }

        private Vector3 ChestOf(GorillaFighter f)
        {
            var chest = f.Bone("Spine2");
            return chest != null ? chest.position : f.transform.position + Vector3.up * f.height * 0.6f;
        }

        // ----- Shadow Step (Q): vanish in smoke, come out behind them, cut -----

        private void Vanish()
        {
            GorillaSlash.Puff(transform.position + Vector3.up * height * 0.5f, height);
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
                if (r.enabled) { r.enabled = false; hidden.Add(r); }
        }

        private void RunShadowStep()
        {
            float t = moveElapsed;
            if (wildPhase == 1)
            {
                if (t < 0.35f) return;
                if (opponent.Helpless) { Missed(); return; }
                if (!opponent.Seizable) return; // wait until their own special is over
                // Out of the smoke on the far side of them, at sword's length.
                wildDir = ToOpponent;
                if (flat) wildDir = Vector3.right * (wildDir.x < 0f ? -1f : 1f);
                transform.position = ClampToArena(opponent.transform.position + wildDir * (Gap + 0.35f * scale));
                opponent.GetHeld(this, lifted: false); // frozen for a moment, still looking the wrong way
                Uncurl();
                GorillaSlash.Puff(transform.position + Vector3.up * height * 0.5f, height);
                FaceAlong(-wildDir);
                anim.Play("SwordChop", false, 1.6f);
                wildPhase = 2;
                return;
            }
            FaceAlong(-wildDir);
            if (wildPhase == 2 && anim.Progress >= 0.47f)
            {
                wildPhase = 3;
                opponent.LetGo();
                Vector3 at = ChestOf(opponent);
                GorillaSlash.At(at, scale, 3, new Color(1f, 0.25f, 0.2f));
                opponent.TakeHit(18f * Strength * power, true, 0.3f, transform.position, special: true);
                Hitstop(0.14f);
                opponent.Hitstop(0.14f);
                WildHit?.Invoke(at, 1);
            }
            if (anim.Progress >= 0.95f) EndWild();
        }

        // ----- Whirlwind (1 or 2): spin right through them with the blade out -----

        private void RunWhirlwind()
        {
            float t = moveElapsed;
            if (anim.Progress < 0.8f) transform.position = ClampToArena(transform.position + wildDir * 5.5f * Dt);
            if (body != null) body.rotation = Quaternion.LookRotation(wildDir);
            Vector3 d = opponent.transform.position - transform.position; d.y = 0f;
            if (wildCount < 3 && t >= wildAt && d.magnitude < Gap + 0.8f * scale && !opponent.Helpless && !(opponent.IsAirborne && !opponent.LowJump))
            {
                if (wildCount == 0 && Guarded()) return;
                bool last = wildCount == 2;
                wildCount++;
                wildAt = t + 0.18f;
                Vector3 at = ChestOf(opponent);
                GorillaSlash.At(at, scale, 1, Color.white);
                opponent.TakeHit((last ? 9f : 5f) * Strength * power, last, 0.2f, transform.position, special: true);
                WildHit?.Invoke(at, wildCount);
                Hitstop(0.05f);
            }
            if (anim.Progress >= 0.97f || t > 3f) EndWild();
        }

        // ----- Blade Storm (G): pin them with ten cuts, then flip over them slashing -----

        private void RunBladeStorm()
        {
            const int hits = 10;
            const float gapTime = 0.1f;
            float t = moveElapsed;
            if (wildPhase == 0)
            {
                if (!RushIn(10f, 0.6f * scale, 1.4f)) return;
                opponent.GetHeld(this, lifted: false);
                transform.position = ClampToArena(opponent.transform.position - ToOpponent * (Gap + 0.5f * scale)); // room for the blade
                wildPhase = 1;
                wildAt = t;
            }
            if (wildPhase == 1)
            {
                TurnToward(ToOpponent);
                if (t < wildAt + wildCount * gapTime) return;
                if (wildCount >= hits)
                {
                    wildPhase = 2;
                    anim.Play("RunFlipSlash", false, 1.4f);
                    return;
                }
                anim.Play(Cuts[wildCount % Cuts.Length], false, 3.2f);
                anim.Skip(0.15f, keepBlend: true);
                opponent.anim.Play(wildCount % 3 == 0 ? "HitHead" : wildCount % 3 == 1 ? "HitStomach" : "HitRib", false, 2f);
                Vector3 at = ChestOf(opponent);
                GorillaSlash.At(at, scale, 1, wildCount % 2 == 0 ? Color.white : new Color(1f, 0.3f, 0.25f));
                WildDamage(1.3f, at);
                return;
            }
            TurnToward(ToOpponent);
            if (wildPhase == 2 && anim.Progress >= 0.79f)
            {
                wildPhase = 3;
                opponent.LetGo();
                Vector3 at = ChestOf(opponent);
                GorillaSlash.At(at, scale, 4, new Color(1f, 0.25f, 0.2f));
                opponent.TakeHit(8f * Strength * power, true, 0.4f, transform.position, special: true);
                opponent.Knockback(ToOpponent, 7f);
                Hitstop(0.15f);
                opponent.Hitstop(0.15f);
            }
            if (wildPhase == 3 && anim.Progress >= 0.97f) EndWild();
        }

        // ----- Sky Cutter (1 or 2): a rising cut that throws them into the air -----

        private void RunSkyCutter()
        {
            if (wildPhase == 0)
            {
                if (!RushIn(9f, 0.6f * scale, 1.4f)) return;
                opponent.GetHeld(this, lifted: false);
                anim.Play("BackflipCut", false, 1.2f);
                wildPhase = 1;
                return;
            }
            TurnToward(ToOpponent);
            if (wildPhase == 1 && anim.Progress >= 0.31f)
            {
                wildPhase = 2;
                opponent.LetGo();
                Vector3 at = ChestOf(opponent);
                GorillaSlash.At(at, scale, 2, Color.white);
                opponent.TakeHit(14f * Strength * power, true, 0.5f, transform.position, toHead: true, special: true);
                opponent.popSpeed = 7f; // up they go
                Hitstop(0.12f);
                opponent.Hitstop(0.12f);
                WildHit?.Invoke(at, 1);
            }
            if (anim.Progress >= 0.95f) EndWild();
        }
    }
}
