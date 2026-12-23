using UnityEngine;

namespace Bubba.Gorilla
{
    /// Megaton, the top boss, reworked to Preston's design (Spark Plug, Rocket Fist, Overclock Barrage, and the
    /// Critical Mass finisher in GorillaFinisherCriticalMass.cs). His steel arms show the power level by colour:
    /// blue, cyan, molten gold, reactor red (GorillaMegatonArms).
    ///   Q  Spark Plug (1 bar): he clenches his right fist, a coil in the forearm flashes blue, and one short heavy
    ///      jab lets off a ring of sparks. One hit of armor, light chip damage on block, a quick recovery, and it
    ///      cancels into Rocket Fist or Overclock Barrage when it lands.
    ///   G  Rocket Fist (2 bars): the right forearm fires off its elbow on a chain and hits them in the gut. If it
    ///      connects the chain yanks them in for a left to the body. Blocked or dodged, the arm is out of play
    ///      while it reels back in, and he can be punished.
    ///   V  Overclock Barrage (super): both arms glow molten and pound them; the sparks go white, then orange,
    ///      then red, and an uppercut launches them. Then his arms overheat: no specials for a few seconds.
    /// Motion inputs (joystick or keys, as well as the buttons): quarter-circle forward + punch = Spark Plug,
    /// two quarter-circles forward + punch = Rocket Fist, quarter-circle back then forward + punch = Overclock.
    public partial class GorillaFighter
    {
        private static bool IsMegatonSig(Signature s) => s == Signature.SparkPlug || s == Signature.RocketFist;

        private GorillaMegatonArms arms;
        private GorillaMegatonArms Arms => arms != null ? arms : arms = GorillaMegatonArms.For(this);
        private float megaAt, megaHitT, megaEndT, rocketTravel, rocketRange, overheatUntil;
        private bool sparkArmor, rocketOpen, rocketBlocked;
        private Vector3 rocketFrom, rocketDir, rocketHitAt, yankFrom;
        private string megaClip;

        public bool RocketOpen => rocketOpen;
        public string ActiveSpecialName => sigActive ? SignatureName(activeSig).ToUpper() : "";

        /// His arms overheated after Overclock Barrage: no specials until they cool down.
        public bool Overheated => GorillaClock.time < overheatUntil;

        private void StartMegaton()
        {
            megaAt = moveElapsed;
            rocketOpen = rocketBlocked = false;
            sparkArmor = activeSig == Signature.SparkPlug;
            if (activeSig == Signature.SparkPlug)
            {
                megaClip = Clip("BodyCross", "Cross", "PowerPunch");
                Begin(new GorillaMove(megaClip, 0.85f));
                float len = anim.Duration(megaClip, 0.85f);
                megaHitT = SparkClench + len * (megaClip == "BodyCross" ? 0.25f : megaClip == "Cross" ? 0.28f : 0.45f);
                megaEndT = SparkClench + len * 0.72f;
                anim.Speed = 0.12f; // the fist clenches first
                Arms.Glow(1, 0.9f, megaEndT + 0.2f);
                Said?.Invoke(this, "SPARK PLUG!");
            }
            else
            {
                megaClip = Clip("Cross", "PowerPunch", "BodyCross");
                Begin(new GorillaMove(megaClip, 0.9f));
                float len = anim.Duration(megaClip, 0.9f);
                megaHitT = RocketCock + len * (megaClip == "Cross" ? 0.28f : megaClip == "BodyCross" ? 0.25f : 0.45f);
                anim.Speed = 0.25f; // cocks the arm back slowly while the joints vent
                Arms.Glow(2, 1f, 1.4f);
                Arms.Steam(megaHitT + 0.2f, 1.3f);
                Said?.Invoke(this, "ROCKET FIST!");
            }
            moveDuration = 30f; // ends when the special says so
        }

        private void RunMegaton()
        {
            if (activeSig == Signature.SparkPlug) RunSparkPlug(); else RunRocketFist();
        }

        // ----- Spark Plug -----

        private const float SparkClench = 0.14f;

