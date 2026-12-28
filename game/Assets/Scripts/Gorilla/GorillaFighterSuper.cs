using System;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The special meter has three bars, and specials come in three sizes:
    ///   Light  (1 bar)   Q, and the shop's lighter specials
    ///   Heavy  (2 bars)  G, and the shop's heavier specials
    ///   Super  (3 bars, a full meter)  V: a cinematic finisher that is different for every animal.
    /// A super powers up (the fight freezes and the camera moves in), rushes in, launches the
    /// other fighter high into the air and brings them down in one huge slam.
    public partial class GorillaFighter
    {
        public const int MaxBars = 3;
        [Tooltip("This fighter's super, on V (needs a full meter).")]
        public Signature superMove = Signature.None;

        /// Full bars in the meter, 0 to 3.
        public int Bars => Mathf.FloorToInt(Special / BarSize + 0.001f);
        private float BarSize => moves.specialMax / MaxBars;
        /// How many bars a special costs.
        public static int BarsFor(Signature s) => IsSuper(s) ? 3 : s == Signature.FootSlam || s == Signature.WorldRun || s == Signature.HornBeam || s == Signature.BladeStorm
            || s == Signature.Eruption || s == Signature.Riptide || s == Signature.MegatonDrop || s == Signature.GlacierSpikes || s == Signature.SnowmanSlam || s == Signature.ChandelierDrop
            || s == Signature.BuzzSaw || s == Signature.GoldenLance || s == Signature.FireTornado
            || s == Signature.FrisbeeSaws || s == Signature.GatlingArms || s == Signature.RocketFist
            || s == Signature.MercuryGeyser || s == Signature.Blizzard || s == Signature.JavelinRain ? 2 : 1;
        public static int BarsFor(Bubba.Abilities.AbilityDefinition a) => a == null ? 1 : Mathf.Clamp(a.bars, 1, 2);
        public static string TierName(int bars) => bars >= 3 ? "SUPER" : bars == 2 ? "HEAVY" : "LIGHT";
        public bool CanAfford(int bars) => Bars >= bars;
        public bool SuperReady => superMove != Signature.None && Bars >= MaxBars;

        public static bool IsSuper(Signature s) => s == Signature.CanopyCrash || s == Signature.MeteorStomp || s == Signature.TwisterRide || s == Signature.HundredShadows || IsNewcomerSuper(s);
        public static string SuperName(Signature s) => s == Signature.CanopyCrash ? "Street Justice" : s == Signature.MeteorStomp ? "Meteor Stomp"
            : s == Signature.TwisterRide ? "Pinball Wizard" : s == Signature.HundredShadows ? "Hundred Shadows" : NewcomerName(s);

        /// Pulling off a super right now (the arena films it).
        public bool InSuper => sigActive && IsSuper(activeSig);
        /// 1 while the super powers up (the fight freezes and the screen darkens), then 0.
        public bool SuperPoweringUp => InSuper && wildPhase == 1;
        /// Where the camera should look during the super, how far back it stands, and how far round it has swung (degrees).
        public Vector3 SuperFocus { get; private set; }
        public float SuperDistance { get; private set; } = 6f;
        public float SuperYaw { get; private set; }
        /// A special filmed like a super (black bars, its own camera) without being one: the Polar Bear.
        public bool InMovieShot => InSuper || BearShot;
        /// For a movie shot: the way the camera looks, in the world (no turn from the fight camera).
        public Vector3 MovieDir { get; private set; }
        /// Changes at each cut of a movie shot, so the camera jumps there instead of gliding.
        public int MovieShotId { get; private set; }
        /// A super filmed as a movie (Royal Joust): the camera stands exactly here and looks there, with this lens
        /// (0 = the fight lens). Cuts straight to it; the arena films nothing else while it is set.
        public bool HasSuperShot { get; private set; }
        public Vector3 SuperShotPos { get; private set; }
        public Vector3 SuperShotLook { get; private set; }
        public float SuperShotFov { get; private set; }
        /// where, how big (1 = a normal slam), colour of the light
        public event Action<GorillaFighter, Vector3, float, Color> SuperImpact;
        /// how slow (0.3 = under a third of normal speed), for how long in real seconds
        public event Action<float, float> SuperSlowMo;

        private int spendBars = -1, spentBars; // -1: nobody said what it costs, so it costs what the move itself costs
        /// What the special asked for costs (99 = this fighter doesn't have it).
        private int WishBars => wish.super ? (superMove != Signature.None ? MaxBars : 99)
            : wish.ultimate ? (ultimate != Signature.None ? BarsFor(ultimate) : 99)
            : wish.signature ? (signature != Signature.None ? BarsFor(signature) : 99)
            : wish.special >= 0 && wish.special < specials.Length && specials[wish.special] != null ? BarsFor(specials[wish.special]) : 99;
        private float superLift;     // how high this fighter is off the floor during the super
        /// Someone is up in the air in the super (the camera follows faster then).
        public bool SuperAirborne => InSuper && (superLift > 0.3f || (opponent != null && opponent.transform.position.y > 0.3f));
        private Vector3 superBase;   // where on the floor the other fighter was launched from
        private GameObject twister;
        private int shadowHits;
        private bool fresh;          // the launch has only just started
        private bool Fresh() { bool f = fresh; fresh = false; return f; }
        private int freshPhase = -1;
        /// True the first frame of each phase.
        private bool Fresh2() { if (freshPhase == wildPhase) return false; freshPhase = wildPhase; return true; }

        /// Takes the bars for the special being started.
        /// Takes only the bars the special costs: 2 bars and a 1-bar special leaves 1, 3 bars and a
        /// 2-bar special leaves 1, 2 bars and a 2-bar special leaves none (and you start filling again).
        private void Spend(int ownCost)
        {
            spentBars = Mathf.Clamp(spendBars > 0 ? spendBars : ownCost, 1, MaxBars);
            Special = Mathf.Max(0f, Special - spentBars * BarSize);
            spendBars = -1;
        }

        // Everybody fills the meter at the same rate, whoever they are and however hard they hit:
        // the meter goes up by how big a share of the other fighter's health a hit takes (and of your
        // own health a hit costs you). Taking a whole health bar off someone is worth 1 full meter
        // (3 bars; about 15 ordinary punches a bar, Preston liked that); losing your own whole health bar, 0.45. Hits from specials (and supers, and the
        // things they throw) fill nothing: a special can't refill the bar it just used.
        // No single hit is worth more than a quarter of a bar (a hit you take, 0.15 of a bar), so the
        // second level (2 bars) always takes at least 8 hits, however strong the fighter or the hit.
        // No speed boost for hits in a row any more, so those hits come at a normal pace.
        private const float MeterPerHealthDealt = 1.0f, MeterPerHealthTaken = 0.45f;
        public const float MaxBarsPerHitDealt = 0.25f, MaxBarsPerHitTaken = 0.15f;

        private void GainForHit(GorillaFighter victim, float dealt, float share = 1f)
        {
            if (dealt <= 0f || victim == null || share < 1f || InSpecial) return;
            float gain = dealt / Mathf.Max(1f, victim.moves.maxHealth) * moves.specialMax * MeterPerHealthDealt * share;
            AddSpecial(Mathf.Min(gain, MaxBarsPerHitDealt * BarSize));
        }

        private void GainForHurt(float taken)
        {
            if (taken <= 0f) return;
            float gain = taken / Mathf.Max(1f, moves.maxHealth) * moves.specialMax * MeterPerHealthTaken;
            AddSpecial(Mathf.Min(gain, MaxBarsPerHitTaken * BarSize));
        }

#if UNITY_EDITOR
        /// Editor checks only: set the meter (in bars) and health.
        public void SetForTest(float bars, float health = -1f)
        {
            Special = Mathf.Clamp(bars, 0f, MaxBars) * BarSize;
            if (health > 0f) Health = health;
        }
        public float BarsExact => Special / BarSize;
#endif

        /// A special that never reached anybody gives back a quarter of what it cost.
        private void Refund() => Special = Mathf.Min(moves.specialMax, Special + spentBars * BarSize * 0.25f);

        private string Clip(params string[] names)
        {
            // People don't roar: skip the roar for them and use the next pick (a flex, a sword power-up, a taunt).
            foreach (var n in names) if (anim.Has(n) && !(human && n == "RoarMutant")) return n;
            return anim.Has(moves.idleClip) ? moves.idleClip : "Idle";
        }

        private static Color SuperColor(Signature s) => s == Signature.CanopyCrash ? new Color(1f, 0.55f, 0.1f)
            : s == Signature.MeteorStomp ? new Color(1f, 0.3f, 0.05f)
            : s == Signature.TwisterRide ? new Color(0.35f, 0.95f, 0.5f)
            : IsNewcomerSuper(s) ? NewcomerColor(s)
            : new Color(0.6f, 0.4f, 1f);

        // ----- Start, run and finish -----

        private void StartSuper()
        {
            wildPhase = 1;
            wildAt = moveElapsed;
            superLift = 0f;
            shadowHits = 0;
            Begin(new GorillaMove(Clip("RoarMutant", "SwordPowerUp", "Flex", "Taunt"), 1f) { passThrough = true, airFrom = -1f, airTo = 2f });
            if (Current == null) Begin(new GorillaMove(Clip("Idle"), 1f));
            anim.Play(Current.clip, false, 1.15f);
            moveDuration = 30f; // ends when the super says so
            wildAt = moveElapsed = 0f;
            if (HammerDrawn) SetHammer(true, false);
            // Everyone else freezes while it powers up, and whatever they were doing stops: a super can't be stopped or blocked.
            if (opponent != null) opponent.CaughtBySuper(0.85f);
            if (activeSig == Signature.OverclockBarrage) MegatonPowerUp();
            GorillaSuperFx.Aura(transform, height, SuperColor(activeSig), 0.85f);
            if (activeSig == Signature.AbsoluteZero || activeSig == Signature.WintersThrone)
            {
                // Frost spreading out from her feet instead of a blue ring.
                GorillaSuperFx.Patch(transform.position, new Color(0.85f, 0.95f, 1f, 0.5f), Mathf.Max(0.8f, scale * 0.8f), 1.6f);
                GorillaIce.Mist(transform.position + Vector3.up * 0.2f, 0.9f, 6);
            }
            else GorillaSuperFx.Ring(transform.position + Vector3.up * 0.05f, SuperColor(activeSig), Mathf.Max(0.8f, scale * 0.8f), 0.7f);
            SuperFocus = transform.position + Vector3.up * height * 0.6f;
            SuperDistance = 3.6f + height;
            SuperYaw = -28f;
        }

        private void RunSuper()
        {
            float t = moveElapsed - wildAt;
            if (wildPhase == 1)
            {
                // Power up: the camera swings round in close.
                SuperYaw = Mathf.Lerp(-28f, -8f, t / 0.8f);
                SuperFocus = transform.position + Vector3.up * height * 0.6f;
                TurnToward(ToOpponent);
                if (t < 0.8f) return;
                wildPhase = 2;
                wildAt = moveElapsed;
                anim.Play(Clip(moves.runClip, moves.walkClip), true, 2.4f);
                return;
            }
            if (wildPhase == 2)
            {
                // Rush in. Nothing stops a super once it gets there: no block, no dodge on the floor.
                SuperFocus = Vector3.Lerp(transform.position, opponent.transform.position, 0.5f) + Vector3.up * 1.2f;
                SuperDistance = Mathf.Lerp(SuperDistance, 6.5f + Distance * 0.4f, Dt * 4f);
                SuperYaw = Mathf.Lerp(SuperYaw, 0f, Dt * 3f);
                TurnToward(ToOpponent);
                // Winter's Throne doesn't rush in: the cold comes to them where they stand.
                // Royal Joust doesn't either: his horse does the charging.
            if (activeSig != Signature.WintersThrone && activeSig != Signature.RoyalJoust && !SuperReaches(t)) return;
                Connect();
                return;
            }
            switch (activeSig)
            {
                case Signature.CanopyCrash: RunStreetSuper(); break; // (RunCanopyCrash kept, unused)
                case Signature.MeteorStomp: if (fighterId == "dino") RunJawsSuper(); else RunMeteorStomp(); break; // Intaragias: King of the Jaws (other fighters that borrow Meteor Stomp keep it)
                case Signature.TwisterRide: RunPinballSuper(); break; // (RunTwisterRide kept, unused)
                case Signature.VolcanoCrown: case Signature.ChromeTsunami: case Signature.SteelStorm: case Signature.AbsoluteZero: case Signature.WintersThrone:
                case Signature.SawStorm: case Signature.RoyalJoust: case Signature.OverclockBarrage: RunNewcomerSuper(); break;
                default: RunRooftopSuper(); break; // Hundred Shadows as a rooftop movie (RunHundredShadows kept, unused)
            }
            if (sigActive && wildPhase >= 4 && wildPhase < 50) FrameBoth();
        }

        private const float SuperMaxDistance = 10f;

        /// In the air: keep both fighters in the shot, wherever the animations have put them.
        private void FrameBoth()
        {
            var hips = Bone("Hips");
            var theirHips = opponent.Bone("Hips");
            Vector3 them0 = opponent.transform.position;
            Vector3 them = theirHips != null ? theirHips.position : opponent.transform.position + Vector3.up * opponent.height * 0.4f;
            // While hidden (Hundred Shadows) there's only them to look at, not the empty floor under them.
            Vector3 me = hips != null && hidden.Count == 0 ? hips.position : them;
            float apart = Vector3.Distance(me, them);
            // Aim at their bodies, not their feet: the supers set SuperFocus at the height they're lifted to, which
            // left the top of a tall fighter (the dino in Meteor Stomp) cut off, or an empty ring in Hundred Shadows.
            SuperFocus = Vector3.Lerp(SuperFocus, (me + them) * 0.5f, 0.85f);
            // Just far enough back for both of them (the lens shows about 0.34 x the distance above and below the
            // middle), and never further: pulling right back left them as dots at the top edge.
            float span = apart + Mathf.Max(height, opponent.height) * 0.6f;
            SuperDistance = Mathf.Clamp(span * 1.6f + 1.5f, 5.5f, SuperMaxDistance);
        }

        /// Got hold of them: off we go.
        private void Connect()
        {
            opponent.DropWeapon();
            opponent.GetHeld(this, lifted: true);
            opponent.anim.Play(opponent.anim.Has("HitHead") ? "HitHead" : "Idle", false, 1.2f);
            wildDir = flat ? Vector3.right * (opponent.transform.position.x < transform.position.x ? -1f : 1f) : ToOpponent;
            // Room to land on: away from the wall if there isn't much left.
            superBase = ClampToArena(opponent.transform.position);
            fresh = true;
            freshPhase = -1;
            wildPhase = 3;
            wildAt = moveElapsed;
            SuperYaw = 0f;
        }

        /// How high off the mat someone lying flat is held (share of their height): their back's on the mat, not in it.
        private const float LieClearance = 0.16f;

        /// Puts the other fighter somewhere in the air (y = metres off the floor), turned by rot.
        private void HoldAt(Vector3 ground, float y, Quaternion rot)
        {
            var p = ClampToArena(ground);
            // Lying flat (on the back, or face down) their body turns about their feet, so its back would sink half into
            // the mat: keep it on top. (Preston saw Speed Zinc vanish into the mat at Canopy Crash's landing and pop out.)
            float flatness = 1f - Mathf.Abs(Vector3.Dot(rot * Vector3.up, Vector3.up));
            p.y = Mathf.Max(y, flatness * opponent.height * LieClearance);
            opponent.transform.position = p;
            if (opponent.body != null) opponent.body.rotation = rot;
        }

        /// Spinning head over heels, flying away from us.
        private Quaternion Tumble(float degrees) => Quaternion.LookRotation(-wildDir) * Quaternion.Euler(-degrees, 0f, 0f);
        /// Lying flat on the back, head away from us.
        private Quaternion OnBack => Quaternion.LookRotation(-wildDir) * Quaternion.Euler(-90f, 0f, 0f);

        private void Lift(float y)
        {
            superLift = y;
            if (body != null) body.localPosition = Vector3.up * y;
        }

        private void Impact(Vector3 at, float size)
        {
            at.y = 0f;
            var c = SuperColor(activeSig);
            GorillaSuperFx.Crater(at, size);
            // The shock of the landing rolls out as dust, not as a coloured ring.
            GorillaSuperFx.Ring(at + Vector3.up * 0.04f, new Color(0.7f, 0.64f, 0.56f), size * 1.1f, 0.6f);
            if (activeSig == Signature.AbsoluteZero || activeSig == Signature.WintersThrone)
            {
                GorillaIce.Shatter(at + Vector3.up * 0.3f, size * 0.6f, 14);
                GorillaIce.Mist(at + Vector3.up * 0.2f, size * 0.8f, 6);
            }
            else GorillaSuperFx.Flash(at + Vector3.up * 0.5f, c, size * 0.7f, 0.25f);
            SuperImpact?.Invoke(this, at, size, c);
            SuperSlowMo?.Invoke(0.25f, 0.45f);
            Hitstop(0.12f);
        }

        /// The last blow: the real damage, and they're left lying in the crater.
        private void Finish(float damage)
        {
            var victim = opponent;
            Vector3 spot = ClampToArena(victim.transform.position);
            victim.LetGo();
            victim.IsBlocking = false; // a super can't be blocked
            victim.transform.position = spot;
            if (victim.body != null) victim.body.localPosition = Vector3.zero;
            victim.TakeHit(damage * Strength * power, true, 0.5f, transform.position, special: true, force: damage);
            // Start the knockdown already lying down, so they don't stand up first just to fall again.
            if (!victim.IsKO && victim.Current == victim.moves.knockdown)
            {
                victim.anim.Skip(0.6f);
                victim.moveElapsed = victim.moveDuration * 0.6f;
            }
            victim.Knockback(wildDir, 3f);
            wildPhase = 50;
            wildAt = moveElapsed;
            Lift(0f);
            if (pose != null) pose.ResetLift(); // on his feet for the show-off (see GorillaBody.ResetLift)
            // Stay where the last blow left him (no jump to a new spot): only step out if he's standing in them.
            Vector3 away = transform.position - spot; away.y = 0f;
            if (away.magnitude < Gap) transform.position = ClampToArena(spot + (away.sqrMagnitude > 1e-4f ? away.normalized : -wildDir) * Gap);
            // (the gorilla's at its own speed, so his arms stay up through his roar; see GorillaJaw)
            // Not the Victory clip for the others: it walks off and throws, so it jumps when it's cut short.
            if (fighterId == "gorilla") anim.Play(Clip("Victory", "Flex", "RoarMutant", "Taunt"), false, 1f, true, 0.25f);
            else anim.Play(human ? Clip("Flex", "Taunt", "SwordPowerUp") : Clip("Flex", "RoarMutant", "Taunt", "SwordPowerUp"), false, 1.2f, true, 0.25f);
        }

        /// After the slam: a moment to show off, then back to the fight.
        private bool ShowingOff()
        {
            if (wildPhase != 50) return false;
            float t = moveElapsed - wildAt;
            SuperFocus = Vector3.Lerp(transform.position, opponent.transform.position, 0.5f) + Vector3.up * 1.1f;
            SuperDistance = Mathf.Lerp(SuperDistance, 8f, Dt * 2f);
            // The gorilla roars after Canopy Crash: long enough for the whole roar (GorillaJaw's ease in, hold, ease out).
            TurnToward(ToOpponent); // turns round smoothly instead of snapping to face them
            if (t > (fighterId == "gorilla" ? GorillaJaw.RoarIn + GorillaJaw.RoarHold + GorillaJaw.RoarOut : 0.75f)) EndWild();
            return true;
        }

        private void SuperCleanup()
        {
            if (twister != null) Destroy(twister);
            twister = null;
            superLift = 0f;
        }

        // ----- Gorilla: Canopy Crash -----
        // Hurls them straight up past the treetops, leaps after them, and hammers them back down with both fists.

        private void RunCanopyCrash()
        {
            if (ShowingOff()) return;
            float t = moveElapsed - wildAt;
            const float apex = 7f;
            Vector3 under = superBase;
            if (wildPhase == 3)
            {
                // The heave: an uppercut that lifts them off their feet.
                if (Fresh()) anim.Play(Clip("Uppercut", "PowerPunch"), false, 1.3f);
                HoldAt(under, Mathf.Lerp(0f, 0.4f, t / 0.25f), Quaternion.LookRotation(-wildDir));
                SuperFocus = under + Vector3.up * 1.4f;
                SuperDistance = 6f;
                if (t < 0.25f) return;
                WildDamage(4f, opponent.transform.position + Vector3.up * opponent.height * 0.6f);
                GorillaSuperFx.Flash(opponent.transform.position + Vector3.up * opponent.height * 0.6f, Color.white, 0.8f);
                opponent.anim.Play(opponent.anim.Has("KnockDown") ? "KnockDown" : "HitHead", false, 0.5f);
                if (opponent.pose != null) opponent.pose.free = true;
                wildPhase = 4;
                wildAt = moveElapsed;
                return;
            }
            if (wildPhase == 4)
            {
                // Up they go, spinning. The gorilla crouches and jumps after them.
                float k = Mathf.Clamp01(t / 0.9f);
                float y = 0.4f + (apex - 0.4f) * (1f - (1f - k) * (1f - k));
                HoldAt(under, y, Tumble(t * 420f));
                if (t > 0.35f)
                {
                    if (anim.CurrentClip != Clip("Flex", "RoarMutant")) anim.Play(Clip("Flex", "RoarMutant"), false, 1.2f);
                    float j = Mathf.Clamp01((t - 0.35f) / 0.75f);
                    Lift((apex + 1.6f) * (1f - (1f - j) * (1f - j)));
                    Slide(wildDir * Mathf.Max(0f, Vector3.Dot(under - wildDir * 0.4f - transform.position, wildDir)) * Dt * 3f);
                }
                SuperFocus = Vector3.Lerp(under + Vector3.up * 1.2f, under + Vector3.up * (y * 0.75f), k);
                SuperDistance = 7f + y * 0.6f;
                SuperYaw = Mathf.Lerp(0f, 18f, k);
                if (t < 1.1f) return;
                wildPhase = 5;
                wildAt = moveElapsed;
                SuperSlowMo?.Invoke(0.3f, 0.5f); // hang time at the top
                return;
            }
            if (wildPhase == 5)
            {
                // At the top: both fists come up over the head...
                if (Fresh2()) anim.Play(Clip("HammerSmash", "StaffSmash", "PowerPunch"), false, 1f);
                HoldAt(under, apex, Quaternion.Slerp(Tumble(470f), OnBack, Mathf.Clamp01(t / 0.25f)));
                Lift(apex + 1.6f);
                anim.Speed = t < 0.25f ? 0.15f : 1.6f;
                SuperFocus = under + Vector3.up * (apex + 0.6f);
                SuperDistance = 7.5f;
                if (t < 0.32f) return;
                // ...and down like a hammer.
                WildDamage(5f, opponent.transform.position + Vector3.up * 0.3f);
                GorillaSuperFx.Flash(opponent.transform.position + Vector3.up * 0.5f, SuperColor(activeSig), 1.4f);
                GorillaSuperFx.Ring(opponent.transform.position + Vector3.up * 0.6f, SuperColor(activeSig), 0.6f, 0.35f, Vector3.up);
                wildPhase = 6;
                wildAt = moveElapsed;
                return;
            }
            if (wildPhase == 6)
            {
                // Rocketing down together.
                float k = Mathf.Clamp01(t / 0.3f);
                float y = Mathf.Lerp(apex, 0f, k * k);
                HoldAt(under, y, OnBack);
                Lift(y + 1.1f);
                anim.Speed = 0.2f;
                SuperFocus = under + Vector3.up * Mathf.Max(1f, y * 0.6f);
                SuperDistance = Mathf.Lerp(7.5f, 8.5f, k);
                if (k < 1f) return;
                Impact(under, 2.2f);
                Finish(16f);
            }
        }

        // ----- Dino: Meteor Stomp -----
        // A tail swing pops them up, he leaps far above them and comes down like a burning meteor, feet first.

        private void RunMeteorStomp()
        {
            if (ShowingOff()) return;
            float t = moveElapsed - wildAt;
            const float apex = 5.5f, top = 10f;
            Vector3 under = superBase;
            if (wildPhase == 3)
            {
                if (Fresh()) anim.Play(Clip("TailSmack", "Sweep", "Uppercut"), false, 1.3f);
                SuperFocus = under + Vector3.up * 1.5f;
                SuperDistance = 7f;
                TurnToward(wildDir);
                HoldAt(under, 0f, Quaternion.LookRotation(-wildDir));
                if (t < 0.32f) return;
                WildDamage(4f, opponent.transform.position + Vector3.up * opponent.height * 0.4f);
                opponent.anim.Play(opponent.anim.Has("KnockDown") ? "KnockDown" : "HitHead", false, 0.5f);
                if (opponent.pose != null) opponent.pose.free = true;
                SuperImpact?.Invoke(this, opponent.transform.position + Vector3.up, 0.6f, SuperColor(activeSig));
                wildPhase = 4;
                wildAt = moveElapsed;
                return;
            }
            if (wildPhase == 4)
            {
                // They spin up. He crouches, then launches himself way past them.
                float k = Mathf.Clamp01(t / 0.8f);
                float y = apex * (1f - (1f - k) * (1f - k));
                HoldAt(under, y, Tumble(t * 380f));
                if (t > 0.3f)
                {
                    if (anim.CurrentClip != Clip("Flex", "RoarMutant")) anim.Play(Clip("Flex", "RoarMutant"), false, 1.2f);
                    float j = Mathf.Clamp01((t - 0.3f) / 0.8f);
                    Lift(top * (1f - (1f - j) * (1f - j)));
                    transform.position = ClampToArena(Vector3.Lerp(transform.position, under - wildDir * 0.2f, Dt * 2.5f));
                }
                SuperFocus = under + Vector3.up * Mathf.Lerp(1.5f, apex + 1f, k);
                SuperDistance = Mathf.Lerp(7f, 11f, k);
                SuperYaw = Mathf.Lerp(0f, -20f, k);
                if (t < 1.1f) return;
                wildPhase = 5;
                wildAt = moveElapsed;
                SuperSlowMo?.Invoke(0.3f, 0.45f);
                // Catching fire on the way down, feet first.
                if (flames != null) Destroy(flames.gameObject);
                flames = GorillaStage.Flames(body != null ? body : transform, Vector3.up * 0.5f * height, new Vector3(0.6f, height * 0.6f, 0.6f), 120f, 0.7f);
                burnUntil = GorillaClock.time + 1.2f;
                anim.Play(Clip("FootStomp", "KickFront", "JumpSlam"), false, 1f);
                anim.Skip(0.35f);
                return;
            }
            if (wildPhase == 5)
            {
                // The meteor: straight down onto them, then on down to the floor with them under his feet.
                float k = Mathf.Clamp01(t / 0.45f);
                float y = Mathf.Lerp(top, 0f, k * k);
                float theirs = Mathf.Min(apex, y);
                HoldAt(under, theirs, theirs < apex ? OnBack : Tumble(400f + t * 300f));
                Lift(y + (y <= apex ? 0.2f : 0f));
                anim.Speed = 0.15f;
                if (theirs < apex && wildCount < 2)
                {
                    WildDamage(5f, opponent.transform.position + Vector3.up * 0.4f);
                    GorillaSuperFx.Flash(opponent.transform.position + Vector3.up * 0.4f, SuperColor(activeSig), 1.6f);
                }
                if (GorillaClock.frame % 2 == 0) GorillaSuperFx.Flash(transform.position + Vector3.up * (superLift + height * 0.7f), new Color(1f, 0.5f, 0.1f), 0.9f, 0.25f);
                SuperFocus = under + Vector3.up * Mathf.Max(1.2f, y * 0.55f);
                SuperDistance = Mathf.Lerp(11f, 9f, k);
                if (k < 1f) return;
                Impact(under, 2.6f);
                Finish(16f);
            }
        }

        // ----- Hedgehog: Twister Ride -----
        // Runs rings so fast it whips up a twister that lifts them sky-high, then jumps on and surfs them down into the floor.

        private void RunTwisterRide()
        {
            if (ShowingOff()) return;
            float t = moveElapsed - wildAt;
            const float apex = 6.5f;
            Vector3 centre = superBase;
            if (wildPhase == 3)
            {
                // Laps round them, faster and faster. The dust starts to spin up.
                if (Fresh())
                {
                    anim.Play(Clip("RunArc", moves.runClip, moves.walkClip), true, 3.2f);
                    twister = GorillaSuperFx.Twister(centre, apex + 1.5f, 2.2f);
                    if (opponent.pose != null) opponent.pose.free = true;
                    opponent.anim.Play(opponent.anim.Has("Dizzy") ? "Dizzy" : "HitHead", true, 2f);
                }
                float laps = t * t * 2.2f + t * 2.5f;
                float a = laps * Mathf.PI * 2f;
                float r = 1.5f * Mathf.Max(1f, opponent.scale);
                Vector3 round = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                transform.position = centre + round * r;
                if (body != null) body.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)));
                float lift = Mathf.Clamp01((t - 0.5f) / 1.1f);
                float y = apex * lift * lift * (3f - 2f * lift);
                HoldAt(centre, y, Quaternion.Euler(0f, t * 900f, 0f) * Quaternion.LookRotation(-wildDir));
                if ((int)(laps * 2f) > wildCount && wildCount < 5) WildDamage(1.2f, opponent.transform.position + Vector3.up * opponent.height * 0.5f);
                SuperFocus = centre + Vector3.up * Mathf.Lerp(1.3f, y * 0.7f + 1f, lift);
                SuperDistance = Mathf.Lerp(7f, 11f, lift);
                SuperYaw = Mathf.Sin(t * 1.2f) * 14f;
                if (t < 1.65f) return;
                wildPhase = 4;
                wildAt = moveElapsed;
                transform.position = ClampToArena(centre - wildDir * 1.4f);
                FaceAlong(wildDir);
                anim.Play(Clip("FlipOver", "Backflip", "JumpAttack"), false, 1.1f);
                return;
            }
            if (wildPhase == 4)
            {
                // A huge flip up to them. They stop spinning and lie flat, face down: a surfboard.
                float k = Mathf.Clamp01(t / 0.55f);
                HoldAt(centre, apex, Quaternion.Slerp(Quaternion.LookRotation(-wildDir), Quaternion.LookRotation(wildDir) * Quaternion.Euler(90f, 0f, 0f), k));
                Lift((apex + 0.35f) * (1f - (1f - k) * (1f - k)));
                transform.position = ClampToArena(Vector3.Lerp(centre - wildDir * 1.4f, centre, k));
                SuperFocus = centre + Vector3.up * (apex * 0.75f);
                SuperDistance = 10f;
                if (k < 1f) return;
                WildDamage(3f, opponent.transform.position + Vector3.up * 0.4f);
                GorillaSuperFx.Flash(opponent.transform.position + Vector3.up * 0.4f, SuperColor(activeSig), 1f);
                anim.Play(Clip("GuardBlock", "FightIdle", "Idle"), true, 1f);
                if (twister != null) Destroy(twister);
                // Surf the way with more room, so the crash doesn't land in the ropes.
                float room = arenaHalfWidth - Vector3.Dot(centre, wildDir);
                if (room < 3f && arenaHalfWidth + Vector3.Dot(centre, wildDir) > room) wildDir = -wildDir;
                wildPhase = 5;
                wildAt = moveElapsed;
                SuperSlowMo?.Invoke(0.35f, 0.35f);
                return;
            }
            if (wildPhase == 5)
            {
                // Surfing them down a long slope to a crash landing.
                const float ride = 0.95f;
                float k = Mathf.Clamp01(t / ride);
                float run = Mathf.Clamp(arenaHalfWidth - 1.3f - Vector3.Dot(centre, wildDir), 1.5f, 4.5f);
                Vector3 to = ClampToArena(centre + wildDir * run);
                Vector3 ground = Vector3.Lerp(centre, to, k);
                float y = apex * (1f - k * k);
                HoldAt(ground, y, Quaternion.LookRotation(wildDir) * Quaternion.Euler(Mathf.Lerp(90f, 70f, k), 0f, 0f));
                transform.position = ClampToArena(ground);
                Lift(y + opponent.Radius * 0.6f);
                if (body != null) body.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(-70f, Vector3.up) * wildDir); // side-on, like a surfer
                if (GorillaClock.frame % 3 == 0) GorillaSuperFx.Streak(opponent.transform.position, opponent.transform.position - wildDir * 1.5f + Vector3.up * 0.4f, SuperColor(activeSig), 0.18f, 0.2f);
                SuperFocus = ground + Vector3.up * Mathf.Max(1.2f, y * 0.6f);
                SuperDistance = 9f;
                SuperYaw = Mathf.Lerp(0f, 20f, k);
                if (k < 1f) return;
                superBase = to;
                Impact(to, 2f);
                Finish(15f);
                // Hop off the wreck.
                anim.Play(Clip("Backflip", "Taunt", "Victory"), false, 1.3f);
                transform.position = ClampToArena(to - wildDir * 1.6f);
            }
        }

        // ----- Ninja: Hundred Shadows -----
        // A rising cut throws them up, he vanishes, shadows strike from every side, and he drops out of the sky in one axe kick.

        private void RunHundredShadows()
        {
            if (ShowingOff()) return;
            float t = moveElapsed - wildAt;
            const float apex = 5.5f;
            Vector3 under = superBase;
            Color c = SuperColor(activeSig);
            if (wildPhase == 3)
            {
                if (Fresh()) anim.Play(Clip("Uppercut", "SwordHeavy"), false, 1.3f);
                SuperFocus = under + Vector3.up * 1.4f;
                SuperDistance = 6f;
                HoldAt(under, 0f, Quaternion.LookRotation(-wildDir));
                if (t < 0.28f) return;
                WildDamage(4f, opponent.transform.position + Vector3.up * opponent.height * 0.6f);
                GorillaSlash.At(opponent.transform.position + Vector3.up * opponent.height * 0.6f, 1f, 2, c);
                opponent.anim.Play(opponent.anim.Has("KnockDown") ? "KnockDown" : "HitHead", false, 0.4f);
                if (opponent.pose != null) opponent.pose.free = true;
                wildPhase = 4;
                wildAt = moveElapsed;
                return;
            }
            if (wildPhase == 4)
            {
                // Up they go. He's gone in a puff of smoke.
                float k = Mathf.Clamp01(t / 0.6f);
                float y = apex * (1f - (1f - k) * (1f - k));
                HoldAt(under, y, Tumble(t * 300f));
                if (t > 0.2f && hidden.Count == 0)
                {
                    GorillaSlash.Puff(transform.position + Vector3.up * height * 0.5f, height);
                    foreach (var r in GetComponentsInChildren<Renderer>())
                        if (r.enabled && r.GetComponent<GorillaSuperFx>() == null) { r.enabled = false; hidden.Add(r); }
                }
                SuperFocus = under + Vector3.up * Mathf.Lerp(1.4f, apex, k);
                SuperDistance = Mathf.Lerp(6f, 8.5f, k);
                if (t < 0.6f) return;
                wildPhase = 5;
                wildAt = moveElapsed;
                return;
            }
            if (wildPhase == 5)
            {
                // Shadows from every side: eight dashes too fast to see.
                const int dashes = 8;
                const float every = 0.11f;
                HoldAt(under, apex + Mathf.Sin(t * 30f) * 0.08f, Tumble(300f) * Quaternion.Euler(0f, Mathf.Sin(t * 47f) * 12f, Mathf.Cos(t * 39f) * 12f));
                Vector3 mid = opponent.transform.position + Vector3.up * opponent.height * 0.45f;
                if (t >= shadowHits * every && shadowHits < dashes)
                {
                    float a = shadowHits * 137.5f * Mathf.Deg2Rad;
                    // In the flat fight the dashes stay across the screen, so the camera sees all of them.
                    Vector3 across = flat ? new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.8f, -0.3f) : new Vector3(Mathf.Cos(a), Mathf.Sin(a * 1.7f) * 0.6f, Mathf.Sin(a));
                    across.Normalize();
                    GorillaSuperFx.Streak(mid - across * 3f, mid + across * 3f, c, 0.12f, 0.28f);
                    GorillaSlash.At(mid, 0.9f, 1, Color.white);
                    WildDamage(1f, mid);
                    shadowHits++;
                }
                SuperFocus = under + Vector3.up * apex;
                SuperDistance = 7f;
                SuperYaw = Mathf.Lerp(0f, 25f, t / (dashes * every));
                if (t < dashes * every + 0.1f) return;
                // Back in sight, right above them, already flipping into the kick.
                foreach (var r in hidden) if (r != null) r.enabled = true;
                hidden.Clear();
                transform.position = ClampToArena(under - wildDir * 0.35f);
                Lift(apex + 1.8f);
                FaceAlong(wildDir);
                GorillaSlash.Puff(transform.position + Vector3.up * (superLift + height * 0.5f), height);
                anim.Play(Clip("FlipSlash", "RunFlipSlash", "JumpAttack"), false, 1.2f);
                anim.Skip(0.35f);
                wildPhase = 6;
                wildAt = moveElapsed;
                SuperSlowMo?.Invoke(0.3f, 0.4f);
                return;
            }
            if (wildPhase == 6)
            {
                // The axe kick drives them down.
                float k = Mathf.Clamp01((t - 0.12f) / 0.3f);
                float y = Mathf.Lerp(apex, 0f, k * k);
                HoldAt(under, y, Quaternion.Slerp(Tumble(300f), OnBack, Mathf.Clamp01(t / 0.15f)));
                Lift(y + (k > 0f ? 1f : 1.8f));
                if (k > 0f && wildCount < 10)
                {
                    WildDamage(3f, opponent.transform.position + Vector3.up * 0.4f);
                    GorillaSuperFx.Flash(opponent.transform.position + Vector3.up * 0.4f, c, 1.2f);
                    wildCount = 10;
                }
                anim.Speed = 0.5f;
                SuperFocus = under + Vector3.up * Mathf.Max(1.1f, y * 0.6f);
                SuperDistance = 8f;
                if (k < 1f) return;
                Impact(under, 1.8f);
                Finish(15f);
                anim.Play(Clip("SwordGuard", "Victory", "Idle"), false, 1f);
            }
        }
    }
}
