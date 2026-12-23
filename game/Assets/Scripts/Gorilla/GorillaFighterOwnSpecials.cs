using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Shop specials (keys 1 and 2) that belong to one fighter, for the fighters who used to share the
    /// plain Pounce and Charge:
    ///   Fire King    Flame Wave      (1 bar)  a cut into the floor sends a wall of fire rolling at them. Jump it.
    ///                (and Fire Tornado, 2 bars, in GorillaFighterFireTornado.cs)
    ///   Chrome Sea   Chrome Whip     (1 bar)  her arm turns into a whip of liquid chrome: it wraps them, yanks them in, and she hits.
    ///                Mercury Geyser  (2 bars) a pool of chrome chases them across the floor, then bursts up under them.
    ///   Ice Queen    Frost Nova      (1 bar)  a ring of ice spikes bursts out all round her and freezes anyone close.
    ///                Blizzard        (2 bars) a freezing gale pushes them back, chills them, and freezes them solid at the end.
    ///   Sir Aurelius Knight's Riposte(1 bar)  sword up in guard: if they swing at him he parries and cuts them down.
    ///                Javelin Rain    (2 bars) he hurls a javelin into the sky and five come down on them. Keep moving.
    ///   Megaton      Piston Punch and Megaton Drop (in GorillaFighterNewcomers.cs).
    public partial class GorillaFighter
    {
        private static readonly Color Snow = new Color(0.92f, 0.97f, 1f, 0.7f);

        private static bool IsOwnSig(Signature s) =>
            s == Signature.FlameWave || s == Signature.ChromeWhip || s == Signature.MercuryGeyser || s == Signature.FrostNova
            || s == Signature.Blizzard || s == Signature.KnightsRiposte || s == Signature.JavelinRain;

        private static string OwnName(Signature s) => s switch
        {
            Signature.FlameWave => "Flame Wave",
            Signature.ChromeWhip => "Chrome Whip",
            Signature.MercuryGeyser => "Mercury Geyser",
            Signature.FrostNova => "Frost Nova",
            Signature.Blizzard => "Blizzard",
            Signature.KnightsRiposte => "Knight's Riposte",
            Signature.JavelinRain => "Javelin Rain",
            _ => "",
        };

        private static Color OwnColor(Signature s) =>
            s == Signature.FlameWave ? Lava
            : s == Signature.ChromeWhip || s == Signature.MercuryGeyser ? Chrome
            : s == Signature.FrostNova || s == Signature.Blizzard ? Ice
            : Gold;

        private Vector3 ownSpot, ownStart;
        private float ownNext;
        private int ownCount;
        private bool ownDone;

        private struct FallingJavelin { public Transform look; public Vector3 land; public float dropAt; public bool last, landed; }
        private readonly List<FallingJavelin> javelins = new List<FallingJavelin>();

        /// Their spot on the floor, measured along the line from 'from' in direction 'dir'.
        private void Along(Vector3 from, Vector3 dir, out float along, out float off)
        {
            Vector3 d = opponent.transform.position - from; d.y = 0f;
            along = Vector3.Dot(d, dir);
            off = (d - dir * along).magnitude;
        }

        private bool OpponentHigh => opponent.IsAirborne && !opponent.LowJump || opponent.jumping && !opponent.LowJump;

        private Vector3 HandPos(string bone)
        {
            var b = Bone(bone);
            return b != null ? b.position : transform.position + Vector3.up * height * 0.6f + Forward * 0.3f * scale;
        }

        private void StartOwn()
        {
            ownCount = 0;
            ownNext = 0f;
            ownDone = false;
            ownSpot = opponent != null ? opponent.transform.position : transform.position;
            ownStart = transform.position;
            switch (activeSig)
            {
                case Signature.FlameWave:
                    Begin(new GorillaMove(Clip("SwordChop", "SwordHeavy", "SwordOutward", "HammerSmash", "PowerPunch"), 0.9f));
                    break;
                case Signature.ChromeWhip:
                    Begin(new GorillaMove(Clip("Hook", "Cross", "Jab"), 0.7f));
                    break;
                case Signature.MercuryGeyser:
                    Begin(new GorillaMove(Clip("SpellCast", "PowerPunch", "Taunt"), 1f));
                    anim.Play(Current.clip, false, 0.9f);
                    Said?.Invoke(this, "MERCURY GEYSER!");
                    break;
                case Signature.FrostNova:
                    Begin(new GorillaMove(Clip("SpellCast2", "SpellCast", "Flex", "Taunt"), 1f));
                    anim.Play(Current.clip, false, 1.2f);
                    Said?.Invoke(this, "FROST NOVA!");
                    break;
                case Signature.Blizzard:
                    Begin(new GorillaMove(Clip("SpellCast", "PowerPunch", "Cross"), 1f));
                    anim.Play(Current.clip, false, 0.7f);
                    Said?.Invoke(this, "BLIZZARD!");
                    break;
                case Signature.KnightsRiposte:
                    Begin(new GorillaMove(Clip("SwordGuard", moves.guardClip, moves.block.clip, "Idle"), 1f));
                    anim.Play(Current.clip, true, 1f);
                    GorillaSuperFx.Aura(transform, height, Gold, 1.1f);
                    Said?.Invoke(this, "EN GARDE!");
                    break;
                default: // Javelin Rain
                    Begin(new GorillaMove(Clip("Cross", "Jab", "PowerPunch"), 0.75f));
                    break;
            }
            moveDuration = 30f; // each one ends when it says so
        }

        private void RunOwn()
        {
            if (opponent == null) { EndWild(); return; }
            switch (activeSig)
            {
                case Signature.FlameWave: RunFlameWave(); break;
                case Signature.ChromeWhip: RunChromeWhip(); break;
                case Signature.MercuryGeyser: RunMercuryGeyser(); break;
                case Signature.FrostNova: RunFrostNova(); break;
                case Signature.Blizzard: RunBlizzard(); break;
                case Signature.KnightsRiposte: RunRiposte(); break;
                default: RunJavelinRain(); break;
            }
        }

        private void OwnCleanup()
        {
            foreach (var j in javelins) if (j.look != null && !j.landed) Destroy(j.look.gameObject); // the ones stuck in the floor go on their own
            javelins.Clear();
        }

        /// Ends the special: half the meter back if it never touched them.
        private void OwnEnd()
        {
            if (!sigHit) { Missed(); return; }
            EndWild();
        }

        // ----- Fire King: Flame Wave -----

        private const float WaveSpeed = 9f, WaveReach = 9f;

        private void RunFlameWave()
        {
            float t = moveElapsed;
            if (wildPhase == 0)
            {
                TurnToward(ToOpponent);
                if (t < 0.32f) return;
                // The blade hits the floor in front of him and the fire sets off from there.
                wildPhase = 1;
                wildAt = t;
                Vector3 dir = ToOpponent; // where they are now
                wildDir = dir;
                ownStart = transform.position + dir * (Radius + 0.3f * scale);
                ownStart.y = 0f;
                GorillaSuperFx.Flash(ownStart + Vector3.up * 0.3f, Lava, 0.8f * scale, 0.25f);
                GorillaSuperFx.Ring(ownStart + Vector3.up * 0.04f, new Color(0.7f, 0.64f, 0.56f), 1f * scale, 0.4f);
                Said?.Invoke(this, "FLAME WAVE!");
                return;
            }
            float went = (t - wildAt) * WaveSpeed * Mathf.Max(1f, scale * 0.6f);
            Vector3 front = ownStart + wildDir * went;
            Vector3 side = flat ? Vector3.zero : Vector3.Cross(Vector3.up, wildDir).normalized;
            if (t >= ownNext)
            {
                // A low wall of fire: a column in the middle and flames either side.
                ownNext = t + 0.08f;
                Geyser(front, 0.45f);
                if (!flat)
                    for (int s = -1; s <= 1; s += 2)
                        GorillaSuperFx.Patch(front + side * s * 0.6f * scale, new Color(1f, 0.45f, 0.08f, 0.55f), 0.4f * scale, 0.5f);
            }
            if (!sigHit)
            {
                Along(ownStart, wildDir, out float along, out float off);
                // (along is from where the fire starts, so someone right up against him is a little behind it and still caught)
                if (along > -(Radius + 0.3f * scale + 0.2f) && went >= along - 0.2f && went <= along + 0.6f && off < 1.1f * scale + opponent.Radius
                    && !opponent.IsKO && !opponent.IsDown && !OpponentHigh)
                {
                    sigHit = true;
                    SpecialHit(10f, true, 0.1f);
                    if (!opponent.lastBlocked && !opponent.IsKO)
                    {
                        if (opponent.Burn(3f * power)) Said?.Invoke(this, (opponent.displayName ?? "THEY").ToUpper() + " IS ON FIRE!");
                        opponent.Knockback(wildDir, 5f);
                    }
                    WildHit?.Invoke(ChestOf(opponent), 1);
                }
            }
            bool wall = Mathf.Abs(front.x) >= arenaHalfWidth || Mathf.Abs(front.z) >= arenaHalfWidth;
            if (went >= WaveReach * Mathf.Max(1f, scale * 0.6f) || wall || (sigHit && t - wildAt > 0.5f)) OwnEnd();
        }

        // ----- Chrome Sea: Chrome Whip -----

        private void RunChromeWhip()
        {
            float t = moveElapsed;
            Vector3 hand = HandPos("RightHand");
            if (wildPhase == 0)
            {
                TurnToward(ToOpponent);
                if (t < 0.22f) return;
                Vector3 dir = wildDir; dir.y = 0f; dir.Normalize();
                float reach = 6.5f * Mathf.Max(1f, scale);
                Along(transform.position, dir, out float along, out float off);
                bool reached = along > 0f && along < reach && off < opponent.Radius + 0.5f && !opponent.IsKO && !opponent.IsDown
                    && !opponent.IsDucking && !OpponentHigh;
                Vector3 tip = reached ? ChestOf(opponent) : hand + dir * reach;
                GorillaSuperFx.Streak(hand, tip, Chrome, 0.07f * scale, 0.35f);
                for (int i = 1; i <= 4; i++) GorillaSuperFx.Flash(Vector3.Lerp(hand, tip, i / 4f), Chrome, 0.18f * scale, 0.2f);
                Said?.Invoke(this, "CHROME WHIP!");
                if (!reached) { wildPhase = 9; return; }
                if (opponent.IsBlocking && opponent.Current == null)
                {
                    // It cracks off the guard.
                    sigHit = true;
                    SpecialHit(4f, false, 0.05f);
                    wildPhase = 9;
                    return;
                }
                if (!opponent.Seizable) { wildPhase = 9; return; }
                opponent.Daze(0.9f);
                opponent.StopJump();
                GorillaSuperFx.Ring(ChestOf(opponent), Chrome, 0.6f * opponent.scale, 0.3f, dir);
                wildPhase = 1;
                wildAt = t;
                return;
            }
            if (wildPhase == 9)
            {
                if (t > 0.6f) OwnEnd();
                return;
            }
            if (wildPhase == 1)
            {
                // Reeled in, feet dragging, the chrome line pulled tight.
                TurnToward(ToOpponent);
                if (GorillaClock.frame % 2 == 0) GorillaSuperFx.Streak(hand, ChestOf(opponent), Chrome, 0.06f * scale, 0.06f);
                float want = Gap + 0.2f * scale;
                if (Distance > want)
                {
                    Vector3 o = opponent.transform.position - ToOpponent * Mathf.Min(16f * Dt, Distance - want);
                    o.y = 0f;
                    opponent.transform.position = ClampToArena(o);
                }
                if (Distance <= want + 0.05f || t - wildAt > 0.45f)
                {
                    wildPhase = 2;
                    wildAt = t;
                    anim.Play(Clip("Uppercut", "Hook", "Cross"), false, 1.5f);
                }
                return;
            }
            float since = t - wildAt;
            if (!sigHit && since >= 0.15f)
            {
                sigHit = true;
                if (Distance <= Gap + 1f * scale && !opponent.IsKO)
                {
                    Vector3 at = ChestOf(opponent);
                    SpecialHit(10f, true, 0.12f);
                    if (!opponent.lastBlocked && !opponent.IsKO) opponent.Knockback(ToOpponent, 7f);
                    GorillaSuperFx.Flash(at, Chrome, 0.8f * scale, 0.25f);
                    GorillaSlash.At(at, 1.2f * scale, 3, Chrome);
                    WildHit?.Invoke(at, 1);
                }
            }
            if (since >= 0.55f) EndWild();
        }

        // ----- Chrome Sea: Mercury Geyser -----

        private const float GeyserChase = 0.75f, GeyserLock = 0.35f;

        private void RunMercuryGeyser()
        {
            float t = moveElapsed;
            TurnToward(ToOpponent);
            float size = 1.1f * Mathf.Max(1f, scale * 0.8f);
            if (t < GeyserChase)
            {
                // A pool of liquid chrome spreads on the floor and slides after them.
                Vector3 to = opponent.transform.position; to.y = 0f;
                ownSpot = Vector3.Lerp(ownSpot, to, Dt * 5f);
                ownSpot.y = 0f;
                if (flat) ownSpot.z = 0f;
            }
            if (t < GeyserChase + GeyserLock)
            {
                if (GorillaClock.frame % 3 == 0) GorillaSuperFx.Patch(ownSpot + Vector3.up * 0.02f, new Color(0.7f, 0.95f, 1f, 0.6f), size, 0.15f);
                if (t >= GeyserChase && GorillaClock.frame % 4 == 0) GorillaSuperFx.Flash(ownSpot + Vector3.up * 0.1f + Random.insideUnitSphere * 0.3f * size, Chrome, 0.2f * size, 0.15f);
                return;
            }
            if (wildPhase == 0)
            {
                // It bursts straight up in a column of chrome.
                wildPhase = 1;
                wildAt = t;
                for (int i = 0; i < 5; i++)
                {
                    Vector3 b = ownSpot + new Vector3(Random.Range(-0.3f, 0.3f), 0f, flat ? 0f : Random.Range(-0.3f, 0.3f)) * size;
                    GorillaSuperFx.Streak(b, b + Vector3.up * Random.Range(2.5f, 3.8f) * size, Chrome, Random.Range(0.12f, 0.3f) * size, 0.45f);
                }
                GorillaSuperFx.Flash(ownSpot + Vector3.up * 0.6f, Chrome, 1.2f * size, 0.3f);
                GorillaSuperFx.Ring(ownSpot + Vector3.up * 0.04f, Chrome, 1.4f * size, 0.45f);
                Vector3 d = opponent.transform.position - ownSpot; d.y = 0f;
                if (d.magnitude < 0.9f * size + opponent.Radius && !opponent.IsKO && !opponent.IsDown)
                {
                    sigHit = true;
                    SpecialHit(15f, true, 0.14f);
                    if (!opponent.lastBlocked && !opponent.IsKO) opponent.Knockback(ToOpponent, 3f);
                    WildHit?.Invoke(ChestOf(opponent), 1);
                }
            }
            if (t - wildAt > 0.4f) OwnEnd();
        }

        // ----- Ice Queen: Frost Nova -----

        private void RunFrostNova()
        {
            float t = moveElapsed;
            TurnToward(ToOpponent);
            float s = Mathf.Max(1f, scale * 0.8f);
            if (wildPhase == 0 && t >= 0.35f)
            {
                wildPhase = 1;
                Vector3 c = transform.position; c.y = 0f;
                GorillaIce.Mist(c + Vector3.up * 0.4f, 1.2f * s, 6);
                GorillaSuperFx.Ring(c + Vector3.up * 0.05f, Ice, 2.6f * s, 0.5f);
                Spikes(c, 1.2f * s, 5, 0.6f);
                // Anyone close is frozen where they stand.
                Vector3 d = opponent.transform.position - c; d.y = 0f;
                if (d.magnitude <= 2.6f * s + opponent.Radius && !opponent.IsKO && !opponent.IsDown && !OpponentHigh)
                {
                    sigHit = true;
                    SpecialHit(7f, false, 0.1f);
                    if (!opponent.lastBlocked && !opponent.IsKO)
                    {
                        opponent.Freeze(1.6f);
                        Said?.Invoke(this, "FROZEN!");
                    }
                    WildHit?.Invoke(ChestOf(opponent), 1);
                }
            }
            if (wildPhase == 1 && t >= 0.5f)
            {
                wildPhase = 2;
                Vector3 c = transform.position; c.y = 0f;
                Spikes(c, 2.3f * s, 7, 0.75f);
            }
            if (t >= 0.9f) OwnEnd();
        }

        /// A ring of ice spikes round a point (two, left and right, in the side-on view).
        private void Spikes(Vector3 centre, float radius, int count, float size)
        {
            if (flat)
            {
                IceSpike(centre + Vector3.right * radius, size);
                IceSpike(centre - Vector3.right * radius, size);
                return;
            }
            for (int i = 0; i < count; i++)
            {
                float a = (i + 0.5f * (count % 2)) * Mathf.PI * 2f / count;
                IceSpike(centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius, size);
            }
        }

        // ----- Ice Queen: Blizzard -----

        private const float BlizzardFor = 1.6f, BlizzardTick = 0.25f;

        private void RunBlizzard()
        {
            float t = moveElapsed;
            Vector3 dir = wildDir; dir.y = 0f; dir.Normalize();
            if (body != null) body.rotation = Quaternion.LookRotation(dir);
            Vector3 hand = HandPos("RightHand");
            // Snow streaming out of her hands.
            for (int i = 0; i < 2; i++)
            {
                Vector3 a = hand + Random.insideUnitSphere * 0.25f * scale;
                Vector3 b = a + dir * Random.Range(3f, 7f) * scale + Random.insideUnitSphere * 0.6f * scale;
                if (flat) b.z = a.z;
                GorillaSuperFx.Streak(a, b, Snow, 0.025f * scale, 0.2f);
            }
            if (GorillaClock.frame % 5 == 0) GorillaIce.Mist(hand + dir * Random.Range(1f, 5f) * scale, 0.6f * scale, 1);
            Along(transform.position, dir, out float along, out float off);
            bool inWind = along > 0f && along < 9f * Mathf.Max(1f, scale) && off < 1.8f * scale + opponent.Radius && !opponent.IsKO && !opponent.IsDown;
            if (inWind)
            {
                // Pushed back across the floor, slowed down, chipped away.
                opponent.slowUntil = Mathf.Max(opponent.slowUntil, GorillaClock.time + 1.2f);
                opponent.Slide(dir * (opponent.IsBlocking ? 1.2f : 3.2f) * Dt, true);
                if (t >= ownNext)
                {
                    ownNext = t + BlizzardTick;
                    ownCount++;
                    sigHit = true;
                    SpecialHit(1.3f, false, 0.02f);
                    GorillaSuperFx.Flash(ChestOf(opponent), Ice, 0.4f * opponent.scale, 0.15f);
                    WildHit?.Invoke(ChestOf(opponent), ownCount);
                }
            }
            bool pinned = inWind && Mathf.Abs(opponent.transform.position.x) >= arenaHalfWidth - 0.2f && t > 0.5f;
            if (t < BlizzardFor && !pinned) return;
            // At the end of it (or once they're blown against the wall) they freeze solid.
            if (inWind && ownCount >= 3 && !opponent.IsKO && !opponent.IsBlocking)
            {
                SpecialHit(5f, false, 0.1f);
                if (!opponent.lastBlocked && !opponent.IsKO)
                {
                    opponent.Freeze(1.5f);
                    Said?.Invoke(this, "FROZEN SOLID!");
                }
            }
            OwnEnd();
        }

        // ----- Sir Aurelius: Knight's Riposte -----

        private const float GuardFor = 1.1f;

        private void RunRiposte()
        {
            float t = moveElapsed;
            TurnToward(ToOpponent);
            if (wildPhase == 0)
            {
                if (GorillaClock.frame % 6 == 0) GorillaSuperFx.Flash(HandPos("RightHand"), Gold, 0.3f * scale, 0.15f);
                // An ordinary swing, kick or lunge at him from close enough: he catches it on the blade.
                bool swung = opponent.IsAttacking && !opponent.sigActive && !opponent.IsKO && Distance <= Gap + 2.2f * scale;
                if (!swung)
                {
                    if (t >= GuardFor) Missed();
                    return;
                }
                wildPhase = 1;
                wildAt = t;
                Vector3 clash = Vector3.Lerp(ChestOf(this), ChestOf(opponent), 0.5f);
                GorillaSlash.At(clash, 1.2f * scale, 4, Gold);
                GorillaSuperFx.Flash(clash, Color.white, 0.8f * scale, 0.2f);
                opponent.Daze(0.8f);
                opponent.Hitstop(0.2f);
                Hitstop(0.1f);
                Said?.Invoke(this, "PARRY!");
                anim.Play(Clip("SwordOutward", "SwordHeavy", "SwordChop", "Cross"), false, 1.4f, true, 0.05f);
                return;
            }
            float since = t - wildAt;
            if (Distance > Gap + 0.3f * scale) Slide(ToOpponent * Mathf.Min(8f * Dt, Distance - Gap - 0.3f * scale));
            if (!sigHit && since >= 0.2f)
            {
                sigHit = true;
                if (Distance <= Gap + 1f * scale && !opponent.IsKO)
                {
                    Vector3 at = ChestOf(opponent);
                    SpecialHit(15f, true, 0.14f);
                    if (!opponent.lastBlocked && !opponent.IsKO) opponent.Knockback(ToOpponent, 8f);
                    GorillaSuperFx.Flash(at, Gold, 0.9f);
                    GorillaSlash.At(at, 1.4f * scale, 3, Gold);
                    WildHit?.Invoke(at, 1);
                }
            }
            if (since >= 0.6f) EndWild();
        }

        // ----- Sir Aurelius: Javelin Rain -----

        private const int RainCount = 5;
        private const float RainGap = 0.22f, RainHigh = 7f, RainSpeed = 28f;

        private void RunJavelinRain()
        {
            float t = moveElapsed;
            if (wildPhase == 0)
            {
                TurnToward(ToOpponent);
                var hand = Bone("RightHand");
                if (hand != null)
                {
                    // The javelin in his fist, point up, until he lets go. His own sword goes until the move is over.
                    if (heldJavelin == null) heldJavelin = GorillaThrownProp.MakeJavelin(scale);
                    var carried = GetComponentInChildren<GorillaHeldSword>();
                    if (carried != null) carried.thrown = true;
                    heldJavelin.position = hand.position;
                    heldJavelin.rotation = Quaternion.LookRotation((Vector3.up * 2f + wildDir).normalized);
                }
                if (!StrikeLands("RightHand", false) && t < 0.5f) return;
                if (heldJavelin != null) { Destroy(heldJavelin.gameObject); heldJavelin = null; }
                // Up it goes, out of sight.
                Vector3 from = HandPos("RightHand");
                GorillaSuperFx.Streak(from, from + Vector3.up * RainHigh * 1.4f, Gold, 0.06f * scale, 0.35f);
                GorillaSuperFx.Flash(from, Gold, 0.4f * scale, 0.2f);
                Said?.Invoke(this, "JAVELIN RAIN!");
                wildPhase = 1;
                wildAt = t;
                ownNext = t + 0.45f;
                anim.Play(Clip("Flex", "Taunt", "SwordPowerUp", "Idle"), false, 1f, true, 0.15f);
                return;
            }
            TurnToward(ToOpponent);
            // One after another, each aimed at where they are now.
            if (ownCount < RainCount && t >= ownNext)
            {
                ownNext = t + RainGap;
                ownCount++;
                Vector3 land = opponent.transform.position + new Vector3(Random.Range(-0.3f, 0.3f), 0f, flat ? 0f : Random.Range(-0.3f, 0.3f));
                land.y = 0f;
                land = ClampToArena(land);
                var look = GorillaThrownProp.MakeJavelin(scale * 1.1f);
                look.position = land + Vector3.up * RainHigh;
                look.rotation = Quaternion.LookRotation(Vector3.down);
                GorillaSuperFx.Patch(land + Vector3.up * 0.02f, new Color(1f, 0.82f, 0.3f, 0.35f), 0.6f * scale, RainHigh / RainSpeed);
                javelins.Add(new FallingJavelin { look = look, land = land, dropAt = t, last = ownCount == RainCount });
            }
            bool falling = false;
            for (int i = 0; i < javelins.Count; i++)
            {
                var j = javelins[i];
                if (j.landed || j.look == null) continue;
                float y = RainHigh - (t - j.dropAt) * RainSpeed;
                if (y > 0f)
                {
                    j.look.position = j.land + Vector3.up * y;
                    falling = true;
                    continue;
                }
                // It sticks in the floor, point down.
                j.landed = true;
                j.look.position = j.land + Vector3.up * 0.5f * scale;
                Destroy(j.look.gameObject, 0.8f);
                GorillaSuperFx.Ring(j.land + Vector3.up * 0.04f, new Color(0.7f, 0.64f, 0.56f), 0.8f * scale, 0.35f);
                GorillaSuperFx.Flash(j.land + Vector3.up * 0.3f, Gold, 0.5f * scale, 0.2f);
                Vector3 d = opponent.transform.position - j.land; d.y = 0f;
                if (d.magnitude < 0.45f * scale + opponent.Radius && !opponent.IsKO && !opponent.IsDown)
                {
                    sigHit = true;
                    SpecialHit(j.last ? 9f : 5f, j.last, 0.08f);
                    WildHit?.Invoke(ChestOf(opponent), ++wildCount);
                }
                javelins[i] = j;
            }
            if (ownCount >= RainCount && !falling && !ownDone)
            {
                ownDone = true;
                wildAt = t;
            }
            if (ownDone && t - wildAt > 0.25f) OwnEnd();
        }
    }
}