        private void RunSparkPlug()
        {
            float t = moveElapsed - megaAt;
            TurnToward(ToOpponent);
            var fist = Bone("RightHand");
            var coil = Bone("RightForeArm");
            if (wildPhase == 0)
            {
                // The reactor coil in the forearm flashes, and he steps in behind the jab.
                if (coil != null && GorillaClock.frame % 3 == 0) GorillaSuperFx.Flash(coil.position, GorillaMegatonArms.Static, (0.2f + 0.3f * t / megaHitT) * scale, 0.1f);
                if (t >= SparkClench && anim.Speed < 0.5f) anim.Speed = 0.85f;
                float want = Distance - (Gap + 0.75f * scale);
                if (want > 0f) Slide(ToOpponent * Mathf.Min(want, 3.5f * Dt));
                if (t < megaHitT) return;
                wildPhase = 1;
                Vector3 dir = ToOpponent; dir.y = 0f; dir.Normalize();
                Vector3 at = fist != null ? fist.position : transform.position + Vector3.up * height * 0.55f + dir * Radius;
                // The ring of sparks off the knuckles, and the arm plating vents once.
                GorillaSuperFx.Ring(at, Color.Lerp(GorillaMegatonArms.Static, Color.white, 0.4f), 0.35f * scale, 0.25f, dir);
                for (int i = 0; i < 10; i++)
                {
                    Vector3 s = Quaternion.AngleAxis(i * 36f + Random.Range(-10f, 10f), dir) * Vector3.Cross(dir, Vector3.up).normalized;
                    GorillaSuperFx.Streak(at, at + (s * 0.35f + dir * 0.12f) * scale, i % 2 == 0 ? Color.white : GorillaMegatonArms.Static, 0.02f * scale, 0.15f);
                }
                if (coil != null) GorillaSuperFx.Puff(coil.position, new Color(0.92f, 0.95f, 0.98f, 0.6f), 0.35f * scale, 0.5f);
                bool inFront = Vector3.Dot(dir, ToOpponent) > 0.3f;
                if (OpponentHittable && inFront && Distance <= Gap + 1.05f * scale && !opponent.IsDucking)
                {
                    sigHit = true;
                    SpecialHit(8f, false, 0.09f); // blocked, a special still chips (blockedSpecialDamage)
                    if (!opponent.lastBlocked && !opponent.IsKO) opponent.Knockback(dir, 4f);
                    GorillaSuperFx.Flash(ChestOf(opponent), GorillaMegatonArms.Static, 0.7f * scale, 0.15f);
                    GorillaSlash.At(ChestOf(opponent), 1f * scale, 3, Color.Lerp(GorillaMegatonArms.Static, Color.white, 0.5f));
                    WildHit?.Invoke(ChestOf(opponent), 1);
                }
                return;
            }
            // Combo flow: once it has landed, Rocket Fist or Overclock Barrage cut the recovery short.
            if (sigHit && t > megaHitT + 0.06f && (wish.ultimate || wish.super) && GorillaClock.time < wishUntil && Bars >= WishBars && !SpecialLocked)
            {
                EndWild();
                StartWish();
                return;
            }
            if (t < megaEndT) return;
            if (!sigHit) { Missed(); return; }
            EndWild();
        }

        // ----- Rocket Fist -----

        private const float RocketCock = 0.22f, RocketSpeed = 20f, RocketYank = 0.24f, RocketReel = 0.5f, RocketOpenFor = 0.4f;

        private Vector3 GutOf(GorillaFighter f) => f.transform.position + Vector3.up * f.height * 0.5f;

