using UnityEngine;

namespace Bubba.Gorilla
{
    /// The hooded warrior's ninja specials, on 1 and 2:
    ///   Shuriken        throws three spinning stars at chest height. Duck or jump and they fly past.
    ///   Hurricane Kick  spins through the air at them, kicking four times.
    public partial class GorillaFighter
    {
        private const int StarCount = 3;
        private int starsOut, starsHit;

        private void StartNinja()
        {
            wildDir = ToOpponent;
            if (flat) wildDir = Vector3.right * (wildDir.x < 0f ? -1f : 1f);
            if (activeSig == Signature.Shuriken)
            {
                // A quick throwing motion, three times.
                Begin(new GorillaMove("Jab", 1f) { passThrough = true, airFrom = -1f, airTo = -1f });
                anim.Play("Jab", false, 1.6f);
                starsOut = starsHit = 0;
            }
            else
            {
                Begin(new GorillaMove("Hurricane", 1f) { passThrough = true, airFrom = -1f, airTo = 2f });
                anim.Play("Hurricane", false, 1.15f);
            }
            wildPhase = 1;
        }

        private void RunNinja()
        {
            if (activeSig == Signature.Shuriken) RunShuriken();
            else RunHurricane();
        }

        // ----- Shuriken (1 or 2): three stars, one after another -----

        private void RunShuriken()
        {
            float t = moveElapsed;
            TurnToward(wildDir);
            if (starsOut < StarCount && t >= starsOut * 0.17f + 0.08f)
            {
                if (starsOut > 0) { anim.Play(starsOut % 2 == 1 ? "Cross" : "Jab", false, 2.2f); anim.Skip(0.1f, keepBlend: true); }
                var hand = Bone(starsOut % 2 == 1 ? "RightHand" : "LeftHand");
                Vector3 from = hand != null ? hand.position : transform.position + Vector3.up * height * 0.6f;
                from += wildDir * 0.25f * scale;
                // Aimed at their chest as they stand: a duck or a jump gets out of the way.
                Vector3 chestHigh = opponent.transform.position + Vector3.up * opponent.height * 0.62f;
                Vector3 dir = chestHigh - from; if (flat) dir.z = 0f;
                GorillaShuriken.Throw(this, from, dir.normalized, scale, starsOut);
                starsOut++;
            }
            if (t > 1.6f)
            {
                if (starsHit == 0) Missed();
                else EndWild();
            }
        }

        /// A star reached somebody. Called by GorillaShuriken.
        public bool StarReached(GorillaFighter who, Vector3 at, int index)
        {
            if (who != opponent || !sigActive || activeSig != Signature.Shuriken) return false;
            if (who.IsKO || who.IsDown || who.IsDucking || (who.IsAirborne && !who.LowJump) || (who.jumping && !who.LowJump)) return false;
            bool last = index == StarCount - 1;
            starsHit++;
            GorillaSlash.At(at, scale * 0.6f, 1, new Color(0.9f, 0.9f, 1f));
            who.TakeHit((last ? 6f : 4f) * Strength * power, last, 0f, transform.position, special: true);
            WildHit?.Invoke(at, starsHit);
            Hitstop(0.04f);
            return true;
        }

        // ----- Hurricane Kick (1 or 2): spin forward through the air, four kicks -----

        private void RunHurricane()
        {
            const int hits = 4;
            float t = moveElapsed;
            if (anim.Progress < 0.85f)
            {
                Vector3 d0 = opponent.transform.position - transform.position; d0.y = 0f;
                // Close in fast, then stay on them while the kicks land.
                float speed = d0.magnitude > Gap + 0.5f * scale ? 6f : 1.2f;
                transform.position = ClampToArena(transform.position + wildDir * speed * Dt);
            }
            Vector3 d = opponent.transform.position - transform.position; d.y = 0f;
            if (wildCount < hits && t >= wildAt && t > 0.18f && d.magnitude < Gap + 0.9f * scale && !opponent.Helpless && !opponent.IsDucking && !(opponent.IsAirborne && !opponent.LowJump))
            {
                if (wildCount == 0 && Guarded()) return;
                bool last = wildCount == hits - 1;
                wildCount++;
                wildAt = t + 0.2f;
                var foot = Bone(wildCount % 2 == 0 ? "LeftFoot" : "RightFoot");
                Vector3 at = foot != null ? Vector3.Lerp(foot.position, ChestOf(opponent), 0.6f) : ChestOf(opponent);
                opponent.TakeHit((last ? 9f : 4.5f) * Strength * power, last, last ? 0.3f : 0f, transform.position, toHead: wildCount % 2 == 0, special: true);
                if (last) opponent.Knockback(wildDir, 6f);
                WildHit?.Invoke(at, wildCount);
                Hitstop(last ? 0.12f : 0.05f);
                if (last) opponent.Hitstop(0.12f);
            }
            if (anim.Progress >= 0.97f || t > 3f)
            {
                if (wildCount == 0) Missed();
                else EndWild();
            }
        }
    }
}
