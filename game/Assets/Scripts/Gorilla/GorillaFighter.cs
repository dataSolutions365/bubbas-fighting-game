using System;
using Bubba.Abilities;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// What a gorilla wants to do this frame. The keyboard fills it for the
    /// player, and GorillaCpu fills it for the computer.
    public struct GorillaCommand
    {
        /// Which way to walk, in world space (length 0 to 1). The fighter works out
        /// forward, backward and sideways from where the opponent is.
        public Vector3 worldMove;
        public bool swing;   // light punch (J)
        public bool heavy;   // power punch (U)
        public bool hammer;  // hammer swing (H)
        public bool low;     // held: aim punches and kicks low (F)
        public bool kick, flipKick, slam, lunge, taunt;
        public bool signature; // this fighter's own special (Q)
        public bool ultimate;  // its wildest special (G)
        public bool super;     // its cinematic super, a full meter (V)
        public bool grab;    // grapple (O)
        public bool block;   // held
        public bool duck;    // held: crouch down so high punches and kicks go over (joystick down)
        /// Walking away from the opponent puts the guard up when they attack (the player's joystick).
        public bool backBlocks;
        public bool pickUp;  // grab a dropped weapon
        public int special;  // -1 none, 0 or 1 = which equipped special
        public static GorillaCommand None => new GorillaCommand { special = -1 };
        public bool AnyAttack => swing || heavy || hammer || kick || flipKick || slam || lunge || grab || signature || ultimate || super || special >= 0;
    }

    /// One move: which animation it plays and, for attacks, how much it hurts.
    [Serializable]
    public class GorillaMove
    {
        [Tooltip("Animation name inside the model file.")]
        public string clip;
        [Tooltip("Playback speed. 2 = twice as fast.")]
        public float speed = 1f;
        [Tooltip("Metres the gorilla moves forward during the move (negative = backward).")]
        public float travel;
        [Tooltip("Health taken from the other gorilla when it lands. 0 = not an attack.")]
        public float damage;
        [Tooltip("How close (metres, centre to centre) the other gorilla must be for the hit to land.")]
        public float range;
        [Tooltip("When in the move the hit lands: 0 = start, 1 = end.")]
        [Range(0f, 1f)] public float hitAt = 0.5f;
        [Tooltip("Seconds before this move can be used again.")]
        public float cooldown;
        [Tooltip("Tick to knock the other gorilla down instead of just making it flinch.")]
        public bool bigHit;
        [Tooltip("Chance (0 to 1) that a clean hit knocks the weapon out of the other gorilla's hand.")]
        [Range(0f, 1f)] public float disarmChance;
        [Tooltip("Tick for moves that go up and over: the gorilla can pass through (over) the other one.")]
        public bool passThrough;
        [Tooltip("End the move early (0 to 1), e.g. to skip a fall at the end of the animation.")]
        [Range(0.1f, 1f)] public float endAt = 1f;
        [Tooltip("What does the hitting: LeftHand, RightHand, LeftFoot or RightFoot. Empty = whole body.")]
        public string limb = "";
        [Tooltip("What it aims for: Head, Spine1 (belly) or LeftLeg.")]
        public string aimAt = "Spine1";
        [Tooltip("Extra reach past the hand, for the hammer (metres).")]
        public float weaponReach;
        [Tooltip("How far the fighter may step in to make the hit connect (metres).")]
        public float stepIn = 0.7f;
        [Tooltip("For jumps: the part of the move spent off the floor (0 to 1).")]
        public float airFrom = 0.1f, airTo = 0.85f;
        [Tooltip("Tick for jumps that bump into the other fighter instead of passing over.")]
        public bool solid;
        [Tooltip("This is a special ability (set by the game).")]
        public bool special;
        [Tooltip("Hits someone lying on the floor (a stomp).")]
        public bool groundHit;

        public GorillaMove(string clip, float speed, float travel = 0f, float damage = 0f, float range = 0f,
                           float hitAt = 0.5f, float cooldown = 0f, bool bigHit = false, float disarmChance = 0f)
        {
            this.clip = clip; this.speed = speed; this.travel = travel; this.damage = damage;
            this.range = range; this.hitAt = hitAt; this.cooldown = cooldown; this.bigHit = bigHit;
            this.disarmChance = disarmChance;
        }

        public GorillaMove() { }

        public GorillaMove Copy() => (GorillaMove)MemberwiseClone();
    }

    /// All the numbers for one gorilla. Edit them on the "Gorilla Arena"
    /// object in the scene (Inspector, "Moves"), even while the game is playing.
    [Serializable]
    public class GorillaMoveSet
    {
        public float maxHealth = 100f;
        [Tooltip("Idle and walk animations.")]
        public string idleClip = "FightIdle";
        [Tooltip("Fists-up stance used when the other fighter is close.")]
        public string guardClip = "BoxIdle";
        public string walkClip = "GorillaWalk";
        [Tooltip("Metres the walk animation covers in one loop.")]
        public float walkLoopDistance = 1.13f;
        [Tooltip("1 = the walk animation's own speed.")]
        public float walkSpeed = 1.3f;
        [Tooltip("Run animation, used when far from the other fighter and heading toward it.")]
        public string runClip = "GorillaRun";
        [Tooltip("Metres the run animation covers in one loop.")]
        public float runLoopDistance = 1.24f;
        public float runSpeed = 1.1f;
        public float runWhenFartherThan = 3.5f;
        [Tooltip("Covers this much more ground than the legs do (for very fast fighters).")]
        public float runBoost = 1f, walkBoost = 1f;
        [Tooltip("Animation while dazed or dizzy.")]
        public string dizzyClip = "Dizzy";
        [Tooltip("Seconds after a combo move ends in which pressing the same button again does the next hit.")]
        public float comboWindow = 0.45f;

        [Header("Punches (J light, U heavy, hold F for low)")]
        public GorillaMove jab = new GorillaMove("Jab", 1f, damage: 3f, hitAt: 0.5f) { limb = "LeftHand", aimAt = "Head" };
        public GorillaMove cross = new GorillaMove("Cross", 1f, damage: 5f, hitAt: 0.25f) { limb = "RightHand", aimAt = "Head" };
        public GorillaMove hook = new GorillaMove("Hook", 1f, damage: 6f, hitAt: 0.33f) { limb = "LeftHand", aimAt = "Head" };
        public GorillaMove body = new GorillaMove("BodyJab", 1f, damage: 3f, hitAt: 0.54f) { limb = "LeftHand", aimAt = "Spine1" };
        public GorillaMove body2 = new GorillaMove("BodyCross", 1f, damage: 5f, hitAt: 0.24f) { limb = "RightHand", aimAt = "Spine1" };
        public GorillaMove power = new GorillaMove("PowerPunch", 1.25f, damage: 10f, hitAt: 0.5f, disarmChance: 0.25f) { limb = "LeftHand", aimAt = "Head", stepIn = 1f };
        public GorillaMove uppercut = new GorillaMove("Uppercut", 1.1f, damage: 12f, hitAt: 0.3f, bigHit: true, disarmChance: 0.35f) { limb = "RightHand", aimAt = "Head" };
        [Header("Hammer (H, H)")]
        public GorillaMove swing = new GorillaMove("HammerSmash", 1.1f, damage: 13f, hitAt: 0.46f, disarmChance: 0.2f) { limb = "RightHand", weaponReach = 0.75f };
        public GorillaMove swing2 = new GorillaMove("HammerSide", 1.1f, damage: 11f, hitAt: 0.46f, bigHit: true, disarmChance: 0.3f) { limb = "RightHand", weaponReach = 0.75f };
        [Header("Kicks (K, K, K, hold F for low)")]
        public GorillaMove lowKick = new GorillaMove("KickFront", 1.35f, damage: 4f, hitAt: 0.45f) { limb = "RightFoot", aimAt = "LeftLeg" };
        [Tooltip("Follows a low kick and takes the legs out.")]
        public GorillaMove sweep = new GorillaMove("Sweep", 1.4f, damage: 8f, hitAt: 0.42f, bigHit: true) { limb = "RightFoot", aimAt = "LeftLeg" };
        public GorillaMove kick1 = new GorillaMove("FrontKick", 1.2f, damage: 6f, hitAt: 0.42f) { limb = "RightFoot", aimAt = "Spine1" };
        public GorillaMove kick2 = new GorillaMove("HighKick", 1.3f, damage: 8f, hitAt: 0.46f) { limb = "RightFoot", aimAt = "Head", stepIn = 1.1f };
        public GorillaMove kick3 = new GorillaMove("SpinKick", 1.3f, damage: 11f, hitAt: 0.6f, bigHit: true, disarmChance: 0.3f) { limb = "LeftFoot", aimAt = "Spine2" };
        [Tooltip("Used instead of the first kick when the fighters are chest to chest.")]
        public GorillaMove knee = new GorillaMove("Knee", 1.2f, damage: 7f, hitAt: 0.32f) { limb = "LeftLeg", aimAt = "Spine1" };
        [Header("Big moves (I, W, L)")]
        public GorillaMove flipKick = new GorillaMove("FlipKick", 1.4f, travel: 0.8f, damage: 14f, range: 1.7f, hitAt: 0.49f, cooldown: 1.5f, bigHit: true, disarmChance: 0.4f) { passThrough = true, endAt = 0.72f };
        public GorillaMove slam = new GorillaMove("JumpAttack", 1.6f, travel: 1.05f, damage: 14f, range: 1.6f, hitAt: 0.5f, cooldown: 1f, bigHit: true, disarmChance: 0.35f) { passThrough = true };
        [Tooltip("Charge (L): run at the other fighter and finish with this punch.")]
        public GorillaMove lunge = new GorillaMove("PowerPunch", 1.3f, damage: 14f, hitAt: 0.5f, cooldown: 2.5f, bigHit: true, disarmChance: 0.5f) { limb = "LeftHand", aimAt = "Head", stepIn = 1.2f };

        [Header("Block (hold S)")]
        public GorillaMove block = new GorillaMove("GuardBlock", 1f);
        [Tooltip("Blocked hits do this much of their damage.")]
        [Range(0f, 1f)] public float blockedDamage = 0.2f;
        [Tooltip("Blocked specials do this much of their damage, and no knockdown or dizziness.")]
        [Range(0f, 1f)] public float blockedSpecialDamage = 0.4f;
        [Tooltip("Guard (out of 100) lost for each point of damage blocked.")]
        public float guardDrainPerDamage = 1.5f;
        [Tooltip("Guard lost for blocking a special.")]
        public float specialGuardDrain = 60f;

        [Header("Special meter (fills when you land hits)")]
        public float specialMax = 100f;
        [Tooltip("Meter gained per point of damage you deal.")]
        public float specialPerDamageDealt = 1.1f; // about one super and one heavy special in a whole fight
        [Tooltip("Meter gained per point of damage you take.")]
        public float specialPerDamageTaken = 0.5f;
        [Tooltip("Special ability damage numbers are made for 1000 health; this shrinks them for gorilla health.")]
        public float abilityDamageScale = 0.2f;
        public GorillaMove roar = new GorillaMove("RoarMutant", 2.0f, hitAt: 0.22f) { special = true };
        public GorillaMove flex = new GorillaMove("Flex", 2.2f) { special = true };

        [Header("Getting hit")]
        [Tooltip("Small hits play one of these at random.")]
        public string[] headFlinchClips = { "HitHead" };
        public string[] bodyFlinchClips = { "HitStomach", "HitRib" }; // HitBody ends lying down and lurches forward: not a flinch
        public float flinchSpeed = 1.6f;
        [Tooltip("Big hits knock the gorilla down with this, then it gets up.")]
        public GorillaMove knockdown = new GorillaMove("KnockDown", 1.2f);
        public GorillaMove getUp = new GorillaMove("Roll", 1.3f);
        public GorillaMove dying = new GorillaMove("Dying", 1.2f);

        [Header("Taunts (T)")]
        public string[] tauntClips = { "Taunt", "Capoeira" };
    }


    /// One 3D gorilla in the ring. It moves anywhere on the floor (X and Z),
    /// turns to face the other gorilla when it's free, and can be hit from
    /// behind when it isn't facing the attacker.
    public partial class GorillaFighter : MonoBehaviour
    {
        public GorillaMoveSet moves = new GorillaMoveSet();
        [Tooltip("Half the ring's width: gorillas stay inside -this..+this on X and Z.")]
        public float arenaHalfWidth = 6.3f;
        /// The two special abilities this gorilla can use when the meter is full.
        public AbilityDefinition[] specials = new AbilityDefinition[2];
        [Tooltip("Hits on the back do this much more damage and can't be blocked.")]
        public float backHitMultiplier = 1.5f;
        [Tooltip("The assassin's bonus: his hits from behind do this much more again.")]
        public float backstab = 1f;
        [Tooltip("Degrees per second the gorilla turns to face the other one.")]
        public float turnSpeed = 540f;

        public GorillaFighter opponent;
        public GorillaAnimator anim;
        /// The model's pivot, turned to face where the gorilla looks.
        public Transform body;
        /// The hammer in the gorilla's hand (hidden when it gets knocked away).
        public Renderer weapon;
        /// How much bigger the gorilla is in the game than in its model file.
        public float scale = 1f;
        public string displayName = "Jacke Nelson";
        public string fighterId = "gorilla";
        public float height = 1.9f;

        private float health;
        public float Health
        {
            get => health;
            private set
            {
                // The last one standing at the end isn't knocked out yet: they're left dazed for the winner to finish.
                if (value <= 0f && spareAtZero && health > 0f) { value = 0.01f; Spared = true; }
                health = value;
            }
        }
        /// Set by the arena: a knockout blow leaves this fighter standing, dazed (see FINISH THEM).
        [System.NonSerialized] public bool spareAtZero;
        public bool Spared { get; private set; }

        /// Dazed on their feet, waiting to be finished.
        public void Daze(float seconds)
        {
            Current = null;
            IsBlocking = false;
            stunnedUntil = Time.time + seconds;
        }

        /// The real knockout after FINISH THEM (or when nobody finishes them).
        public void KnockOut(bool fall = true)
        {
            spareAtZero = false;
            Spared = false;
            Health = 0f;
            if (fall) Collapse();
        }

        /// Starts the fall again from the top (a finisher that froze them mid-fall and lets them drop now).
        public void FallFromTop() => Collapse();

        /// Down now, if they're still on their feet (a finisher that lets them stand until it hits them).
        public void FallNow()
        {
            if (Current != moves.dying) Collapse();
        }
        public float Special { get; private set; }
        /// At least one bar of the meter is full, so some special can be used.
        public bool SpecialReady => Bars >= 1 && !Overheated;
        public bool IsKO => Health <= 0f;
        public bool IsBlocking { get; private set; }
        /// Crouched down: high punches and kicks go over the head.
        public bool IsDucking { get; private set; }
        private float crouch; // 0 standing, 1 all the way down, eased so the body sinks and rises smoothly
        public bool IsDown => flung || Current == moves.knockdown || Current == moves.getUp;
        /// Still has its hammer, in the hand or on its back.
        public bool HasWeapon { get; private set; }
        /// The hammer is in its hand, so it can be knocked away.
        public bool HammerDrawn { get; private set; }
        /// The hammer as it hangs on the back while boxing.
        public GameObject backHammer;
        public GorillaBody pose;
        /// How thick the body is, front to centre.
        // How much room the body takes up. People are slimmer than a gorilla, so two of them can stand
        // closer together when they trade blows (0.42 kept them nearly a metre apart, which looked like a gap).
        public float Radius => (human ? 0.34f : 0.42f) * scale;
        public GorillaMove Current { get; private set; }
        public bool IsAttacking => Current != null && Current.damage > 0f && !hitDone;
        /// In the air over the other gorilla (jump attack, flip kick, lunge).
        public bool IsAirborne => Current != null && Current.passThrough && Progress > Current.airFrom && Progress < Current.airTo;
        public float LungeReadyIn => Mathf.Max(0f, ReadyAt(moves.lunge) - Time.time);
        public string BuffText => Time.time < buffUntil ? buffName : null;
        public bool InHitstop => Time.time < hitstopUntil;
        /// Flat direction the gorilla's body faces.
        public Vector3 Forward
        {
            get
            {
                if (body == null) return Vector3.forward;
                var f = body.forward; f.y = 0f;
                return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
            }
        }
        /// Flat direction toward the other gorilla.
        public Vector3 ToOpponent
        {
            get
            {
                if (opponent == null) return Forward;
                var d = opponent.transform.position - transform.position; d.y = 0f;
                if (OnLine) return Mathf.Abs(d.x) > 0.01f ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : Forward.x < 0f ? Vector3.left : Vector3.right;
                return d.sqrMagnitude > 1e-6f ? d.normalized : Forward;
            }
        }
        public float Distance
        {
            get
            {
                if (opponent == null) return 99f;
                var d = opponent.transform.position - transform.position; d.y = 0f;
                return OnLine ? Mathf.Abs(d.x) : d.magnitude;
            }
        }

        /// victim, damage, was blocked
        public event Action<GorillaFighter, float, bool> GotHit;
        /// victim (hit from behind)
        public event Action<GorillaFighter> GotBackHit;
        /// The weapon flew out of this gorilla's hand.
        public event Action<GorillaFighter> WeaponDropped;
        /// attacker, ability name
        public event Action<GorillaFighter, string> UsedSpecial;

        private float moveDuration;
        private float moveElapsed;
        private bool hitDone;
        private Vector3 moveDir = Vector3.forward;
        private float stunUntilRaw;
        private float stunnedUntil
        {
            get => stunUntilRaw;
            set
            {
#if UNITY_EDITOR
                // Checks: every change, with who made it.
                if (StunLog != null && Mathf.Abs(value - stunUntilRaw) > 0.001f)
                {
                    var frames = new System.Diagnostics.StackTrace(1, false).GetFrames();
                    var who = new System.Text.StringBuilder();
                    for (int i = 0; frames != null && i < frames.Length && i < 5; i++) who.Append(i > 0 ? " < " : "").Append(frames[i].GetMethod()?.Name ?? "?");
                    StunLog.Add($"t={Time.time:0.00} {name}: until {stunUntilRaw:0.00} -> {value:0.00} by {who}");
                }
#endif
                stunUntilRaw = value;
            }
        }
#if UNITY_EDITOR
        public string StunCutBy { get; set; } = "";
        public static System.Collections.Generic.List<string> StunLog;
#endif
        private readonly System.Collections.Generic.Dictionary<GorillaMove, float> readyAt = new System.Collections.Generic.Dictionary<GorillaMove, float>();
        // Combos: pressing the same button again during or just after a combo move does the next one.
        private GorillaMove lastMove;
        private float lastMoveEnd = -99f;
        private GorillaMove queuedNext;
        private GorillaCommand later;
        private bool hasLater;
        // Buffs from Armor / PowerBuff / Haste specials.
        private float buffUntil;
        private string buffName;
        private float armorMul = 1f, powerMul = 1f, speedMul = 1f;
        /// Armor specials and the home arena boost: under 1 = takes less damage.
        private float damageTakenMul => armorMul / homeBoost;
        // Hitstop and knockback make hits feel heavy.
        private float hitstopUntil;
        private Vector3 knockVel;
        // A button pressed while busy is remembered for a moment.
        private GorillaCommand buffered = GorillaCommand.None;
        private float bufferedUntil;
        // Roar: blow the opponent back when the roar peaks.
        private bool roarPending;

        // ----- Signature specials (Q) -----
        public enum Signature { None, SkyPound, DizzyDash, FootSlam, WorldRun, Flurry, SpikyBall, ArenaSmash, SpeedKick, HornCharge, HornBeam, QuakeSlam, TailWhirl, ShadowStep, BladeStorm, Whirlwind, SkyCutter, Shuriken, HurricaneKick, CanopyCrash, MeteorStomp, TwisterRide, HundredShadows,
            MagmaLunge, Eruption, VolcanoCrown, TideDash, Riptide, ChromeTsunami, PistonPunch, MegatonDrop, SteelStorm,
            FrostBolt, GlacierSpikes, AbsoluteZero, Fireball,
            SawDash, BuzzSaw, SawStorm, JavelinThrow, GoldenLance, RoyalJoust, FireTornado,
            SawFrenzy, FrisbeeSaws, GatlingArms, MagnetPull, RocketStomp,
            SparkPlug, RocketFist, OverclockBarrage,
            FlameWave, ChromeWhip, MercuryGeyser, FrostNova, Blizzard, KnightsRiposte, JavelinRain }
        [Tooltip("This fighter's own special on Q: SkyPound (gorilla) or DizzyDash (hedgehog).")]
        public Signature signature = Signature.None;
        public static string SignatureName(Signature s) => s == Signature.SkyPound ? "Sky Pound" : s == Signature.DizzyDash ? "Dizzy Dash"
            : s == Signature.FootSlam ? "Rag Doll Slam" : s == Signature.WorldRun ? "Around the World" : s == Signature.Flurry ? "Punch Flurry"
            : s == Signature.SpikyBall ? "Spiky Ball" : s == Signature.ArenaSmash ? "Arena Smash" : s == Signature.SpeedKick ? "Speed Kick"
            : s == Signature.HornCharge ? "Horn Charge" : s == Signature.HornBeam ? "Horn Beam" : s == Signature.QuakeSlam ? "Quake Slam" : s == Signature.TailWhirl ? "Tail Whirl"
            : s == Signature.ShadowStep ? "Shadow Step" : s == Signature.BladeStorm ? "Blade Storm" : s == Signature.Whirlwind ? "Whirlwind" : s == Signature.SkyCutter ? "Sky Cutter"
            : s == Signature.Shuriken ? "Shuriken" : s == Signature.HurricaneKick ? "Hurricane Kick" : IsNewcomerSig(s) ? NewcomerName(s) : SuperName(s);
        /// The gorilla landed a Sky Pound (for the shockwave).
        public event Action<GorillaFighter> Pounded;
        public bool IsDizzy => Time.time < stunnedUntil;
        [Tooltip("Seconds the opponent stays dizzy after the Dizzy Dash ends.")]
        public float dizzySeconds = 3f;
        private bool sigActive;
        private bool sigHit;
        [Tooltip("How hard this fighter hits. 1 = the numbers in Moves.")]
        public float power = 1f;
        [Tooltip("Shop weapon: which strikes it strengthens (hammer, blade, fists, feet, jaws, tail). Empty = none.")]
        public string gear = "";
        [Tooltip("Shop weapon: damage multiplier on those strikes.")]
        public float gearBoost = 1f;

        /// How much the equipped shop weapon adds to this strike (1 = nothing).
        public float GearBoost(GorillaMove m)
        {
            if (m == null || string.IsNullOrEmpty(gear) || gearBoost == 1f) return 1f;
            bool match = gear switch
            {
                "hammer" => m.weaponReach > 0f && m.limb.EndsWith("Hand"),
                "blade" => m.limb == "SwordTip",
                "fists" => m.limb.EndsWith("Hand") && m.weaponReach <= 0f,
                "feet" => m.limb.EndsWith("Foot") || m.limb.EndsWith("Leg"),
                "jaws" => m.limb == "Head",
                "tail" => m.clip.Contains("Tail") || m.clip == "Sweep",
                _ => false,
            };
            return match ? gearBoost : 1f;
        }
        /// Blocking strength, 0 to 100. Blocked hits drain it; at 0 the guard breaks.
        public float Guard { get; private set; } = 100f;
        public bool GuardBroken { get; private set; }
        /// Using a special right now. The other fighter can't start one until it's over.
        public bool InSpecial => Current != null && (sigActive || Current.special);
        private bool SpecialLocked => (opponent != null && opponent.InSpecial) || Overheated;
        public event Action<GorillaFighter> GuardBroke;
        private bool lastBlocked;   // the last hit taken was blocked
        private bool dizzyTried;
        private bool charging;
        private float chargeUntil;
        private int chain;          // clean hits landed in a row in this combo
        private float stepTotal, stepDone;
        private bool connecting;    // this strike will reach: bend the limb onto the target
        private readonly System.Collections.Generic.Dictionary<string, Transform> bones = new System.Collections.Generic.Dictionary<string, Transform>();
        private readonly System.Collections.Generic.Dictionary<string, float> reach = new System.Collections.Generic.Dictionary<string, float>();

        public Transform Bone(string n)
        {
            if (bones.TryGetValue(n, out var t)) return t;
            foreach (var x in GetComponentsInChildren<Transform>()) if (x.name == n) { t = x; break; }
            return bones[n] = t;
        }

        /// Measures how far forward each strike gets at the moment it lands. Call before the animator starts.
        public void MeasureReach(GameObject model, System.Collections.Generic.IEnumerable<AnimationClip> clips)
        {
            foreach (var m in new[] { moves.jab, moves.cross, moves.hook, moves.body, moves.body2, moves.power, moves.sweep, moves.knee, moves.uppercut, moves.swing, moves.swing2,
                                      moves.lowKick, moves.kick1, moves.kick2, moves.kick3, moves.lunge })
            {
                foreach (var c in clips)
                {
                    if (!c.name.EndsWith("|" + m.clip) && c.name != m.clip) continue;
                    MeasureCock(m, c, model);
                    c.SampleAnimation(model, c.length * m.hitAt);
                    var limb = Bone(m.limb);
                    if (limb != null) reach[m.clip] = Vector3.Dot(limb.position - transform.position, Forward) + m.weaponReach * scale;
                }
            }
        }
        /// Centre-to-centre distance at which a strike lands on the other fighter's body.
        private float ContactDistance(GorillaMove m) =>
            (reach.TryGetValue(m.clip, out var r) ? r : 0.9f * scale) + (opponent != null ? opponent.Radius * 0.6f : 0f);
        private float Gap => opponent == null ? 0f : Radius + opponent.Radius;
        private Vector3 sigStart, sigTarget;
        private float sigAngle;
        private float spinUntil, spinSpeed;
        private bool dizzyGuarded;
        private GameObject stars;

        private void UseSignature(Signature which)
        {
            turnLockUntil = 0f;
            Spend(BarsFor(which));
            activeSig = which;
            UsedSpecial?.Invoke(this, SignatureName(which));
            sigActive = true;
            sigHit = false;
            sigStart = transform.position;
            if (IsWild(which)) StartWild();
            else if (which == Signature.SkyPound)
            {
                // A huge jump: up, over, and down on top of the other gorilla.
                var jump = new GorillaMove(anim.Has("MegaDrop") ? "MegaDrop" : anim.Has("JumpAttack") ? "JumpAttack" : moves.slam.clip, 1.3f) { passThrough = true };
                Begin(jump);
                sigTarget = opponent != null ? opponent.transform.position : transform.position + Forward * 3f;
                if (jump.clip == "MegaDrop") StartMegaDrop(); // the motion-captured leap and slam, as Megaton's
            }
            else
            {
                // Run rings around the other fighter, so fast it spins and gets dizzy.
                string dashClip = anim.Has("RunArc") ? "RunArc" : anim.Has(moves.runClip) ? moves.runClip : moves.walkClip;
                var dash = new GorillaMove(dashClip, 1f) { passThrough = true };
                Begin(dash);
                moveDuration = 2f; // ignore the walk's own length: the dash lasts this long
                anim.Play(dash.clip, true, 3.2f);
                Vector3 from = transform.position - (opponent != null ? opponent.transform.position : transform.position);
                sigAngle = Mathf.Atan2(from.z, from.x);
                dizzyTried = false;
                // Only a guard that was already up when he set off counts: nobody can see a blur coming
                // and get a block up in time.
                dizzyGuarded = opponent != null && opponent.IsBlocking;
            }
        }

        private void RunSignature(float p)
        {
            if (IsWild(activeSig))
            {
                RunWild();
                return;
            }
            if (activeSig == Signature.SkyPound && Current != null && Current.clip == "MegaDrop") RunMegaDrop();
            else if (activeSig == Signature.SkyPound)
            {
                const float up = 0.15f, down = 0.62f; // part of the move spent in the air
                float k = Mathf.InverseLerp(up, down, p);
                if (p < down && opponent != null) sigTarget = Vector3.Lerp(sigTarget, opponent.transform.position, Dt * 4.5f); // steer toward them
                Vector3 flat = Vector3.Lerp(sigStart, sigTarget - ToOpponent * 0.4f * scale, k);
                transform.position = new Vector3(Mathf.Clamp(flat.x, -arenaHalfWidth, arenaHalfWidth), 0f, Mathf.Clamp(flat.z, -arenaHalfWidth, arenaHalfWidth));
                float peak = (JackeSkyPound ? JackeSkyPeak : 3.2f) * scale; // metres above the floor at the top of the jump (Jacke leaps much higher)
                if (body != null) body.localPosition = Vector3.up * (p > up && p < down ? 4f * peak * k * (1f - k) : 0f);
                if (opponent != null && p < down) TurnToward(ToOpponent);
                if (!sigHit && p >= down)
                {
                    sigHit = true;
                    if (body != null) body.localPosition = Vector3.zero;
                    Pounded?.Invoke(this);
                    if (opponent != null && !opponent.IsKO && Distance <= 2.6f * scale)
                    {
                        float dealt = opponent.TakeHit(20f * Strength * power, true, 1f, transform.position, special: true);
                        GainForHit(opponent, dealt, 0.5f);
                        Hitstop(0.18f);
                        opponent.Hitstop(0.18f);
                    }
                }
            }
            else if (opponent != null)
            {
                // Circle the opponent: four laps, a green blur. He speeds up out of the start and slows into
                // the finish, leans into the turn like a sprinter on a bend, and his legs keep pace with the
                // ground (the run clip is sped up to match how fast he's really going).
                float r = Radius + opponent.Radius + 0.45f * Mathf.Max(scale, opponent.scale);
                float ease = Mathf.Clamp01(p / 0.12f) * Mathf.Clamp01((1f - p) / 0.1f);
                float lapSpeed = Mathf.PI * 2f * 4.4f / Mathf.Max(0.1f, moveDuration) * Mathf.Lerp(0.35f, 1f, ease);
                sigAngle += lapSpeed * Dt;
                Vector3 c = opponent.transform.position;
                Vector3 pos = c + new Vector3(Mathf.Cos(sigAngle), 0f, Mathf.Sin(sigAngle)) * r;
                Vector3 tangent = new Vector3(-Mathf.Sin(sigAngle), 0f, Mathf.Cos(sigAngle));
                transform.position = new Vector3(Mathf.Clamp(pos.x, -arenaHalfWidth, arenaHalfWidth), 0f, Mathf.Clamp(pos.z, -arenaHalfWidth, arenaHalfWidth));
                if (body != null) body.rotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, 0f, 28f * ease); // lean in
                float metres = lapSpeed * r, loop = Mathf.Max(0.1f, moves.runLoopDistance * scale);
                anim.Speed = Mathf.Clamp(metres / loop * anim.Length(Current.clip), 1f, 3.5f); // faster and the run cycle strobes
                // After the first lap the spin takes hold, unless the other fighter has its guard up by then.
                // If they can't be spun this very frame (finishing a throw, say), it keeps trying every frame.
                if (!dizzyTried && p >= 0.35f && !opponent.IsKO)
                {
                    if (dizzyGuarded && opponent.IsBlocking && opponent.Current == null)
                    {
                        // Guarded: no spin, just a bit of chip. The run still carries on to the end, so they can't
                        // stop it dead next to them and grab.
                        dizzyTried = true;
                        DizzyNote = "blocked";
                        opponent.TakeHit(10f * Strength * power, false, 0f, transform.position, special: true);
                        sigHit = true;
                    }
                    else
                    {
                        float spell = moveDuration * (1f - p) + dizzySeconds;
                        opponent.MakeDizzy(spell, 720f);
                        dizzyTried = opponent.IsDizzy;
                        DizzyNote = dizzyTried ? $"dizzy for {spell:0.0}s (dash {moveDuration:0.0}s at {p:0.00}, dizzySeconds {dizzySeconds:0.0})" : "refused: " + opponent.DizzyBlocker;
                    }
                }
                // A few quick hits while running past.
                else if (!sigHit && p > 0.5f && !opponent.IsKO)
                {
                    sigHit = true;
                    float quick = 8f * Strength * power;
                    opponent.Health = Mathf.Max(1f, opponent.Health - quick);
                    opponent.GotHit?.Invoke(opponent, quick, false);
                }
            }
            if (p >= 1f)
            {
                sigActive = false;
                if (body != null) body.localPosition = Vector3.zero;
                Current = null;
                lastMoveEnd = Time.time;
                PlayIdle();
            }
        }

        /// Spins this fighter around (dizzy) and leaves it dazed with stars over its head.
        /// What happened to the last Dizzy Dash (for checks): dizzy, blocked, or why it couldn't spin them.
        public string DizzyNote { get; private set; } = "";
        /// Why this fighter can't be made dizzy right now ("" = it can).
        public string DizzyBlocker => IsKO ? "knocked out" : IsGrappling ? "grappling" : Untouchable ? "in its own special" : heldBy != null ? "held"
            : falling ? "falling" : onCar != null ? "on a car" : flung ? "flung" : "";

        public void MakeDizzy(float seconds, float degreesPerSecond)
        {
            if (IsKO || Untouchable || Helpless) return;
            grab = Grab.None;
            StopJump();
            Current = null;
            queuedNext = null; hasLater = false;
            IsBlocking = false;
            charging = false;
            roarPending = false;
            if (sigActive) { sigActive = false; if (body != null) body.localPosition = Vector3.zero; }
            stunnedUntil = Mathf.Max(stunnedUntil, Time.time + seconds);
            spinUntil = Time.time + seconds * 0.6f;
            spinSpeed = degreesPerSecond;
            ShowStars(seconds);
        }

        private void ShowStars(float seconds)
        {
            if (stars != null) Destroy(stars);
            stars = new GameObject("Dizzy stars");
            stars.transform.SetParent(transform, false);
            float head = 2.0f * scale / 1.1f;
            stars.transform.localPosition = Vector3.up * head;
            for (int i = 0; i < 4; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(s.GetComponent<Collider>());
                s.transform.SetParent(stars.transform, false);
                float a = i * Mathf.PI / 2f;
                s.transform.localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.35f * scale;
                s.transform.localScale = Vector3.one * 0.12f * scale;
                s.GetComponent<Renderer>().material.color = new Color(1f, 0.9f, 0.2f);
            }
            stars.AddComponent<GorillaSpinner>().speed = 360f;
            Destroy(stars, seconds);
        }
        private AbilityDefinition roarAbility;
        private float Progress => Warp(moveDuration <= 0f ? 1f : moveElapsed / moveDuration);
        /// Test logs only: the inner state that decides whether the current move moves on.
        public string DebugState => $"pR={Progress:R} endAt={(Current != null ? Current.endAt : -1f):R} warped={warped} runs={dbgRuns} ends={dbgEndChecks} frame={dbgFrame}/{Time.frameCount} p={Progress:0.00} el={moveElapsed:0.00} dur={moveDuration:0.00} hitstop={InHitstop} slow={SlowMul:0.00} sig={sigActive} grab={grab} heldBy={(heldBy != null)} flung={flung} ring={InRingMove} down={IsDown} stunned={Time.time < stunnedUntil} anim={(anim != null ? anim.Paused.ToString() : "-")}";

        public void Hitstop(float seconds) => hitstopUntil = Mathf.Max(hitstopUntil, Time.time + seconds);
        /// Pushes this gorilla along dir (flat) at the given speed, slowing down quickly.
        public void Knockback(Vector3 dir, float metresPerSecond)
        {
            dir.y = 0f;
            if (flat) dir.z = 0f;
            if (dir.sqrMagnitude < 1e-6f) dir = -Forward;
            var v = dir.normalized * metresPerSecond;
            if (v.sqrMagnitude > knockVel.sqrMagnitude) knockVel = v;
        }
        /// Tag team: a partner resting outside the ring gets some health back, never past upTo.
        public void Heal(float amount, float upTo)
        {
            upTo = Mathf.Min(upTo, moves.maxHealth);
            if (IsKO || Health >= upTo) return;
            Health = Mathf.Min(upTo, Health + amount);
        }
        /// Fighter cards: its level and power-ups make it hit harder and last longer (1 = no change).
        /// Called once, right after the fighter is built.
        public void ApplyCard(float mult)
        {
            moves.maxHealth *= mult;
            power *= mult;
            Health = moves.maxHealth;
        }
        /// Testing shortcut: fill the meter right away.
        public void FillSpecial() => Special = moves.specialMax;
        public void PickUpWeapon() { if (weapon != null) SetHammer(true, true); }
        private void SetHammer(bool has, bool drawn)
        {
            HasWeapon = has && weapon != null;
            HammerDrawn = HasWeapon && drawn;
            if (weapon != null) weapon.enabled = HammerDrawn;
            if (backHammer != null) backHammer.SetActive(HasWeapon && !HammerDrawn);
        }

        private float ReadyAt(GorillaMove m) => readyAt.TryGetValue(m, out var t) ? t : 0f;

        public void ResetFighter(Vector3 position)
        {
            spareAtZero = Spared = false;
            overheatUntil = 0f;
            if (arms != null) { arms.Relock(false); arms.Cool(); }
            Health = moves.maxHealth;
            Special = 0f;
            readyAt.Clear();
            stunnedUntil = buffUntil = bufferedUntil = 0f;
            Guard = 100f;
            GuardBroken = false;
            knockVel = Vector3.zero;
            queuedNext = null; hasLater = false;
            roarPending = false;
            sigActive = false;
            spinUntil = 0f;
            if (stars != null) Destroy(stars);
            if (opponent != null && opponent.heldBy == this) opponent.LetGo();
            jumping = jumpOver = false;
            turnLockUntil = 0f;
            ResetBoost();
            ResetWild();
            ResetRing();
            ResetGrapple();
            ResetDino();
            IsBlocking = false;
            charging = false;
            chain = 0;
            lastMove = null;
            hitstopUntil = 0f;
            SetHammer(true, false);
            transform.position = new Vector3(position.x, 0f, position.z);
            FaceOpponentNow();
            Current = null;
            PlayIdle();
        }

        public void FaceOpponentNow() { if (body != null) body.rotation = Quaternion.LookRotation(ToOpponent); }

        /// Fists up when the other fighter is close, relaxed when it's far away.
        /// recover: just finished a move, so ease back into the stance instead of snapping.
        private void PlayIdle(bool recover = false)
        {
            bool near = Distance < 3.2f * Mathf.Max(scale, 0.9f) && anim.Has(moves.guardClip) && !HammerDrawn;
            anim.Play(near ? moves.guardClip : anim.Has(moves.idleClip) ? moves.idleClip : "Idle", true, 1f, restart: false, blend: recover ? recoverBlend * BlendScale * (1f + 0.5f * Heft) : -1f);
        }

        /// Tells the body which limb should reach for what this frame, and whether it may leave the floor.
        private void UpdatePose()
        {
            if (pose == null) return;
            pose.propAt = onCar == null && heldBy == null ? propAt : null;
            if (Helpless || grab != Grab.None) return;
            pose.hop = jumping || popSpeed != 0f;
            pose.airborne = (IsAirborne && !jumping && Current.clip != "RunArc") || (jumping && flipping && !airStruck);
            pose.weight = 0f;
            if (Current == null || !connecting || opponent == null || Current.weaponReach > 0f) return;
            if (GoesOver(Current)) return; // swing at where the head was, not down at the ducked one
            if (!Current.limb.EndsWith("Hand") && !Current.limb.EndsWith("Foot")) return; // knees need no help
            string side = Current.limb.StartsWith("Left") ? "Left" : "Right";
            bool arm = Current.limb.EndsWith("Hand");
            pose.upper = Bone(side + (arm ? "Arm" : "UpLeg"));
            pose.lower = Bone(side + (arm ? "ForeArm" : "Leg"));
            pose.tip = Bone(Current.limb);
            if (pose.tip == null || pose.upper == null || pose.lower == null) return;
            // A small fighter can't reach a giant's head: hit the chest or belly instead.
            float limbLength = Vector3.Distance(pose.upper.position, pose.lower.position) + Vector3.Distance(pose.lower.position, pose.tip.position);
            var aim = opponent.Bone(Current.aimAt);
            foreach (var lower in new[] { "Spine2", "Spine1", "Hips" })
            {
                if (aim == null || Current.aimAt == "LeftLeg" || aim.position.y - pose.upper.position.y < limbLength * 0.45f) break;
                aim = opponent.Bone(lower);
            }
            if (aim == null) return;
            // Aim for the surface of the body, not its middle. The fist is a bit past the wrist.
            pose.target = aim.position - ToOpponent * (opponent.Radius * 0.45f + 0.1f * scale);
            pose.weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(Progress - Current.hitAt) / 0.16f);
        }

        /// A high punch or kick sails over somebody who is ducking. Uppercuts, low hits and specials still land.
        private bool GoesOver(GorillaMove m) =>
            opponent != null && opponent.IsDucking && m.aimAt == "Head" && m.limb != "" && !m.special && m != moves.uppercut;

        public void Tick(GorillaCommand cmd)
        {
            if (flat) cmd.worldMove.z = 0f;
            if (RaisedRing)
            {
                if (outside && !InRingMove) cmd = OutsideCommand(cmd);
                else if (OtherLevel) cmd = AcrossTheRopes(cmd);
            }
            anim.Rate = SlowMul;
            IsDucking = false;
            RememberSpecial(cmd);
            TurnSooner(cmd.worldMove);
            TickMoves(cmd);
            TrackSpecialCover();
            GroundTick();
            if (weightLayer == null) weightLayer = GorillaWeight.Add(this);
            crouch =Mathf.MoveTowards(crouch, IsDucking ? 1f : 0f, Dt / 0.09f);
            if (pose != null) { pose.crouch = crouch; pose.facing = body != null ? body.forward : Forward; }
            UpdatePose();
            BiteAim();
            ShowFront();
        }

        /// Fast button presses are kept in order: one for the next hit, one for the hit after that.
        private void QueuePress(GorillaCommand cmd)
        {
            if (!cmd.AnyAttack || Current == null || Current.damage <= 0f) return;
            if (queuedNext == null) queuedNext = NextInCombo(Current, cmd);
            else { later = cmd; hasLater = true; }
        }

        /// Running circles around the other fighter (the camera holds still for this).
        public bool IsDashing => sigActive && activeSig == Signature.DizzyDash;

        private void TickMoves(GorillaCommand cmd)
        {
            if (RingTick(cmd) || GrappleTick(cmd) || WildTick()) return;
            anim.Paused = InHitstop;
            if (InHitstop)
            {
                IsDucking = cmd.duck && crouch > 0f; // stay down through the freeze
                QueuePress(cmd); // presses during the freeze still count
                return;
            }
            if (knockVel.sqrMagnitude > 0.0001f)
            {
                Slide(knockVel * Dt, true);
                if (onCar != null || falling || InRingMove) return; // thrown onto a car, over the edge or out of the ring
                knockVel *= Mathf.Exp((slippery ? -2.6f : -7f) * Dt);
            }
            IceSlide();
            KeepOnLine();
            if (IsKO) return;
            if (opponent != null && opponent.IsKO && Current == null)
            {
                // Celebrate the knockout: each fighter's own little routine, played once, then a proud stance.
                Celebrate();
                return;
            }
            celebrateStep = -1;
            if (Time.time >= buffUntil) armorMul = powerMul = speedMul = 1f;

            // Remember attack presses made while busy.
            if (cmd.AnyAttack)
            {
                buffered = cmd;
                bufferedUntil = Time.time + 0.35f;
            }
            else if (Time.time < bufferedUntil && Current == null)
            {
                cmd.swing = buffered.swing; cmd.heavy = buffered.heavy; cmd.hammer = buffered.hammer; cmd.low = buffered.low;
                cmd.kick = buffered.kick; cmd.flipKick = buffered.flipKick;
                cmd.slam = buffered.slam; cmd.lunge = buffered.lunge; cmd.grab = buffered.grab;
            }

            if (WantsSpecial && CanCutShort)
            {
                queuedNext = null; hasLater = false;
                Current = null;
                IsBlocking = false;
            }
            if (Current != null)
            {
                QueuePress(cmd);
                if (jumping) RunJump((moveElapsed + Dt) / JumpSeconds, cmd);
                RunMove();
                return;
            }
            // The guard recovers while it's down. A broken guard has to recover a bit before it works again.
            if (!IsBlocking) Guard = Mathf.Min(100f, Guard + 14f * Dt);
            if (GuardBroken && Guard >= 35f) GuardBroken = false;
            if (Time.time < stunnedUntil)
            {
                if (anim.Has(moves.dizzyClip)) anim.Play(moves.dizzyClip, true, 1.2f, restart: false); // dazed
                else anim.Play(moves.block.clip, true, 0.3f, restart: false);
                if (Time.time < spinUntil && body != null) body.Rotate(0f, spinSpeed * Dt, 0f, Space.World);
                return;
            }

            if (StartWish()) { charging = false; return; }

            // Classic stick: holding away from the other fighter walks back, and the guard
            // comes up by itself as soon as they swing, charge or start a special.
            bool duck = cmd.duck && !cmd.AnyAttack;
            if (cmd.backBlocks && !cmd.block && opponent != null && !opponent.IsKO && Vector3.Dot(cmd.worldMove, ToOpponent) < -0.3f
                && (opponent.IsAttacking || opponent.charging || opponent.sigActive) && Distance < 7f * scale)
                cmd.block = true;
            IsBlocking = cmd.block && !GuardBroken && anim.Has(moves.block.clip);
            if (IsBlocking)
            {
                IsDucking = duck; // down-back: a crouching guard
                // Bring the arms up, then hold them there.
                anim.Play(moves.block.clip, false, 2f, restart: false);
                if (anim.Progress > 0.36f) anim.Speed = 0f;
                TurnToward(FaceDir);
                return;
            }

            if (charging)
            {
                // Run in, then throw the punch as soon as it can land.
                if (Distance <= ContactDistance(moves.lunge) + 0.8f * scale || Time.time > chargeUntil) { charging = false; Begin(moves.lunge); }
                else
                {
                    string run = anim.Has(moves.runClip) ? moves.runClip : moves.walkClip;
                    float rs = moves.runSpeed * 1.5f;
                    anim.Play(run, true, rs, restart: false);
                    TurnToward(ToOpponent);
                    Slide(ToOpponent * (moves.runLoopDistance / Mathf.Max(0.01f, anim.Length(run)) * rs * scale * Dt));
                }
                return;
            }

            if (cmd.AnyAttack) bufferedUntil = 0f;
            bool inWindow = Time.time - lastMoveEnd < moves.comboWindow;
            if (!inWindow) chain = 0;
            var follow = inWindow ? NextInCombo(lastMove, cmd) : null;
            if ((cmd.swing || cmd.heavy || cmd.kick || cmd.hammer) && CanHitDowned) HitDowned(); // they're on the floor: keep hitting them
            else if (cmd.grab && held == null && !IsSlowed) StartGrab();
            else if (cmd.lunge && Time.time >= ReadyAt(moves.lunge)) { charging = true; chargeUntil = Time.time + 1.1f; }
            else if (cmd.flipKick && Time.time >= ReadyAt(moves.flipKick)) Begin(moves.flipKick);
            else if (cmd.slam && flat) StartJump(cmd.worldMove);
            else if (cmd.slam && Time.time >= ReadyAt(moves.slam)) Begin(moves.slam);
            else if (follow != null) Begin(follow == moves.power ? PowerMove : follow);
            else if (cmd.hammer) Begin(HasWeapon ? moves.swing : PowerMove);
            else if (cmd.heavy) Begin(PowerMove);
            else if (cmd.swing) Begin(cmd.low ? moves.body : moves.jab);
            else if (cmd.kick) Begin(cmd.low ? moves.lowKick : Distance < Gap + 0.2f ? moves.knee : moves.kick1);
            else if (cmd.taunt && moves.tauntClips.Length > 0)
                Begin(new GorillaMove(moves.tauntClips[UnityEngine.Random.Range(0, moves.tauntClips.Length)], 1.2f), aim: false);
            else if (duck)
            {
                // Stay put, crouched, guard hands up.
                IsDucking = true;
                PlayIdle();
                TurnToward(FaceDir);
            }
            else Walk(cmd.worldMove);
        }

        /// The combo list. Given the last hit and the button pressed, returns the next hit, or null.
        ///   J J J    jab, cross, hook             J J U    jab, cross, uppercut
        ///   J U      jab, power punch             J J K    jab, cross, high kick
        ///   F+J J U  body jab, hook, power punch  F+J F+J U  body jab, body cross, uppercut
        ///   K K K    front kick, high kick, spinning kick (a knee if very close)
        ///   F+K K    low kick, high kick          F+K F+K  low kick, leg sweep
        private GorillaMove NextInCombo(GorillaMove m, GorillaCommand cmd)
        {
            if (m == null) return null;
            if (cmd.hammer) return m == moves.swing && HasWeapon ? moves.swing2 : null;
            if (cmd.heavy)
            {
                if (m == moves.cross || m == moves.body || m == moves.body2) return moves.uppercut;
                return m == moves.jab || m == moves.hook ? moves.power : null;
            }
            if (cmd.swing)
            {
                if (cmd.low && m == moves.hook) return moves.body;
                if (cmd.low && (m == moves.body || m == moves.jab)) return moves.body2;
                if (m == moves.jab) return moves.cross;
                return m == moves.cross || m == moves.body || m == moves.body2 ? moves.hook : null;
            }
            if (cmd.kick)
            {
                if (cmd.low && m == moves.lowKick) return moves.sweep;
                if (m == moves.jab) return cmd.low ? moves.lowKick : moves.kick1;
                if (m == moves.cross || m == moves.hook || m == moves.knee || m == moves.kick1 || m == moves.lowKick) return moves.kick2;
                return m == moves.kick2 ? moves.kick3 : null;
            }
            return null;
        }

        private void Walk(Vector3 wish)
        {
            wish.y = 0f;
            if (wish.magnitude > 1f) wish.Normalize();
            string clip = anim.Has(moves.walkClip) ? moves.walkClip : "Walk";
            if (wish.magnitude < 0.1f)
            {
                PlayIdle();
                TurnToward(FaceDir);
                return;
            }
            Vector3 to = FaceDir;
            bool backing = Vector3.Dot(wish.normalized, to) < -0.5f;
            float speed = moves.walkSpeed * Quickness;
            float loopDistance = moves.walkLoopDistance;
            // Far away and heading toward the other fighter: run instead of walking.
            bool running = !backing && Distance > moves.runWhenFartherThan * scale && Vector3.Dot(wish.normalized, to) > 0.3f && anim.Has(moves.runClip);
            if (running)
            {
                clip = moves.runClip;
                loopDistance = moves.runLoopDistance;
                speed = moves.runSpeed * Quickness;
            }
            float metresPerSecond = loopDistance / Mathf.Max(0.01f, anim.Length(clip)) * speed * scale * wish.magnitude * (running ? moves.runBoost : moves.walkBoost);
            if (slippery)
            {
                // Feet spin on the ice while the body slowly picks up speed.
                iceVel = Vector3.MoveTowards(iceVel, wish.normalized * metresPerSecond * 1.35f, 5f * Dt);
                metresPerSecond = 0f;
            }
            if (backing)
            {
                // Back away while still facing the other gorilla.
                anim.Play(clip, true, -speed * 0.8f, restart: false);
                TurnToward(to);
                Slide(wish.normalized * metresPerSecond * 0.8f * Dt);
            }
            else
            {
                // Walk where you're going, glancing toward the other gorilla.
                anim.Play(clip, true, speed, restart: false);
                TurnToward((wish.normalized + to * 0.35f).normalized);
                Slide(wish.normalized * metresPerSecond * Dt);
            }
        }

        private void TurnToward(Vector3 dir)
        {
            if (body == null) return;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) return;
            body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(dir), turnSpeed * Dt);
        }

        /// aim: snap to face the other gorilla first (attacks). Hurt moves keep the current facing.
        private void Begin(GorillaMove m, bool aim = true)
        {
            if (m == null || !anim.Has(m.clip)) return;
            IsBlocking = false;
            if (aim && body != null) body.rotation = Quaternion.LookRotation(FaceDir);
            moveDir = Forward; // the move travels this way even if it carries the gorilla past the other one
            Current = m;
            dbgRuns = dbgEndChecks = 0;
            if (m == moves.swing || m == moves.swing2) SetHammer(HasWeapon, true);
            else if (m.limb.EndsWith("Hand") && HammerDrawn) SetHammer(true, false); // hang it on the back to box
            // Step in (or ease back) so the strike lands at the right distance.
            connecting = false; stepTotal = stepDone = 0f;
            if (m.damage > 0f && m.limb != "" && opponent != null)
            {
                float off = Distance - Mathf.Max(ContactDistance(m), Gap);
                connecting = off <= (m.stepIn + 0.25f) * Mathf.Max(scale, 0.9f);
                stepTotal = Mathf.Clamp(off, -0.35f * scale, m.stepIn * Mathf.Max(scale, 0.9f));
                if (Vector3.Dot(moveDir, ToOpponent) < 0f) connecting = false; // they're behind you
                if (!connecting) stepTotal = 0.25f * scale;
            }
            float speed = m.speed * (m.damage > 0f ? Quickness : 1f);
            moveElapsed = 0f;
            moveDuration = anim.Duration(m.clip, speed);
            hitDone = m.damage <= 0f;
            if (m.cooldown > 0f) readyAt[m] = Time.time + moveDuration + m.cooldown;
            anim.Play(m.clip, false, speed, blend: StartBlend(m));
            AfterBegin(m);
        }

        private int dbgRuns, dbgEndChecks, dbgFrame; // test logs only (DebugState)
        private void RunMove()
        {
            dbgRuns++; dbgFrame = Time.frameCount;
            moveElapsed += Dt;
            float p = Progress;
            DriveTiming();
            if (Current.travel != 0f && moveDuration > 0f)
                Slide(moveDir * (Current.travel * scale * Dt / moveDuration));
            if (stepTotal != 0f && !hitDone)
            {
                float done = stepTotal * StepCurve(p, Current.hitAt);
                Slide(moveDir * (done - stepDone));
                stepDone = done;
            }

            if (sigActive)
            {
                RunSignature(p);
                if (!sigActive) return;
            }

            if (roarPending && p >= moves.roar.hitAt)
            {
                roarPending = false;
                RoarBlast();
            }

            if (!hitDone && p >= Current.hitAt)
            {
                hitDone = true;
                // The other gorilla must be close and in front of the swing.
                bool inFront = Vector3.Dot(moveDir, ToOpponent) > 0.2f || (!flat && Distance < 0.6f * scale);
                // Strikes only count if the fist or foot can really be there. Body attacks (jumps) use their range.
                bool close = Current.limb != "" ? Distance <= Mathf.Max(ContactDistance(Current), Gap) + 0.3f * scale : Distance <= (Current.range + 0.25f) * scale;
                connecting = connecting && close;
                if (Current.groundHit)
                {
                    // A stomp on someone lying down.
                    bool reach = Distance <= Gap + GroundReach + 0.3f * Mathf.Max(1f, scale);
                    if (opponent != null && !opponent.IsKO && opponent.IsDown && opponent.heldBy == null && reach)
                    {
                        float dealt = GroundHit(opponent, Current.damage * Strength * power);
                        GainForHit(opponent, dealt);
                        Hitstop(0.08f);
                        opponent.Hitstop(0.08f);
                    }
                    DinoStrikeFrame(Current, true);
                }
                else if (opponent != null && !opponent.IsKO && !opponent.IsDown && !(opponent.IsAirborne && !opponent.LowJump && Current.limb != "") && !GoesOver(Current) && inFront && close)
                {
                    chain++;
                    // A power punch knocks down at the end of a combo, or when the other fighter is worn out.
                    bool big = Current.bigHit || (Current == moves.power && (impact > 1.5f || chain >= 2 || opponent.Health < opponent.moves.maxHealth * 0.3f));
                    float dealt = opponent.TakeHit(Current.damage * Strength * power * GearBoost(Current), big, Current.disarmChance, transform.position, Current.aimAt == "Head", Current.damage * power, Current.special);
                    GainForHit(opponent, dealt);
                    if (dealt > 0f && !opponent.lastBlocked && !Current.special) LandedHit();
                    if (IsClampMove(Current) && dealt > 0f && !opponent.lastBlocked && !opponent.IsKO) StartClamp();
                    float stop = HitstopFor(Current, big);
                    Hitstop(stop);
                    opponent.Hitstop(stop);
                    DinoStrikeFrame(Current, dealt > 0f);
                    ElementStrikeFrame(Current, dealt > 0f && !opponent.lastBlocked);
                }
                else DinoStrikeFrame(Current, false);
            }
            if (clamping) RunClamp(p);
            // Combos flow: the next hit starts once this one has landed, without waiting for the full recovery.
            bool cancel = !clamping && queuedNext != null && hitDone && Current.damage > 0f && p >= Mathf.Min(0.95f, Current.hitAt + (Current.limb.EndsWith("Foot") ? comboCancelKick : comboCancelHand));
            dbgEndChecks++;
            if (p >= Current.endAt || cancel)
            {
                var finished = Current;
                if (jumping)
                {
                    StopJump();
                    if (body != null) body.localPosition = Vector3.zero;
                }
                lastMove = finished;
                lastMoveEnd = Time.time;
                Current = null;
                if (queuedNext != null)
                {
                    var next = queuedNext;
                    queuedNext = null;
                    bufferedUntil = 0f;
                    Begin(next);
                    if (hasLater) queuedNext = NextInCombo(next, later);
                    hasLater = false;
                    return;
                }
                if (finished == moves.knockdown)
                {
                    Begin(moves.getUp, aim: false);
                    return;
                }
                PlayIdle(recover: true);
            }
        }

        /// Returns the damage actually taken. from: where the attacker stands.
        public float TakeHit(float damage, bool big, float disarmChance, Vector3 from, bool toHead = false, float force = 12f, bool special = false)
        {
            lastBlocked = false;
            if (Untouchable || Helpless || OtherLevel) return 0f;
            if (!special && BreakingFree) return 0f; // just broke out of a combo: normal strikes miss
            if (!IsKO && ShrugsOff(big, special))
            {
                float through = damage * damageTakenMul * (InSpecial ? 0.5f : 1f);
                if (through < Health)
                {
                    // It still shows: the body rocks back, but the move goes on.
                    if (feel != null) feel.Recoil(transform.position - from, big ? 0.6f : 0.35f, toHead);
                    Health -= through;
                    GainForHurt(through);
                    AddRage(through * ragePerDamageTaken);
                    GotHit?.Invoke(this, through, false);
                    return through;
                }
            }
            if (grab != Grab.None && !IsKO) grab = Grab.None; // hit while reaching for a grab
            charging = false;
            chain = 0;
            if (IsKO) return 0f;
            StopJump();
            turnLockUntil = 0f;
            Vector3 toAttacker = from - transform.position; toAttacker.y = 0f;
            if (flat) toAttacker.z = 0f;
            Vector3 away = toAttacker.sqrMagnitude > 1e-6f ? -toAttacker.normalized : -Forward;
            bool fromBehind = !special && Vector3.Dot(Forward, -away) < -0.3f;
            bool blocked = IsBlocking && Current == null && !fromBehind;
            lastBlocked = blocked;
            // Hitting back ends the run of hits you were taking.
            if (!blocked && opponent != null) opponent.ResetCombo();
            float taken = damage * damageTakenMul * (blocked ? (special ? moves.blockedSpecialDamage : moves.blockedDamage) : 1f) * (fromBehind ? backHitMultiplier * (opponent != null ? opponent.backstab : 1f) : 1f);
            Health = Mathf.Max(0f, Health - taken);
            GainForHurt(taken);
            AddRage(taken * ragePerDamageTaken);
            if (!blocked) Streak = big || special ? 0 : Mathf.Max(0, Streak - 2);
            if (!blocked && InSpecial && !SpecialLanded) Refund(); // stopped before it did anything: half of what it cost comes back
            GotHit?.Invoke(this, taken, blocked);
            if (fromBehind) GotBackHit?.Invoke(this);
            queuedNext = null; hasLater = false;
            roarPending = false;
            if (clamping) ReleaseClamp(false);
            if (sigActive) { sigActive = false; Uncurl(); if (body != null) body.localPosition = Vector3.zero; }

            if (IsKO)
            {
                Current = null;
                IsBlocking = false;
                if (stars != null) Destroy(stars);
                DropWeapon();
                Knockback(away, 3f * scale);
                Begin(moves.dying, aim: false);
                return taken;
            }
            if (blocked)
            {
                // Pushed back, guard stays up, but it wears down. A special takes a big bite out of it.
                if (feel != null) feel.Recoil(away, special ? 0.5f : 0.22f, false);
                Knockback(away, (special ? 3f : 1.5f) * scale);
                Guard = Mathf.Max(0f, Guard - (special ? moves.specialGuardDrain : damage * moves.guardDrainPerDamage));
                if (Guard <= 0f)
                {
                    GuardBroken = true;
                    IsBlocking = false;
                    stunnedUntil = Mathf.Max(stunnedUntil, Time.time + 1f);
                    GuardBroke?.Invoke(this);
                }
                ResetCombo(); // blocking ends a combo
                return taken;
            }
            // No endless combos: the last of too many clean hits in a row knocks them clear instead.
            bool breakFree = !special && CountComboHit();
            if (breakFree) { big = false; BreakFree(); }
            // The heavy finisher of three hits in a row knocks them down.
            if (!big && !special && !breakFree && Crumples(force)) big = true;
            // A much bigger fighter staggers instead of flying off its feet, until it's worn out.
            if (big && opponent != null && height > opponent.height * 1.15f && Health > moves.maxHealth * 0.35f && !special) big = false;
            if (UnityEngine.Random.value < disarmChance) DropWeapon();
            // Harder hits push further, and small fighters get pushed further than big ones.
            float heavy = opponent != null && !special ? opponent.impact : 1f;
            Knockback(away, (big ? 5.5f : breakFree ? 5f : Mathf.Lerp(1.1f, 4f, force / 12f)) * heavy / Mathf.Max(0.6f, scale));
            if (big && heavy > 1.5f && flat) popSpeed = 4f; // off their feet
            // Turn to face whoever hit you (the hit reaction plays facing them).
            if (body != null) body.rotation = Quaternion.LookRotation(-away);
            // The head or chest snaps away from the hit, harder for heavier hits.
            if (feel != null) feel.Recoil(away, big ? 1f : Mathf.Clamp(force / 12f, 0.3f, 0.85f) * Mathf.Lerp(1f, 1.25f, heavy - 1f), toHead);
            reacting = true;
            if (big) ResetCombo(); // knocked down: that run is over
            if (big && anim.Has(moves.knockdown.clip)) Begin(moves.knockdown, aim: false);
            else
            {
                CountFlinch();
                var set = toHead ? moves.headFlinchClips : moves.bodyFlinchClips;
                string clip = PickFlinch(set);
                // Light hits are a quick jolt; heavy ones play out in full.
                flinchMove = new GorillaMove(clip, moves.flinchSpeed * (heavy > 1.5f ? 0.8f : 1f) * (force >= 9f ? 0.85f : 1f)) { endAt = breakFree ? 0.5f : force < 5f ? 0.6f : force < 9f ? 0.7f : 1f };
                Begin(flinchMove, aim: false);
                // Breaking free: safe until they are back on their feet, and half a second more to act.
                if (breakFree) KeepFreeAfterFlinch(moveDuration * flinchMove.endAt);
            }
            reacting = false;
            return taken;
        }

        private void DropWeapon()
        {
            if (!HammerDrawn) return;
            SetHammer(false, false);
            WeaponDropped?.Invoke(this);
        }

        private void AddSpecial(float amount) => Special = Mathf.Min(moves.specialMax, Special + amount);

        private void UseSpecial(AbilityDefinition a)
        {
            if (a.effect == AbilityEffect.Signature)
            {
                var sig = SignatureFor(a.abilityId);
                if (sig != Signature.None) UseSignature(sig);
                return;
            }
            Spend(BarsFor(a));
            UsedSpecial?.Invoke(this, a.displayName);
            switch (a.effect)
            {
                case AbilityEffect.Strike:
                    // A leap with the ability's own reach and power. Always knocks the weapon away.
                    var strike = moves.slam.Copy();
                    strike.damage = a.damage * moves.abilityDamageScale;
                    strike.travel = Mathf.Max(1f, a.dash);
                    strike.range = Mathf.Max(strike.range, a.range);
                    strike.disarmChance = 1f;
                    strike.cooldown = 0f;
                    strike.special = true;
                    strike.solid = flat; // lands on them, not through them
                    Begin(strike);
                    break;
                case AbilityEffect.Stagger:
                    // Roar: the blast happens when the roar peaks (see RoarBlast).
                    if (a.abilityId == "quill-burst") Begin(new GorillaMove("Flex", 2.4f, hitAt: moves.roar.hitAt) { special = true, endAt = 0.6f });
                    else if (human) Begin(new GorillaMove(anim.Has("Flex") ? "Flex" : "Taunt", 2.4f, hitAt: moves.roar.hitAt) { special = true, endAt = 0.6f }); // people don't roar: a show of strength instead
                    else Begin(moves.roar);
                    roarPending = true;
                    roarAbility = a;
                    break;
                default:
                    // Armor, PowerBuff and Haste: flex, then the buff lasts a few seconds.
                    Begin(moves.flex);
                    buffName = a.displayName;
                    buffUntil = Time.time + a.duration + moveDuration;
                    if (a.effect == AbilityEffect.Armor) armorMul = a.magnitude;
                    if (a.effect == AbilityEffect.PowerBuff) powerMul = a.magnitude;
                    if (a.effect == AbilityEffect.Haste) speedMul = a.magnitude;
                    break;
            }
        }

        /// Anyone close is blown back, knocked down and dazed.
        private void RoarBlast()
        {
            if (roarAbility != null && roarAbility.abilityId == "quill-burst") GorillaQuill.Burst(transform.position + Vector3.up * height * 0.55f, scale);
            if (opponent == null || opponent.IsKO) return;
            float reach = Mathf.Max(roarAbility != null ? roarAbility.range : 0f, 3.5f) * scale;
            if (Distance > reach) return;
            opponent.TakeHit((roarAbility != null && roarAbility.damage > 0f ? roarAbility.damage * moves.abilityDamageScale : 6f) * power, true, 0.5f, transform.position, special: true);
            if (opponent.lastBlocked) return;
            opponent.Knockback(ToOpponent, 9f * scale);
            opponent.stunnedUntil = Time.time + (roarAbility != null ? roarAbility.duration : 1f);
        }

        /// Moves on the floor, staying inside the ring. Gorillas bump into each
        /// other unless one of them is in the air (jumping or flipping over).
        private void Slide(Vector3 delta, bool knocked = false)
        {
            delta.y = 0f;
            Vector3 p = transform.position + delta;
            if (flat) p.z = transform.position.z;
            if (knocked && FallsOutOfRing(p)) return;
            if (knocked && (GoesOver(p) || Crashes(p))) return;
            if (flat) { SlideOnLine(p); return; }
            p.x = Mathf.Clamp(p.x, -arenaHalfWidth, arenaHalfWidth);
            p.z = Mathf.Clamp(p.z, -arenaHalfWidth, arenaHalfWidth);
            bool over = (IsAirborne && !Current.solid) || (opponent != null && opponent.IsAirborne && !opponent.Current.solid)
                || (Current != null && Current.groundHit); // stepping onto someone lying down
            if (opponent != null && !over)
            {
                Vector3 o = opponent.transform.position; o.y = 0f;
                Vector3 d = p - o; d.y = 0f;
                float gap = Gap;
                if (d.magnitude < gap)
                {
                    if (d.sqrMagnitude < 1e-6f) d = -ToOpponent;
                    p = o + d.normalized * gap;
                }
            }
            p.y = 0f;
            transform.position = p;
        }
    }
}