        private void RunRocketFist()
        {
            float t = moveElapsed - megaAt;
            var a = Arms;
            if (wildPhase == 0)
            {
                TurnToward(ToOpponent);
                if (t >= RocketCock && anim.Speed < 0.5f) anim.Speed = 0.9f;
                if (t < megaHitT) return;
                // The arm is all the way out: hold it there, and the forearm fires off the elbow.
                anim.Speed = 0f;
                wildPhase = 1;
                megaAt = moveElapsed;
                rocketFrom = a.Elbow;
                Vector3 flat = ToOpponent; flat.y = 0f; flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : Forward;
                // Gut high on them, straight out from him.
                Vector3 gut = opponent != null ? GutOf(opponent) : rocketFrom + flat * 3f;
                rocketDir = new Vector3(flat.x, 0f, flat.z) * Mathf.Max(0.5f, Vector3.Distance(Flat(gut), Flat(rocketFrom))) + Vector3.up * (gut.y - rocketFrom.y);
                rocketDir = rocketDir.sqrMagnitude > 1e-4f ? rocketDir.normalized : flat;
                rocketRange = 6f * Mathf.Max(1f, scale * 0.6f);
                rocketTravel = 0f;
                if (!a.Launch()) rocketTravel = 0f; // no forearm to fire: the hit still flies (a streak)
                Hitstop(0.04f);
                return;
            }
            if (wildPhase == 1)
            {
                // In flight: the chain pays out behind it.
                rocketTravel += RocketSpeed * Mathf.Max(1f, scale * 0.6f) * Dt;
                Vector3 end = rocketFrom + rocketDir * rocketTravel;
                a.Fly(end, rocketDir, GorillaMegatonArms.Vent);
                if (!a.ArmOut && GorillaClock.frame % 2 == 0) GorillaSuperFx.Streak(rocketFrom, end, GorillaMegatonArms.Vent, 0.12f * scale, 0.1f);
                Vector3 tip = a.ArmOut ? a.FistAt : end;
                if (OpponentHittable && !opponent.IsDucking)
                {
                    Vector3 gut = GutOf(opponent);
                    float along = Vector3.Dot(Flat(gut) - Flat(rocketFrom), Flat(rocketDir).normalized);
                    float reached = Vector3.Dot(Flat(tip) - Flat(rocketFrom), Flat(rocketDir).normalized);
                    float off = (Flat(gut) - Flat(rocketFrom) - Flat(rocketDir).normalized * along).magnitude;
                    if (along > 0f && reached >= along - opponent.Radius && off < opponent.Radius + 0.35f * scale)
                    {
                        sigHit = true;
                        rocketHitAt = tip;
                        SpecialHit(9f, true, 0.12f);
                        GorillaSuperFx.Flash(tip, GorillaMegatonArms.Vent, 0.9f * scale, 0.18f);
                        GorillaSuperFx.Ring(tip, Color.white, 0.4f * scale, 0.25f, rocketDir);
                        WildHit?.Invoke(tip, 1);
                        rocketBlocked = opponent.lastBlocked || opponent.IsKO;
                        megaAt = moveElapsed;
                        if (rocketBlocked)
                        {
                            // Bounced off the guard: it reels back in slowly, and he's open.
                            wildPhase = 3;
                            rocketOpen = true;
                            Said?.Invoke(this, "BLOCKED!");
                            return;
                        }
                        // Caught: the chain yanks them in.
                        wildPhase = 2;
                        yankFrom = opponent.transform.position;
                        opponent.DropWeapon();
                        opponent.GetHeld(this, lifted: false);
                        opponent.anim.Play(opponent.anim.Has("HitStomach") ? "HitStomach" : "Idle", false, 1.2f);
                        return;
                    }
                }
                if (rocketTravel < rocketRange) return;
                // Nothing there: the arm is out of play while the chain reels it back.
                rocketHitAt = tip;
                wildPhase = 3;
                megaAt = moveElapsed;
                rocketOpen = true;
                return;
            }
            if (wildPhase == 2)
            {
                // The yank: the fist comes home and drags them with it, then it locks back on with a clank.
                float k = Mathf.Clamp01(t / RocketYank);
                float e = k * k;
                Vector3 end = Vector3.Lerp(rocketHitAt - rocketDir * a.FistLength, a.Elbow, e);
                a.Fly(end, rocketDir, GorillaMegatonArms.Vent);
                Vector3 front = transform.position + Flat(rocketDir).normalized * (Gap + 0.15f * scale);
                if (opponent != null && opponent.heldBy == this)
                {
                    opponent.transform.position = ClampToArena(Vector3.Lerp(yankFrom, front, e));
                    if (opponent.body != null) opponent.body.rotation = Quaternion.LookRotation(-Flat(rocketDir).normalized);
                }
                if (k < 1f) return;
                a.Relock();
                Said?.Invoke(this, "CLANK!");
                anim.Speed = 1f;
                megaClip = Clip("BodyJab", "Jab", "Hook");
                anim.Play(megaClip, false, 1.3f);
                megaHitT = anim.Duration(megaClip, 1.3f) * (megaClip == "BodyJab" ? 0.55f : 0.5f);
                megaEndT = anim.Duration(megaClip, 1.3f) * 0.85f;
                wildPhase = 4;
                megaAt = moveElapsed;
                return;
            }
            if (wildPhase == 3)
            {
                // Blocked or missed: the chain reels the arm back in, slowly. Then a moment where he's wide open.
                float k = Mathf.Clamp01(t / RocketReel);
                if (k < 1f)
                {
                    Vector3 end = Vector3.Lerp(rocketHitAt - rocketDir * a.FistLength, a.Elbow, Mathf.SmoothStep(0f, 1f, k));
                    a.Fly(end, rocketDir, GorillaMegatonArms.Vent);
                    return;
                }
                if (a.ArmOut)
                {
                    a.Relock();
                    anim.Speed = 1f;
                    anim.Play(anim.Has(moves.guardClip) ? moves.guardClip : "Idle", true, 1f);
                }
                if (t < RocketReel + RocketOpenFor) return;
                rocketOpen = false;
                if (!sigHit) { Missed(); return; }
                EndWild();
                return;
            }
            // wildPhase 4: the second hit, a left into the body, knocks them away.
            TurnToward(ToOpponent);
            if (opponent != null && opponent.heldBy == this && t >= megaHitT)
            {
                opponent.LetGo();
                Vector3 dir = Flat(rocketDir).normalized;
                float dealt = opponent.TakeHit(9f * Strength * power, true, 0.3f, transform.position, special: true);
                GainForHit(opponent, dealt, 0.5f);
                Hitstop(0.12f); opponent.Hitstop(0.12f);
                if (!opponent.IsKO) opponent.Knockback(dir, 8f);
                GorillaSuperFx.Flash(ChestOf(opponent), Color.white, 0.8f * scale, 0.15f);
                GorillaSlash.At(ChestOf(opponent), 1.1f * scale, 3, new Color(1f, 0.8f, 0.45f));
                WildHit?.Invoke(ChestOf(opponent), 2);
            }
            if (t < megaEndT) return;
            EndWild();
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // ----- Overclock Barrage (the super) -----

        private void MegatonPowerUp()
        {
            Arms.Glow(3, 1f, 3f);
            Arms.Steam(1f, 1.6f);
        }

        private void RunOverclockBarrage()
        {
            if (ShowingOff()) return;
            float t = moveElapsed - wildAt;
            Vector3 under = superBase;
            const int hits = 10;
            const float every = 0.13f, apex = 3.2f;
            if (wildPhase == 3)
            {
                if (Fresh2()) { wildCount = 0; Said?.Invoke(this, "OVERCLOCK BARRAGE!"); Arms.Steam(2.2f, 1.8f); }
                HoldAt(under, 0.08f, Quaternion.LookRotation(-wildDir));
                SuperFocus = under + Vector3.up * 1.5f;
                SuperDistance = 6.2f;
                int n = Mathf.FloorToInt(t / every);
                if (n >= wildCount && wildCount < hits)
                {
                    int i = wildCount;
                    float k = i / (float)(hits - 1);
                    string[] lefts = { "Jab", "BodyJab" }, rights = { "Cross", "BodyCross" };
                    string c = i % 2 == 0 ? Clip(lefts[(i / 2) % 2], "Jab", "Cross") : Clip(rights[(i / 2) % 2], "Cross", "Jab");
                    anim.Play(c, false, 2.5f);
                    var fist = Bone(i % 2 == 0 ? "LeftHand" : "RightHand");
                    Vector3 at = (i / 2) % 2 == 0 ? ChestOf(opponent) : GutOf(opponent);
                    WildDamage(1.4f, at);
                    // The sparks go white, then orange, then red; the arms glow hotter with every blow.
                    Color spark = k < 0.5f ? Color.Lerp(Color.white, new Color(1f, 0.55f, 0.1f), k * 2f) : Color.Lerp(new Color(1f, 0.55f, 0.1f), new Color(1f, 0.12f, 0.05f), (k - 0.5f) * 2f);
                    GorillaSlash.At(at, 1.1f * scale, 3, spark);
                    GorillaSuperFx.Flash(fist != null ? Vector3.Lerp(fist.position, at, 0.6f) : at, spark, (0.5f + 0.4f * k) * scale, 0.15f);
                    Arms.Heat(Color.Lerp(GorillaMegatonArms.Molten, new Color(1f, 0.78f, 0.25f), k), 0.6f + 0.4f * k, 1f, 3);
                    opponent.anim.Play(opponent.anim.Has(i % 2 == 0 ? "HitHead" : "HitStomach") ? (i % 2 == 0 ? "HitHead" : "HitStomach") : "Idle", false, 1.6f);
                }
                if (t < hits * every + 0.05f) return;
                wildPhase = 4;
                wildAt = moveElapsed;
                anim.Play(Clip("Uppercut", "PowerPunch"), false, 1.2f);
                return;
            }
            if (wildPhase == 4)
            {
                // The last blow: a white-hot uppercut launches them.
                HoldAt(under, 0.08f, Quaternion.LookRotation(-wildDir));
                if (t < 0.2f) return;
                WildDamage(3f, ChestOf(opponent));
                GorillaSuperFx.Ring(ChestOf(opponent), new Color(1f, 0.9f, 0.6f), 0.9f, 0.35f, Vector3.up);
                GorillaSuperFx.Flash(ChestOf(opponent), Color.white, 1.4f * scale, 0.25f);
                if (opponent.pose != null) opponent.pose.free = true;
                SuperSlowMo?.Invoke(0.35f, 0.35f);
                wildPhase = 5;
                wildAt = moveElapsed;
                return;
            }
            if (wildPhase == 5)
            {
                // Up they go, and down again on their back.
                float up = 0.5f, down = 0.38f;
                float y = t < up ? apex * (1f - (1f - t / up) * (1f - t / up)) : apex * (1f - Mathf.Pow(Mathf.Clamp01((t - up) / down), 2f));
                HoldAt(under, Mathf.Max(0f, y), t < up ? Tumble(t * 420f) : OnBack);
                SuperFocus = under + Vector3.up * Mathf.Max(1.2f, y * 0.7f);
                SuperDistance = 7f + y * 0.6f;
                if (t < up + down) return;
                Impact(under, 1.6f);
                // Spent: the arms overheat, and nothing else comes out of them until they cool.
                overheatUntil = GorillaClock.time + OverheatSeconds;
                Arms.Heat(GorillaMegatonArms.Reactor, 0.8f, 0.2f, 4);
                Arms.Glow(4, 0.8f, 0.2f, OverheatSeconds);
                Arms.Steam(OverheatSeconds, 1.3f);
                Said?.Invoke(this, "OVERHEATED!");
                Finish(15f);
            }
        }

        private const float OverheatSeconds = 4f;

        /// For the finishers: still in the middle of a move (so he won't start celebrating yet).
        public bool InFinisherMove => Current != null;

        /// Spark Plug's single hit of armor, and the Rocket Fist's opening when it's blocked or missed.
        private bool MegatonArmor(out bool shrug)
        {
            shrug = false;
            if (!sigActive) return false;
            if (activeSig == Signature.SparkPlug)
            {
                shrug = sparkArmor;
                if (sparkArmor)
                {
                    sparkArmor = false;
                    var c = Bone("RightForeArm");
                    if (c != null) GorillaSuperFx.Flash(c.position, GorillaMegatonArms.Static, 0.6f * scale, 0.15f);
                }
                return true;
            }
            if (activeSig == Signature.RocketFist && rocketOpen) return true; // shrug stays false: he's open
            return false;
        }

        private void MegatonCleanup()
        {
            rocketOpen = false;
            if (arms != null && arms.ArmOut) arms.Relock(false);
            if (anim != null && anim.Speed < 0.5f && (activeSig == Signature.SparkPlug || activeSig == Signature.RocketFist)) anim.Speed = 1f;
        }
    }
}
