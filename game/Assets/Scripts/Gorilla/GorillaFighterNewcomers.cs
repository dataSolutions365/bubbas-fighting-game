using System;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The new fighters' own specials.
    ///
    /// Fire King (sword, lava). Every cut and kick that lands also burns:
    ///   Q  Magma Lunge: dashes in and cuts with the burning blade, setting them on fire.
    ///   G  Eruption: drives the sword into the floor and a line of lava geysers races at them.
    ///   V  Volcano Crown (super): a rising cut throws them up over erupting lava, then he leaps and brings the blade down.
    /// Chrome Sea (floats, liquid chrome, quick):
    ///   Q  Tide Dash: skims through them low and fast, two hits on the way past.
    ///   G  Riptide: spins up a whirlpool of liquid chrome that drags them in and batters them, then flings them out.
    ///   V  Chrome Tsunami (super): traps them in a spinning chrome orb, then a wave carries them into the wall.
    /// Megaton (boss, steel arms): Spark Plug, Rocket Fist and Overclock Barrage, in GorillaFighterMegaton.cs.
    ///   (His old Piston Punch, Megaton Drop and Steel Storm are still here but nobody uses them now; Metal Zinc's
    ///   Saw Storm runs on Steel Storm.)
    /// Ice Queen (ice). Every hit that lands chills (slows them); four in a row freeze them solid:
    ///   Q  Frost Bolt: an ice bolt from her hand that freezes them in a block of ice.
    ///   G  Glacier Spikes: ice spikes burst out of the floor in a line toward them.
    ///   V  Absolute Zero (super): frozen in the air, spiked from below, then shattered.
    public partial class GorillaFighter
    {
        private static readonly Color Lava = new Color(1f, 0.4f, 0.05f);
        private static readonly Color Chrome = new Color(0.55f, 0.95f, 1f);
        private static readonly Color Steel = new Color(0.8f, 0.85f, 0.95f);
        private static readonly Color Ice = new Color(0.6f, 0.9f, 1f);

        private static bool IsNewcomerSig(Signature s) =>
            s == Signature.MagmaLunge || s == Signature.Eruption || s == Signature.TideDash
            || s == Signature.Riptide || s == Signature.PistonPunch || s == Signature.MegatonDrop
            || s == Signature.FrostBolt || s == Signature.GlacierSpikes || s == Signature.SnowmanSlam || s == Signature.ChandelierDrop || s == Signature.Fireball || s == Signature.FireTornado || IsRound2Sig(s) || IsZincSig(s) || IsMegatonSig(s) || IsOwnSig(s);

        private static bool IsNewcomerSuper(Signature s) =>
            s == Signature.VolcanoCrown || s == Signature.ChromeTsunami || s == Signature.SteelStorm || s == Signature.AbsoluteZero || s == Signature.WintersThrone || IsRound2Super(s) || s == Signature.OverclockBarrage;

        /// Fire King's blade is out for these (it moves from his back to his hand).
        private static bool IsFireSig(Signature s) => s == Signature.MagmaLunge || s == Signature.Eruption || s == Signature.VolcanoCrown || s == Signature.FireTornado
            || s == Signature.GoldenLance || s == Signature.RoyalJoust || s == Signature.FlameWave || s == Signature.KnightsRiposte;

        private static string NewcomerName(Signature s) => s switch
        {
            Signature.MagmaLunge => "Magma Lunge",
            Signature.Fireball => "Fireball",
            Signature.Eruption => "Eruption",
            Signature.FireTornado => "Fire Tornado",
            Signature.VolcanoCrown => "Lava River",
            Signature.TideDash => "Tide Dash",
            Signature.Riptide => "Riptide",
            Signature.ChromeTsunami => "Sunken Throne",
            Signature.PistonPunch => "Piston Punch",
            Signature.MegatonDrop => "Megaton Drop",
            Signature.SteelStorm => "Steel Storm",
            Signature.FrostBolt => "Frost Spear",
            Signature.SnowmanSlam => "Polar Bear",
            Signature.WintersThrone => "Winter's Throne",
            Signature.ChandelierDrop => "Chandelier Drop",
            Signature.GlacierSpikes => "Glacier Spikes",
            Signature.AbsoluteZero => "Absolute Zero",
            Signature.SparkPlug => "Spark Plug",
            Signature.RocketFist => "Rocket Fist",
            Signature.OverclockBarrage => "Factory Floor",
            _ => Round2Name(s),
        };

        private static Color NewcomerColor(Signature s) =>
            IsOwnSig(s) ? OwnColor(s) :
            IsGoldSig(s) ? Gold :
            s == Signature.SparkPlug ? GorillaMegatonArms.Static : s == Signature.RocketFist ? GorillaMegatonArms.Vent : s == Signature.OverclockBarrage ? GorillaMegatonArms.Molten :
            s == Signature.MagmaLunge || s == Signature.Eruption || s == Signature.VolcanoCrown || s == Signature.Fireball || s == Signature.FireTornado ? Lava
            : s == Signature.TideDash || s == Signature.Riptide || s == Signature.ChromeTsunami ? Chrome
            : s == Signature.FrostBolt || s == Signature.GlacierSpikes || s == Signature.AbsoluteZero || s == Signature.SnowmanSlam || s == Signature.WintersThrone || s == Signature.ChandelierDrop ? Ice
            : Steel;

        private Vector3 geyserAt;
        private float lastGeyser;
        private GameObject whirl;

        // ----- Start and run -----

        private void StartNewcomer()
        {
            wildPhase = wildCount = 0;
            wildAt = 0f;
            sigHit = false;
            strikeBest = float.NegativeInfinity; strikeFalling = strikeRising = 0; eruptHitAt = -1f;
            wildDir = flat ? Vector3.right * (opponent != null && opponent.transform.position.x < transform.position.x ? -1f : 1f) : ToOpponent;
            switch (activeSig)
            {
                case Signature.MagmaLunge:
                    Begin(new GorillaMove(Clip(moves.runClip, moves.walkClip), 1f));
                    anim.Play(Current.clip, true, 2.6f);
                    Said?.Invoke(this, "MAGMA LUNGE!");
                    break;
                case Signature.Eruption:
                    Begin(new GorillaMove(Clip("SpellCast2", "SwordHeavy", "SwordChop", "HammerSmash", "PowerPunch"), 0.9f));
                    break;
                case Signature.TideDash:
                    Begin(new GorillaMove(Clip(moves.runClip, moves.walkClip), 1f) { passThrough = true, airFrom = -1f, airTo = 2f });
                    anim.Play(Current.clip, true, 3f);
                    break;
                case Signature.Riptide:
                    Begin(new GorillaMove(Clip("Whirlwind", "Spin", "Capoeira", "Taunt"), 1f) { passThrough = true, airFrom = -1f, airTo = 2f });
                    anim.Play(Current.clip, true, 1.6f);
                    whirl = GorillaSuperFx.Twister(transform.position, height * 1.3f, 2.2f);
                    Said?.Invoke(this, "RIPTIDE!");
                    break;
                case Signature.FireTornado:
                    StartFireTornado();
                    break;
                case Signature.PistonPunch:
                    Begin(new GorillaMove(Clip("PowerPunch", "Cross", "Uppercut"), 0.75f));
                    break;
                case Signature.FrostBolt:
                    if (IsQueen) StartFrostSpear();
                    else Begin(new GorillaMove(Clip("SpellCast", "Cross", "Jab", "PowerPunch"), 0.8f));
                    break;
                case Signature.SnowmanSlam:
                    StartSnowman();
                    break;
                case Signature.ChandelierDrop:
                    StartChandelier();
                    break;
                case Signature.Fireball:
                    Begin(new GorillaMove(Clip("SpellCast", "Cross", "Jab", "PowerPunch"), 0.8f));
                    break;
                case Signature.GlacierSpikes:
                    // A downward palm blast (her gown can't kneel for a ground punch).
                    Begin(new GorillaMove(Clip("SpellCast", "PowerPunch", "Cross", "Uppercut"), 0.9f));
                    break;
                case Signature.SawDash: case Signature.BuzzSaw: case Signature.JavelinThrow: case Signature.GoldenLance:
                    StartRound2();
                    break;
                case Signature.SawFrenzy: case Signature.FrisbeeSaws: case Signature.GatlingArms: case Signature.MagnetPull: case Signature.RocketStomp:
                    StartZinc();
                    break;
                case Signature.SparkPlug: case Signature.RocketFist:
                    StartMegaton();
                    break;
                case Signature.FlameWave: case Signature.ChromeWhip: case Signature.MercuryGeyser: case Signature.FrostNova:
                case Signature.Blizzard: case Signature.KnightsRiposte: case Signature.JavelinRain:
                    StartOwn();
                    break;
                default: // Megaton Drop: timed in seconds (see RunMegatonDrop), not by the clip
                    Begin(new GorillaMove(Clip("MegaDrop", "JumpSlam", "JumpAttack", "HammerSmash", moves.slam.clip), 1f) { passThrough = true, solid = true, airFrom = DropCrouch / 6f, airTo = (DropCrouch + DropRise + DropFall) / 6f });
                    moveDuration = 6f; // RunMegatonDrop ends it
                    sigTarget = opponent != null ? opponent.transform.position : transform.position + Forward * 3f;
                    if (Current.clip == "MegaDrop") StartMegaDrop();
                    else anim.Play(Current.clip, false, Mathf.Clamp(anim.Length(Current.clip) / (DropCrouch + DropRise + DropFall + 0.1f), 0.8f, 1.4f)); // faster than ~1.4x and the limbs snap
                    Said?.Invoke(this, "MEGATON DROP!");
                    break;
            }
            moveDuration = activeSig == Signature.MegatonDrop || activeSig == Signature.PistonPunch || activeSig == Signature.Eruption
                || activeSig == Signature.FrostBolt || activeSig == Signature.GlacierSpikes || activeSig == Signature.Fireball
                || activeSig == Signature.BuzzSaw || activeSig == Signature.JavelinThrow ? moveDuration : 30f; // the moving ones end when the special says so
        }

        private void RunNewcomer()
        {
            switch (activeSig)
            {
                case Signature.MagmaLunge: RunMagmaLunge(); break;
                case Signature.Eruption: RunEruption(); break;
                case Signature.TideDash: RunTideDash(); break;
                case Signature.Riptide: RunRiptide(); break;
                case Signature.FireTornado: RunFireTornado(); break;
                case Signature.PistonPunch: RunPistonPunch(); break;
                case Signature.FrostBolt: RunFrostBolt(); break;
                case Signature.SnowmanSlam: RunSnowman(); break;
                case Signature.ChandelierDrop: RunChandelier(); break;
                case Signature.Fireball: RunFireball(); break;
                case Signature.GlacierSpikes: RunEruption(); break; // the same line of bursts, in ice
                case Signature.SawDash: case Signature.BuzzSaw: case Signature.JavelinThrow: case Signature.GoldenLance: RunRound2(); break;
                case Signature.SawFrenzy: case Signature.FrisbeeSaws: case Signature.GatlingArms: case Signature.MagnetPull: case Signature.RocketStomp: RunZinc(); break;
                case Signature.SparkPlug: case Signature.RocketFist: RunMegaton(); break;
                case Signature.FlameWave: case Signature.ChromeWhip: case Signature.MercuryGeyser: case Signature.FrostNova:
                case Signature.Blizzard: case Signature.KnightsRiposte: case Signature.JavelinRain: RunOwn(); break;
                default: RunMegatonDrop(); break;
            }
        }

        private void NewcomerCleanup()
        {
            if (whirl != null) Destroy(whirl);
            whirl = null;
            DropTornado();
            Round2Cleanup();
            MegatonCleanup();
            OwnCleanup();
            QueenCleanup();
        }

        /// A clean hit from a special: damage, a little meter back, a short freeze.
        private float SpecialHit(float damage, bool big, float freeze)
        {
            float dealt = opponent.TakeHit(damage * Strength * power, big, 0.3f, transform.position, special: true);
            GainForHit(opponent, dealt, 0.5f);
            Hitstop(freeze);
            opponent.Hitstop(freeze);
            return dealt;
        }

        private bool OpponentHittable => opponent != null && !opponent.IsKO && !opponent.Helpless && !(opponent.IsAirborne && !opponent.LowJump);

        // ----- Fire King -----

        /// A ball of fire thrown from his free hand. It flies at them; ducking or jumping gets out of the way.
        private float strikeBest, eruptHitAt = -1f;
        private int strikeFalling, strikeRising;

        /// True on the frame the strike really lands: when the bone has reached as far toward them as it
        /// goes (or, with down, as low as it goes) and starts to come back. The clip decides, not a fixed time.
        private bool StrikeLands(string bone, bool down, float notBefore = 0.15f, float latest = 0.85f)
        {
            float p = Progress;
            if (Current.clip == "SpellCast") return p >= 0.45f; // the two-handed push is fully out here
            var b = Bone(bone);
            if (b == null) return p >= Current.hitAt;
            Vector3 dir = wildDir; dir.y = 0f; dir.Normalize();
            float v = down ? -b.position.y : Vector3.Dot(b.position - transform.position, dir);
            if (p <= notBefore) { strikeBest = v; return false; } // only the strike itself counts, not the wind-up
            if (v > strikeBest + 0.002f) { strikeBest = v; strikeFalling = 0; strikeRising++; }
            else strikeFalling++;
            return (strikeRising >= 2 && strikeFalling >= 2) || p >= latest;
        }

        private void RunFireball()
        {
            float p = Progress;
            TurnToward(ToOpponent);
            if (wildPhase == 0 && StrikeLands("RightHand", false))
            {
                wildPhase = 1;
                var hand = Bone("RightHand") ?? Bone("LeftHand"); // Cross throws the right hand
                Vector3 from = hand != null ? hand.position : transform.position + Vector3.up * height * 0.6f;
                from += wildDir * 0.3f * scale;
                Vector3 chestHigh = opponent.transform.position + Vector3.up * opponent.height * 0.6f;
                Vector3 dir = chestHigh - from; if (flat) dir.z = 0f;
                GorillaFireball.Throw(this, from, dir.normalized, scale);
                Said?.Invoke(this, "FIREBALL!");
            }
            if (p >= 1f) EndWild();
        }

        /// A fireball reached somebody. Called by GorillaFireball. True when it hit (and should go out).
        public bool FireballReached(GorillaFighter who, Vector3 at)
        {
            if (who != opponent || who.IsKO || who.IsDown || who.IsDucking || (who.IsAirborne && !who.LowJump) || (who.jumping && !who.LowJump)) return false;
            float dealt = who.TakeHit(10f * Strength * power, true, 0f, transform.position, special: true);
            GainForHit(opponent, dealt, 0.5f);
            if (!who.lastBlocked && !who.IsKO)
            {
                if (who.Burn(3f * power)) Said?.Invoke(this, (who.displayName ?? "THEY").ToUpper() + " IS ON FIRE!");
                who.burnUntil = GorillaClock.time + 2f; // the flames on them keep burning for a couple of seconds
                Vector3 push = who.transform.position - transform.position; push.y = 0f;
                who.Knockback(push.sqrMagnitude > 1e-4f ? push.normalized : Forward, 4f);
            }
            WildHit?.Invoke(at, 1);
            Hitstop(0.06f);
            return true;
        }

        // ----- Winning -----

        private int celebrateStep = -1;
        private string celebrateClip;

        /// Each fighter's victory routine: one-shot moves in order, then they stand proud (no looping laugh-and-throw).
        private string[] VictoryRoutine() => fighterId switch
        {
            "megaton" => new[] { "Flex", "Taunt" },
            "fireking" => new[] { "SwordPowerUp", "Flex" },
            "icequeen" => new[] { "Taunt", "Flex" },
            "chromesea" => new[] { "Backflip", "Taunt" },
            "warrior" => new[] { "SwordPowerUp" },
            "hedgehog" => new[] { "Backflip", "Taunt" },
            "dino" => new[] { "RoarMutant", "Taunt" },
            "metalzinc" => new[] { "Flex", "Taunt" },
            "siraurelius" => new[] { "SwordPowerUp", "Flex" },
            _ => human ? new[] { "Flex", "Taunt" } : new[] { "Victory", "Flex" },
        };

        private void Celebrate()
        {
            var routine = VictoryRoutine();
            if (celebrateStep < 0) { celebrateStep = 0; celebrateClip = null; }
            // Turn to the crowd (the camera) to show off.
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 toCam = cam.transform.position - transform.position; toCam.y = 0f;
                if (toCam.sqrMagnitude > 1e-4f)
                {
                    // Turn round smoothly, not in one snap.
                    Vector3 want = Vector3.Lerp(ToOpponent, toCam.normalized, 0.7f).normalized;
                    TurnToward(Vector3.Slerp(Forward, want, Mathf.Clamp01(3f * Time.deltaTime)).normalized);
                }
            }
            bool done = celebrateClip != null && anim.CurrentClip == celebrateClip && anim.Progress >= 0.97f;
            if (celebrateClip == null || done || anim.CurrentClip != celebrateClip)
            {
                if (celebrateClip != null) celebrateStep++;
                while (celebrateStep < routine.Length && (!anim.Has(routine[celebrateStep]) || (human && routine[celebrateStep].StartsWith("Roar"))))
                    celebrateStep++;
                if (celebrateStep < routine.Length)
                {
                    celebrateClip = routine[celebrateStep];
                    // Flex is long: quicker, so the routine moves on.
                    anim.Play(celebrateClip, false, celebrateClip == "Flex" ? 1.5f : 0.95f);
                    if (fighterId == "fireking" && celebrateClip == "SwordPowerUp")
                    {
                        GorillaSuperFx.Aura(transform, height, Lava, 2.2f);
                        Destroy(GorillaStage.Flames(transform, Vector3.up * 0.1f, new Vector3(1.2f, 0.1f, 1.2f), 120f, 0.6f).gameObject, 2.5f);
                    }
                }
                else if (anim.CurrentClip != moves.idleClip)
                {
                    celebrateClip = moves.idleClip;
                    anim.Play(moves.idleClip, true, 1f, restart: false);
                    celebrateStep = routine.Length + 1;
                }
            }
        }

        /// For the knockout finishers (GorillaFinisher): the winner swings into the finishing blow.
        public void FinisherMove(float speed, params string[] clips)
        {
            if (IsKO || anim == null) return;
            string c = Clip(clips);
            if (string.IsNullOrEmpty(c) || !anim.Has(c)) return;
            Begin(new GorillaMove(c, speed), aim: false);
        }

        /// For the knocked-out opponent in a LIGHTS OUT movie: FinisherMove skips anyone at zero health, so this plays
        /// the clip straight on the animator (loops the standing ones: dizzy, walk, run, idle).
        public void VictimMove(float speed, params string[] clips)
        {
            if (anim == null) return;
            string c = Clip(clips);
            if (string.IsNullOrEmpty(c) || !anim.Has(c)) return;
            bool loop = c == "Dizzy" || c == "Walk" || c == "Run" || c == "Idle" || c == moves.idleClip;
            anim.Play(c, loop, speed, true, 0.12f);
        }

        /// For the knockout finishers (GorillaFinisher).
        public void Announce(string words) => Said?.Invoke(this, words);
        /// Holds the pose exactly as it is (frozen solid), or lets it move again.
        /// Puts a drawn hammer on his back (Jacke's tommy gun needs both hands).
        public void Holster() { if (HammerDrawn) SetHammer(true, false); }

        public void HoldPose(bool on) { if (anim != null) anim.enabled = !on; }

        /// Run in, then one big burning cut. They catch fire.
        private void RunMagmaLunge()
        {
            if (wildPhase == 0)
            {
                if (!RushIn(11f, 0.45f * scale, 1.4f)) return;
                wildPhase = 1;
                wildAt = moveElapsed;
                anim.Play(Clip("SwordHeavy", "SwordOutward", "SwordChop", "Cross"), false, 1.4f);
                return;
            }
            float t = moveElapsed - wildAt;
            TurnToward(ToOpponent);
            if (!sigHit && t >= 0.22f)
            {
                sigHit = true;
                Vector3 at = ChestOf(opponent);
                if (!opponent.IsKO && Distance <= Gap + 0.9f * scale)
                {
                    SpecialHit(12f, true, 0.12f);
                    if (!opponent.lastBlocked && !opponent.IsKO)
                    {
                        if (opponent.Burn(4f * power)) Said?.Invoke(this, (opponent.displayName ?? "THEY").ToUpper() + " IS ON FIRE!");
                        opponent.Knockback(ToOpponent, 6f);
                    }
                    GorillaSuperFx.Flash(at, Lava, 0.9f);
                    GorillaSlash.At(at, 1.4f * scale, 3, Lava);
                    WildHit?.Invoke(at, 1);
                }
            }
            if (t >= 0.6f) EndWild();
        }

        /// Fire King: the sword goes into the floor and lava geysers burst out one after another, racing at them.
        /// Ice Queen (Glacier Spikes): her fist hits the floor and ice spikes burst out the same way, and freeze them.
        private void RunEruption()
        {
            float p = Progress;
            TurnToward(ToOpponent);
            if (wildPhase == 0)
            {
                // Fire when the blade (or her fist) actually reaches the floor, and hold it there.
                bool kneel = Current.clip == "SpellCast2"; // raises the arm first, then slams the floor at about 0.7
                if (!StrikeLands(IceSig ? "RightHand" : (Bone("SwordTip") != null ? "SwordTip" : "RightHand"), !IceSig, kneel ? 0.45f : 0.2f, kneel ? 0.8f : 0.85f)) return;
                wildPhase = 1;
                wildAt = moveElapsed;
                // Aim where they are now, not where they were when he started (they may have crossed over).
                wildDir = ToOpponent;
                var tip = Bone(IceSig ? "RightHand" : "SwordTip") ?? Bone("RightHand");
                geyserAt = tip != null ? tip.position + wildDir * 0.3f * scale : transform.position + Forward * (Radius + 0.4f * scale);
                geyserAt.y = 0f;
                lastGeyser = -1f;
                Pounded?.Invoke(this);
                Said?.Invoke(this, IceSig ? "GLACIER SPIKES!" : "ERUPTION!");
                anim.Paused = true; // holds the blade in the floor
                moveDuration = 30f;
                return;
            }
            float t = moveElapsed - wildAt;
            Vector3 dir = wildDir; dir.y = 0f; dir.Normalize();
            // A new geyser every 0.11 s, about 0.85 m further each time.
            if (t - lastGeyser >= 0.11f && !sigHit)
            {
                lastGeyser = t;
                geyserAt += dir * 0.85f;
                geyserAt = ClampToArena(geyserAt);
                Burst(geyserAt, 1f);
                Vector3 them = opponent.transform.position; them.y = 0f;
                // Anyone standing between him and the newest geyser is caught too: up close the first geyser
                // already bursts past them, and the fire used to go off behind them.
                Along(transform.position, dir, out float along, out float off);
                Vector3 reached = geyserAt - transform.position; reached.y = 0f;
                bool onPath = along > 0f && along <= Vector3.Dot(reached, dir) + opponent.Radius && off < opponent.Radius + 0.6f;
                if (OpponentHittable && (onPath || Vector3.Distance(them, geyserAt) < opponent.Radius + 0.6f))
                {
                    sigHit = true;
                    Burst(them, 1.6f);
                    SpecialHit(15f, true, 0.14f);
                    if (!opponent.lastBlocked && !opponent.IsKO)
                    {
                        opponent.popSpeed = Mathf.Max(opponent.popSpeed, 4.5f); // thrown up by the blast
                        if (IceSig) opponent.Freeze(1.6f); else opponent.Burn(5f * power);
                    }
                    WildHit?.Invoke(them + Vector3.up, 1);
                }
            }
            if (sigHit && eruptHitAt < 0f) eruptHitAt = t;
            if (sigHit)
            {
                // Hold the slam a beat, then let the recording carry him back up out of it (no spring to guard).
                if (t - eruptHitAt < 0.3f) return;
                anim.Paused = false;
                if (anim.Progress >= 0.97f || t - eruptHitAt > 2.5f) EndWild();
                return;
            }
            if (t > 1.3f || Vector3.Distance(transform.position, geyserAt) > 9f * scale)
            {
                anim.Paused = false;
                Missed();
            }
        }

        /// A burst of lava out of the floor: a ring, a flash and flames for a moment.
        private void Geyser(Vector3 at, float size)
        {
            at.y = 0.03f;
            float wide = size * Mathf.Max(1f, scale * 0.8f);
            // A glowing pool of heat where it breaks through, a burst of light, and a real column of fire and smoke.
            GorillaSuperFx.Patch(at, new Color(1f, 0.45f, 0.08f, 0.55f), 0.45f * wide, 0.6f);
            GorillaSuperFx.Flash(at + Vector3.up * 0.4f * size, new Color(1f, 0.55f, 0.1f), 0.6f * size, 0.3f);
            GorillaSuperFx.Plume(at, 3f * size, 0.75f * size, 0.75f);
            var fire = GorillaStage.Flames(null, at, new Vector3(0.3f, 0.6f, 0.3f) * size, 90f, 0.5f * size);
            if (fire != null) Destroy(fire.gameObject, 0.7f);
        }

        // ----- Chrome Sea -----

        /// Straight through them, low and fast, hitting on the way past.
        private void RunTideDash()
        {
            Vector3 dir = wildDir;
            Slide(dir * 12f * Dt);
            if (body != null) body.rotation = Quaternion.LookRotation(dir);
            if (GorillaClock.frame % 3 == 0) GorillaSuperFx.Streak(transform.position + Vector3.up * 0.3f, transform.position + Vector3.up * 0.3f - dir * 1.2f, NewcomerColor(activeSig), 0.25f, 0.25f);
            Vector3 d = opponent.transform.position - transform.position; d.y = 0f;
            if (wildCount < 2 && OpponentHittable && d.magnitude < Gap + 0.35f && GorillaClock.time - lastGeyser > 0.12f)
            {
                lastGeyser = GorillaClock.time;
                wildCount++;
                sigHit = true;
                SpecialHit(wildCount == 1 ? 5f : 7f, wildCount == 2, 0.06f);
                if (wildCount == 2 && !opponent.lastBlocked) opponent.Knockback(Vector3.Cross(Vector3.up, dir).normalized * (flat ? 0f : 1f) + dir * 0.6f, 6f);
                GorillaSuperFx.Flash(ChestOf(opponent), NewcomerColor(activeSig), 0.7f);
                WildHit?.Invoke(ChestOf(opponent), wildCount);
            }
            bool past = Vector3.Dot(d, dir) < -(Gap + 1.2f);
            bool wall = Mathf.Abs(transform.position.x) >= arenaHalfWidth - 0.05f && transform.position.x * dir.x > 0f;
            if (past || wall || moveElapsed > 1.1f)
            {
                if (!sigHit) { Missed(); return; }
                EndWild();
            }
        }

        /// A whirlpool round her: it drags them in and hits every quarter second, then throws them out.
        private void RunRiptide()
        {
            if (body != null) body.Rotate(0f, 720f * Dt, 0f, Space.World);
            if (whirl != null) whirl.transform.position = transform.position;
            Vector3 d = transform.position - opponent.transform.position; d.y = 0f;
            float far = d.magnitude;
            bool caught = OpponentHittable && far < 4.2f * Mathf.Max(1f, scale);
            if (caught && far > Gap + 0.2f) opponent.Slide(d.normalized * Mathf.Min(far - Gap - 0.2f, 3.2f * Dt), true);
            if (caught && far < Gap + 0.7f && moveElapsed - wildAt >= 0.25f)
            {
                wildAt = moveElapsed;
                wildCount++;
                sigHit = true;
                float dealt = SpecialHit(2.6f, false, 0.03f);
                if (dealt > 0f) GorillaSuperFx.Flash(ChestOf(opponent), Chrome, 0.5f, 0.2f);
                WildHit?.Invoke(ChestOf(opponent), wildCount);
            }
            if (moveElapsed < 1.8f) return;
            if (sigHit && OpponentHittable)
            {
                SpecialHit(6f, true, 0.12f);
                if (!opponent.lastBlocked) opponent.Knockback(-d.normalized, 9f);
            }
            if (!sigHit) { Missed(); return; }
            EndWild();
        }

        // ----- Megaton -----

        /// Wind up a steel arm, then a shockwave flies straight ahead along the floor.
        private void RunPistonPunch()
        {
            float p = Progress;
            TurnToward(ToOpponent);
            var fist = Bone("RightHand");
            if (wildPhase == 0)
            {
                if (fist != null && GorillaClock.frame % 4 == 0) GorillaSuperFx.Flash(fist.position, Steel, 0.25f + 0.4f * p, 0.12f);
                if (p < Current.hitAt) return;
                wildPhase = 1;
                Vector3 from = fist != null ? fist.position : transform.position + Vector3.up * height * 0.6f;
                Vector3 dir = wildDir; dir.y = 0f; dir.Normalize();
                Vector3 to = from + dir * 7f * Mathf.Max(1f, scale * 0.6f);
                GorillaSuperFx.Streak(from, to, Steel, 0.5f * Mathf.Max(1f, scale * 0.6f), 0.3f);
                GorillaSuperFx.Ring(from, Steel, 0.6f, 0.3f, dir);
                Said?.Invoke(this, "PISTON PUNCH!");
                // Anyone in front, on the floor, within 7 m is hit.
                Vector3 d = opponent.transform.position - transform.position; d.y = 0f;
                float along = Vector3.Dot(d, dir), off = (d - dir * along).magnitude;
                if (OpponentHittable && along > 0f && along < 7.5f * Mathf.Max(1f, scale * 0.6f) && off < opponent.Radius + 0.5f)
                {
                    sigHit = true;
                    SpecialHit(13f, true, 0.13f);
                    if (!opponent.lastBlocked) opponent.Knockback(dir, 11f);
                    GorillaSuperFx.Flash(ChestOf(opponent), Color.white, 0.9f);
                    WildHit?.Invoke(ChestOf(opponent), 1);
                }
            }
            if (p >= 1f) EndWild();
        }

        // Megaton Drop timing in seconds. A real body: a deep crouch to load, a fast launch, a short hang,
        // then gravity pulls him down faster than he went up. He tips over his shoulder from the hips (not
        // from the feet like a plank), lands with a hit-pause, lies there a beat, and gets up with the real
        // get-up motion instead of swinging back upright.
        private const float DropCrouch = 0.3f, DropRise = 0.5f, DropFall = 0.34f, DropLie = 0.45f, DropRiseUp = 0.6f;

        private const float MegaDropSpeed = 1.15f;
        /// Megaton Drop's extra height (metres at the top) and the part of the leap it's added over.
        private const float MegaExtraHigh = 1.6f, MegaHighFrom = 0.2f, MegaHighTo = 0.48f;
        /// Jacke Nelson's Sky Pound only (not anyone else who uses Sky Pound): an even bigger extra arc.
        private const float JackeExtraHigh = 2.8f, JackeSkyPeak = 5.2f;
        private bool JackeSkyPound => activeSig == Signature.SkyPound && fighterId == "gorilla";
        private Vector3 dropFrom, dropHips, dropDir;
        private float dropShift, dropK;

        private Vector3 DropFacing()
        {
            Vector3 f = ToOpponent; f.y = 0f;
            return f.sqrMagnitude < 1e-4f ? Forward : f.normalized;
        }

        /// Megaton Drop on the recorded leap: the body goes where the recording takes it and the root rides along
        /// under it (no foot slide, no jump back at the end). The extra distance to reach them is covered while
        /// he's in the air, and the hit lands on the frame his fists reach the floor.
        private void StartMegaDrop()
        {
            // The motion-captured leap and two-fist slam: the recording carries the body (see RunMegaDrop).
            anim.Play(Current.clip, false, MegaDropSpeed);
            moveDuration = anim.Duration(Current.clip, MegaDropSpeed);
            Current.airFrom = 0.22f; Current.airTo = 0.5f;
            dropFrom = transform.position;
            dropHips = HipsOffset(this);
            // The leap travels about 1.7 m by itself; whatever else it takes to reach them happens in the air.
            dropShift = opponent != null ? Mathf.Clamp(Distance - (Gap + 0.1f * scale) - 0.7f * scale, -0.6f * scale, 4f * scale) : 0f; // lands with his fists on them
            dropK = 0f;
            dropDir = DropFacing();
            strikeBest = float.NegativeInfinity; strikeFalling = strikeRising = 0;
        }

        private void RunMegaDrop()
        {
            float p = Progress;
            // The extra distance only moves while both feet are off the floor, so planted feet never slide.
            var lf = Bone("LeftFoot"); var rf = Bone("RightFoot");
            bool off = lf != null && rf != null && Mathf.Min(lf.position.y, rf.position.y) - transform.position.y > 0.14f * scale;
            if (off && !sigHit) dropK = Mathf.Min(1f, dropK + Dt / Mathf.Max(0.2f, moveDuration * 0.16f));
            RideAlong(this, dropFrom + dropDir * dropShift * Mathf.SmoothStep(0f, 1f, dropK), dropHips);
            if ((activeSig == Signature.MegatonDrop || JackeSkyPound) && body != null)
            {
                // Megaton goes much higher than the recording: an extra arc on top of the leap, back to the
                // recording's own height before his fists come down (Preston asked for a higher jump).
                float a = Mathf.InverseLerp(MegaHighFrom, MegaHighTo, p);
                // Jacke Nelson's Sky Pound on the same leap goes higher still: he's a gorilla (Preston asked).
                float extra = JackeSkyPound ? JackeExtraHigh : MegaExtraHigh;
                if (a > 0f && a < 1f) body.localPosition += Vector3.up * extra * Mathf.Max(1f, scale * 0.8f) * Mathf.Sin(a * Mathf.PI);
            }
            if (!sigHit)
            {
                if (!StrikeLands("RightHand", true, 0.35f, 0.75f)) return;
                sigHit = true;
                var l = Bone("LeftHand"); var r = Bone("RightHand");
                Vector3 at = l != null && r != null ? (l.position + r.position) * 0.5f : transform.position + dropDir * Radius;
                at.y = 0f;
                DropImpact(at);
                return;
            }
            if (p >= 1f) EndMegaDrop();
        }

        private void EndMegaDrop()
        {
            var hips = Bone("Hips");
            Vector3 hipsWas = hips != null ? hips.position : transform.position;
            Quaternion turn = body != null ? body.rotation : Quaternion.identity;
            Vector3 flatHips = new Vector3(hipsWas.x, transform.position.y, hipsWas.z);
            EndWild();
            transform.position = ClampToArena(flatHips);
            Settle(this, hipsWas, turn); // the body eases from where the recording left it onto the root
        }

        /// The landing: a hit-pause, the arena shakes, rubble flies, and it hurts if they're close.
        private void DropImpact(Vector3 at)
        {
            Hitstop(0.12f);
            Pounded?.Invoke(this);
            Stomped?.Invoke(this, new Vector3(at.x, 0f, at.z), true);
            for (int i = 0; i < 9; i++)
                GorillaSuperRubble.Throw(at + UnityEngine.Random.insideUnitSphere * 0.4f + Vector3.up * 0.15f, UnityEngine.Random.Range(0.05f, 0.12f),
                    new Vector3(UnityEngine.Random.Range(-2.5f, 2.5f), UnityEngine.Random.Range(3f, 6f), UnityEngine.Random.Range(-2.5f, 2.5f)));
            Vector3 them = opponent != null ? opponent.transform.position : at; them.y = 0f;
            if (opponent != null && !opponent.IsKO && Vector3.Distance(them, at) <= 2.2f * Mathf.Max(1f, scale * 0.7f) && !(opponent.IsAirborne && !opponent.LowJump) && !opponent.IsDown)
            {
                SpecialHit(19f, true, 0.16f);
                opponent.Hitstop(0.12f);
                Vector3 shove = them - at; shove.y = 0f;
                shove = shove.sqrMagnitude > 1e-4f ? shove.normalized : DropFacing();
                if (!opponent.lastBlocked && !opponent.IsKO) opponent.popSpeed = Mathf.Max(opponent.popSpeed, 3.5f);
                if (!opponent.IsKO) opponent.Knockback(shove, opponent.lastBlocked ? 3.5f : 7f); // even a block gets driven back
            }
        }

        private void RunMegatonDrop()
        {
            if (Current.clip == "MegaDrop") { RunMegaDrop(); return; }
            float t = moveElapsed;
            Vector3 face = ToOpponent; face.y = 0f;
            if (face.sqrMagnitude < 1e-4f) face = Forward;
            face.Normalize();
            float peak = 2.4f * Mathf.Max(1f, scale * 0.8f);
            float hipH = height * 0.52f, lowHip = height * 0.3f; // lying, his hips stay above the floor
            if (!sigHit)
            {
                if (t < DropCrouch)
                {
                    // Load up: sink into the legs.
                    DropPose(face, 0f, 0f, 0f, hipH); // the clip bends his knees; the body stays on its feet
                    sigStart = transform.position;
                    return;
                }
                float air = t - DropCrouch;
                float y, tip = 0f, turn;
                if (air < DropRise)
                {
                    float u = air / DropRise;
                    y = peak * (1f - (1f - u) * (1f - u)); // fast off the floor, slowing at the top
                    turn = Mathf.SmoothStep(0f, 1f, u);
                    tip = 0.25f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, u)); // starts to lean over the shoulder at the top
                }
                else
                {
                    float v = Mathf.Clamp01((air - DropRise) / DropFall);
                    y = peak * (1f - v * v);               // gravity: faster and faster
                    turn = 1f;
                    tip = 0.25f + 0.75f * Mathf.SmoothStep(0f, 1f, v); // falls over the shoulder as he comes down
                }
                if (opponent != null && air < DropRise + DropFall * 0.6f)
                    sigTarget = Vector3.Lerp(sigTarget, opponent.transform.position, Dt * 3f);
                float k = Mathf.Clamp01(air / (DropRise + DropFall));
                Vector3 goal = sigTarget - face * (Gap + 0.35f * scale);
                Vector3 flat = Vector3.Lerp(sigStart, goal, Mathf.SmoothStep(0f, 1f, k));
                transform.position = new Vector3(Mathf.Clamp(flat.x, -arenaHalfWidth, arenaHalfWidth), 0f, Mathf.Clamp(flat.z, -arenaHalfWidth, arenaHalfWidth));
                DropPose(face, turn, 80f * tip, y - (hipH - lowHip) * tip, hipH);
                if (air < DropRise + DropFall) return;

                sigHit = true;
                wildAt = t;
                anim.Paused = true;
                DropImpact(transform.position + face * Radius);
                return;
            }
            float d = t - wildAt;
            if (d < DropLie)
            {
                // The impact bounces him a touch, then he settles (never into the floor).
                float bounce = d < 0.16f ? Mathf.Sin(d / 0.16f * Mathf.PI) * 0.05f * height : 0f;
                DropPose(face, 1f, 80f, -(hipH - lowHip) + bounce, hipH);
                return;
            }
            // He pushes himself up off the floor and blends back into his guard.
            if (anim.Paused)
            {
                anim.Paused = false;
                string guard = anim.Has(moves.guardClip) ? moves.guardClip : anim.Has(moves.idleClip) ? moves.idleClip : "Idle";
                anim.Play(guard, true, 1f, true, DropRiseUp * 0.9f);
            }
            float r = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - DropLie) / DropRiseUp));
            DropPose(face, 1f - r, 80f * (1f - r), -(hipH - lowHip) * (1f - r), hipH);
            if (d >= DropLie + DropRiseUp) EndWild();
        }

        /// Turns him side-on (turn 0 to 1) and tips him over his right shoulder by tilt degrees, pivoting
        /// round his hips, with his hips raised by y (metres; below zero sinks them).
        private void DropPose(Vector3 face, float turn, float tilt, float y, float hipH)
        {
            if (body == null) return;
            Quaternion r = Quaternion.LookRotation(face) * Quaternion.Euler(0f, -90f * turn, 0f) * Quaternion.Euler(0f, 0f, -tilt);
            body.rotation = r;
            Vector3 pivot = Vector3.up * hipH;
            body.position = transform.position + Vector3.up * y + pivot - r * Quaternion.Inverse(Quaternion.LookRotation(face) * Quaternion.Euler(0f, -90f * turn, 0f)) * pivot;
        }

        // ----- Supers (after the power-up and the rush, the other fighter is held: see GorillaFighterSuper) -----

        private void RunNewcomerSuper()
        {
            switch (activeSig)
            {
                case Signature.VolcanoCrown: RunLavaRiverSuper(); break; // (RunVolcanoCrown kept, unused)
                case Signature.ChromeTsunami: RunSunkenThroneSuper(); break; // (RunChromeTsunami kept, unused)
                case Signature.AbsoluteZero: RunAbsoluteZero(); break;
                case Signature.WintersThrone: RunWintersThrone(); break;
                case Signature.RoyalJoust: RunRoyalJoust(); break;
                case Signature.OverclockBarrage: RunFactorySuper(); break; // (RunOverclockBarrage kept, unused)
                case Signature.SawStorm: RunNightTrainSuper(); break; // Metal Zinc (Saw Storm itself kept, unused)
                default: RunSteelStorm(); break; // Steel Storm
            }
        }

        /// Fire King: a rising cut throws them up, three geysers burst under them, then he leaps and cuts them down.
        private void RunVolcanoCrown()
        {
            if (ShowingOff()) return;
            float t = moveElapsed - wildAt;
            Vector3 under = superBase;
            const float top = 3.2f;
            if (wildPhase == 3)
            {
                if (Fresh()) anim.Play(Clip("Uppercut", "SwordHeavy", "PowerPunch"), false, 1.3f);
                HoldAt(under, Mathf.Lerp(0f, 0.5f, t / 0.3f), Quaternion.LookRotation(-wildDir));
                SuperFocus = under + Vector3.up * 1.4f;
                SuperDistance = 6f;
                if (t < 0.3f) return;
                WildDamage(4f, ChestOf(opponent));
                GorillaSlash.At(ChestOf(opponent), 1.6f, 3, Lava);
                opponent.anim.Play(opponent.anim.Has("KnockDown") ? "KnockDown" : "HitHead", false, 0.5f);
                if (opponent.pose != null) opponent.pose.free = true;
                wildPhase = 4;
                wildAt = moveElapsed;
                return;
            }
            if (wildPhase == 4)
            {
                // Up they go, and the floor under them erupts three times.
                float k = Mathf.Clamp01(t / 0.5f);
                HoldAt(under, Mathf.Lerp(0.5f, top, 1f - (1f - k) * (1f - k)), Tumble(t * 300f));
                SuperFocus = under + Vector3.up * 2.2f;
                SuperDistance = 8f;
                int bursts = Mathf.FloorToInt(t / 0.35f);
                if (bursts > wildCount - 1 && wildCount < 4)
                {
                    Geyser(under, 1.8f);
                    WildDamage(3f, opponent.transform.position);
                }
                if (t < 1.2f) return;
                wildPhase = 5;
                wildAt = moveElapsed;
                anim.Play(Clip("SwordChop", "SwordHeavy", "HammerSmash"), false, 1f);
                SuperSlowMo?.Invoke(0.3f, 0.45f);
                return;
            }
            if (wildPhase == 5)
            {
                // He leaps up beside them, blade over his head...
                float k = Mathf.Clamp01(t / 0.45f);
                Lift(Mathf.Lerp(0f, top - 0.6f, 1f - (1f - k) * (1f - k)));
                HoldAt(under, top, Tumble(360f + t * 200f));
                Slide(wildDir * Mathf.Max(0f, Vector3.Dot(under - wildDir * (Gap + 0.2f) - transform.position, wildDir)) * Dt * 4f);
                SuperFocus = under + Vector3.up * top * 0.8f;
                if (t < 0.45f) return;
                GorillaSlash.At(opponent.transform.position, 2f, 3, Lava);
                wildPhase = 6;
                wildAt = moveElapsed;
                return;
            }
            if (wildPhase == 6)
            {
                // ...and both come down into a pool of lava.
                float k = Mathf.Clamp01(t / 0.28f);
                float y = Mathf.Lerp(top, 0f, k * k);
                HoldAt(under, y, OnBack);
                Lift(Mathf.Max(0f, y - 0.6f));
                if (k < 1f) return;
                Impact(under, 2.2f);
                Geyser(under, 2.4f);
                var victim = opponent;
                Finish(17f);
                if (!victim.IsKO) victim.Burn(4f * power);
            }
        }

        /// Chrome Sea: a spinning orb of liquid chrome holds them in the air, then a wave throws them into the wall.
        private void RunChromeTsunami()
        {
            if (ShowingOff()) return;
            float t = moveElapsed - wildAt;
            Vector3 under = superBase;
            if (wildPhase == 3)
            {
                // The orb: they spin in the air in front of her, hit again and again.
                if (Fresh())
                {
                    anim.Play(Clip("Whirlwind", "Spin", "Capoeira", "Taunt"), true, 1.3f);
                    twister = GorillaSuperFx.Twister(under, 3f, 2.4f);
                    if (opponent.pose != null) opponent.pose.free = true;
                }
                HoldAt(under, Mathf.Lerp(0f, 1.6f, t / 0.4f), Quaternion.LookRotation(-wildDir) * Quaternion.Euler(0f, t * 540f, 0f));
                Lift(Mathf.Lerp(0f, 0.8f, t / 0.5f));
                SuperFocus = under + Vector3.up * 1.6f;
                SuperDistance = 7f;
                SuperYaw = Mathf.Lerp(0f, 20f, t / 1.4f);
                if (Mathf.FloorToInt(t / 0.22f) > wildCount && wildCount < 6)
                {
                    WildDamage(1.6f, opponent.transform.position + Vector3.up * 0.3f);
                    GorillaSuperFx.Flash(opponent.transform.position + Vector3.up * 0.3f, Chrome, 0.6f, 0.2f);
                }
                if (t < 1.4f) return;
                wildPhase = 4;
                wildAt = moveElapsed;
                superLift = 0f;
                anim.Play(Clip("PowerPunch", "Cross", "Uppercut"), false, 1.2f);
                Said?.Invoke(this, "CHROME TSUNAMI!");
                return;
            }
            if (wildPhase == 4)
            {
                // The wave: carried along to the wall.
                Vector3 wallSpot = ClampToArena(under + wildDir * 30f);
                float k = Mathf.Clamp01(t / 0.7f);
                Vector3 at = Vector3.Lerp(under, wallSpot, k * k);
                HoldAt(at, Mathf.Lerp(1.6f, 0.8f, k), Tumble(t * 500f));
                if (twister != null) twister.transform.position = new Vector3(at.x, 0f, at.z);
                if (GorillaClock.frame % 2 == 0) GorillaSuperFx.Ring(new Vector3(at.x, 0.05f, at.z), Chrome, 1.4f, 0.4f);
                Lift(Mathf.Lerp(0.8f, 0f, k));
                SuperFocus = Vector3.Lerp(transform.position, at, 0.6f) + Vector3.up * 1.2f;
                SuperDistance = 8f + Vector3.Distance(transform.position, at) * 0.4f;
                if (k < 1f) return;
                superBase = at;
                Impact(at, 1.8f);
                Finish(16f);
            }
        }

        /// Megaton: a blur of steel punches, a rocket uppercut, then he jumps up and hammers them back down.
        private void RunSteelStorm()
        {
            if (ShowingOff()) return;
            float t = moveElapsed - wildAt;
            Vector3 under = superBase;
            const float apex = 5f;
            if (wildPhase == 3)
            {
                // Eight punches in 1.2 seconds, left, right, left...
                if (Fresh2()) wildCount = 0;
                HoldAt(under, 0.15f, Quaternion.LookRotation(-wildDir));
                SuperFocus = under + Vector3.up * 1.5f;
                SuperDistance = 6.2f;
                int n = Mathf.FloorToInt(t / 0.15f);
                if (n > wildCount - 1 && wildCount < 8)
                {
                    anim.Play(wildCount % 2 == 0 ? Clip("Jab", "Cross") : Clip("Cross", "Jab"), false, 2.4f);
                    var fist = Bone(wildCount % 2 == 0 ? "LeftHand" : "RightHand");
                    Vector3 at = ChestOf(opponent);
                    WildDamage(1.2f, at);
                    GorillaSuperFx.Flash(fist != null ? Vector3.Lerp(fist.position, at, 0.6f) : at, Steel, 0.6f, 0.15f);
                    if (activeSig == Signature.SawStorm)
                    {
                        // The saws bite: a warm spark glow and three glints.
                        GorillaSlash.At(at, 1.15f * scale, 3, new Color(1f, 0.75f, 0.3f));
                        GorillaSuperFx.Flash(at, new Color(1f, 0.62f, 0.22f), 0.5f * scale, 0.12f);
                    }
                    opponent.anim.Play(opponent.anim.Has(wildCount % 2 == 0 ? "HitHead" : "HitStomach") ? (wildCount % 2 == 0 ? "HitHead" : "HitStomach") : "Idle", false, 1.6f);
                }
                if (t < 1.25f) return;
                wildPhase = 4;
                wildAt = moveElapsed;
                anim.Play(Clip("Uppercut", "PowerPunch"), false, 1.2f);
                return;
            }
            if (wildPhase == 4)
            {
                // The rocket uppercut: straight up.
                float k = Mathf.Clamp01(t / 0.8f);
                HoldAt(under, 0.15f + (apex - 0.15f) * (1f - (1f - k) * (1f - k)), Tumble(t * 400f));
                if (Fresh2())
                {
                    WildDamage(4f, ChestOf(opponent));
                    GorillaSuperFx.Ring(ChestOf(opponent), Steel, 0.8f, 0.35f, Vector3.up);
                    if (opponent.pose != null) opponent.pose.free = true;
                }
                if (t > 0.3f)
                {
                    float j = Mathf.Clamp01((t - 0.3f) / 0.6f);
                    Lift((apex + 1.2f) * (1f - (1f - j) * (1f - j)));
                }
                // Follow them all the way up (he ends a metre above them), so neither leaves the top of the picture.
                SuperFocus = under + Vector3.up * Mathf.Lerp(1.4f, apex + 0.4f, k);
                SuperDistance = 7f + apex * 0.8f * k;
                if (t < 0.95f) return;
                wildPhase = 5;
                wildAt = moveElapsed;
                anim.Play(Clip("HammerSmash", "JumpSlam", "PowerPunch"), false, 1f);
                SuperSlowMo?.Invoke(0.3f, 0.5f);
                return;
            }
            if (wildPhase == 5)
            {
                // Down together, steel first.
                float k = Mathf.Clamp01(t / 0.32f);
                float y = Mathf.Lerp(apex, 0f, k * k);
                HoldAt(under, y, OnBack);
                Lift(y + 1.1f);
                anim.Speed = 0.3f;
                SuperFocus = under + Vector3.up * Mathf.Max(1f, y + 0.4f);
                if (k < 1f) return;
                Impact(under, 2.6f);
                Finish(18f);
            }
        }
        // ----- Fire and ice in every hit -----

        private bool IceSig => activeSig == Signature.GlacierSpikes || activeSig == Signature.FrostBolt || activeSig == Signature.AbsoluteZero
            || activeSig == Signature.SnowmanSlam || activeSig == Signature.WintersThrone || activeSig == Signature.ChandelierDrop;

        /// Called on the hit frame of every normal strike. Fire King's cuts and kicks burn,
        /// the Ice Queen's chill (the other fighter slows down for a moment).
        private void ElementStrikeFrame(GorillaMove m, bool landed)
        {
            if (m == null || !landed || opponent == null || opponent.IsKO) return;
            Vector3 at = ChestOf(opponent);
            if (fighterId == "fireking")
            {
                opponent.Burn(1.2f * power);
                GorillaSuperFx.Flash(at, Lava, 0.45f, 0.18f);
            }
            else if (fighterId == "megaton")
            {
                // A ton of steel: sparks off the steel fists, a short hold on impact, a puff of steam from the arm.
                GorillaSlash.At(at, 1.1f * scale, 2, new Color(1f, 0.75f, 0.3f));
                GorillaSuperFx.Flash(at, new Color(1f, 0.8f, 0.45f), 0.35f, 0.12f);
                Hitstop(0.07f);
                opponent.Hitstop(0.09f);
                var arm = Bone("RightForeArm") ?? Bone("LeftForeArm");
                if (arm != null) GorillaSuperFx.Flash(arm.position, new Color(0.9f, 0.9f, 0.95f), 0.4f, 0.35f);
            }
            else if (fighterId == "icequeen")
            {
                opponent.slowUntil = Mathf.Max(opponent.slowUntil, GorillaClock.time + 0.9f);
                GorillaSuperFx.Flash(at, Ice, 0.45f, 0.18f);
                QueenStrikeFrame(m);
                if (opponent.HitsInCombo == 4 && !opponent.IsDown)
                {
                    // Four chilling hits in a row freeze them solid for a moment. The next hit shatters the ice
                    // and knocks them clear (no endless combos: see GorillaFighterComboCap).
                    opponent.Freeze(1.1f);
                    Said?.Invoke(this, "FROZEN!");
                }
            }
        }

        private GameObject iceBlock;

        /// Frozen in a block of ice: can't move until it melts.
        private void Freeze(float seconds)
        {
            MakeDizzy(seconds, 0f);
            if (stars != null)
                foreach (var r in stars.GetComponentsInChildren<Renderer>()) r.material.color = new Color(0.75f, 0.95f, 1f);
            if (iceBlock != null) Destroy(iceBlock);
            // A crust of real crystals round them (it shatters when it melts), not a see-through box.
            iceBlock = GorillaIce.Encase(transform, height, Radius, seconds);
        }

        /// A burst out of the floor: lava for the Fire King, ice spikes for the Ice Queen.
        private void Burst(Vector3 at, float size)
        {
            if (IceSig) IceSpike(at, size); else Geyser(at, size);
        }

        private void IceSpike(Vector3 at, float size)
        {
            at.y = 0.03f;
            // Real crystals of ice burst out of the floor (lit and glossy), with frost rolling off them.
            GorillaIce.Spikes(at, size * Mathf.Max(1f, scale * 0.8f));
        }

        // ----- Ice Queen -----

        /// A bolt of ice shot from her hand. It freezes them solid.
        private void RunFrostBolt()
        {
            float p = Progress;
            TurnToward(ToOpponent);
            if (wildPhase == 0)
            {
                if (!StrikeLands("RightHand", false)) return; // when her hand is fully out
                wildPhase = 1;
                var hand = Bone("RightHand");
                Vector3 from = hand != null ? hand.position : transform.position + Vector3.up * height * 0.6f;
                Vector3 dir = wildDir; dir.y = 0f; dir.Normalize();
                const float reach = 8f;
                Vector3 d = opponent.transform.position - transform.position; d.y = 0f;
                float along = Vector3.Dot(d, dir), off = (d - dir * along).magnitude;
                bool hit = OpponentHittable && along > 0f && along < reach && off < opponent.Radius + 0.45f;
                Vector3 to = hit ? ChestOf(opponent) : from + dir * reach;
                if (IsQueen) DropQueenProp(); // the spear leaves her hand
                GorillaIce.Bolt(from, to, Mathf.Max(1f, scale * 0.8f) * (IsQueen ? 1.6f : 1f)); // a spear of ice that shatters where it hits
                Said?.Invoke(this, IsQueen ? "FROST SPEAR!" : "FROST BOLT!");
                if (hit)
                {
                    sigHit = true;
                    SpecialHit(9f, false, 0.1f);
                    if (!opponent.lastBlocked && !opponent.IsKO) opponent.Freeze(1.4f);
                    WildHit?.Invoke(to, 1);
                }
            }
            if (p >= 1f)
            {
                if (!sigHit) { Missed(); return; }
                EndWild();
            }
        }

        /// Ice Queen's super: frozen in a block of ice in the air, ice spikes from below, then she shatters it.
        private void RunAbsoluteZero()
        {
            if (ShowingOff()) return;
            float t = moveElapsed - wildAt;
            Vector3 under = superBase;
            const float up = 2.2f;
            if (wildPhase == 3)
            {
                if (Fresh())
                {
                    anim.Play(Clip("PowerPunch", "Cross"), false, 1.2f);
                    opponent.Freeze(2.6f);
                    if (opponent.pose != null) opponent.pose.free = true;
                    Said?.Invoke(this, "ABSOLUTE ZERO!");
                }
                HoldAt(under, Mathf.Lerp(0f, up, Mathf.SmoothStep(0f, 1f, t / 0.7f)), Quaternion.LookRotation(-wildDir));
                SuperFocus = under + Vector3.up * 1.8f;
                SuperDistance = 7f;
                SuperYaw = Mathf.Lerp(0f, 22f, t / 1.5f);
                int n = Mathf.FloorToInt(t / 0.3f);
                if (t > 0.5f && n > wildCount + 1 && wildCount < 4)
                {
                    IceSpike(under + UnityEngine.Random.insideUnitSphere * 0.4f, 2f);
                    WildDamage(2.5f, opponent.transform.position + Vector3.up * 0.4f);
                }
                if (t < 1.6f) return;
                wildPhase = 4;
                wildAt = moveElapsed;
                anim.Play(Clip("Uppercut", "PowerPunch"), false, 1.3f);
                SuperSlowMo?.Invoke(0.3f, 0.45f);
                return;
            }
            if (wildPhase == 4)
            {
                // The palm strike: the ice shatters and they drop.
                HoldAt(under, up, Quaternion.LookRotation(-wildDir));
                if (t < 0.25f) return;
                if (opponent.iceBlock != null) Destroy(opponent.iceBlock);
                GorillaIce.Shatter(opponent.transform.position + Vector3.up * opponent.height * 0.5f, 2.2f, 18);
                for (int i = 0; i < 8; i++) IceSpike(under + UnityEngine.Random.insideUnitSphere * 0.8f, 1.2f);
                GorillaSuperFx.Flash(opponent.transform.position + Vector3.up * opponent.height * 0.5f, Color.white, 1.6f);
                wildPhase = 5;
                wildAt = moveElapsed;
                return;
            }
            if (wildPhase == 5)
            {
                float k = Mathf.Clamp01(t / 0.3f);
                HoldAt(under, Mathf.Lerp(up, 0f, k * k), OnBack);
                if (k < 1f) return;
                Impact(under, 1.8f);
                Finish(16f);
            }
        }
    }
}
