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
        public bool swing, kick, flipKick, slam, lunge, taunt;
        public bool signature; // this fighter's own special (Q)
        public bool block;   // held
        public bool pickUp;  // grab a dropped weapon
        public int special;  // -1 none, 0 or 1 = which equipped special
        public static GorillaCommand None => new GorillaCommand { special = -1 };
        public bool AnyAttack => swing || kick || flipKick || slam || lunge || signature || special >= 0;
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
        [Tooltip("Animation while dazed or dizzy.")]
        public string dizzyClip = "Dizzy";
        [Tooltip("Gorillas can't get closer than this (metres, centre to centre).")]
        public float minSeparation = 0.9f;
        [Tooltip("Seconds after a combo move ends in which pressing the same button again does the next hit.")]
        public float comboWindow = 0.45f;

        [Header("Hammer (J, then J again)")]
        public GorillaMove swing = new GorillaMove("HammerSmash", 1.25f, travel: 0.25f, damage: 9f, range: 1.7f, hitAt: 0.46f, disarmChance: 0.15f);
        public GorillaMove swing2 = new GorillaMove("HammerSide", 1.35f, travel: 0.2f, damage: 7f, range: 1.6f, hitAt: 0.46f, disarmChance: 0.25f);
        [Header("No hammer (J, then J again)")]
        public GorillaMove punch = new GorillaMove("ClawPunch", 1.4f, travel: 0.2f, damage: 6f, range: 1.5f, hitAt: 0.32f);
        public GorillaMove swipe = new GorillaMove("ClawSwipe", 1.8f, travel: 0.2f, damage: 7f, range: 1.6f, hitAt: 0.54f);
        [Header("Kicks (K, K, K)")]
        public GorillaMove kick1 = new GorillaMove("KickSide", 1.5f, travel: 0.15f, damage: 6f, range: 1.6f, hitAt: 0.42f);
        public GorillaMove kick2 = new GorillaMove("KickFront", 1.5f, travel: 0.15f, damage: 7f, range: 1.6f, hitAt: 0.44f);
        public GorillaMove kick3 = new GorillaMove("KickBack", 1.4f, travel: 0.3f, damage: 10f, range: 1.7f, hitAt: 0.48f, bigHit: true, disarmChance: 0.3f);
        [Header("Big moves (I, W, L)")]
        public GorillaMove flipKick = new GorillaMove("FlipKick", 1.4f, travel: 0.8f, damage: 14f, range: 1.7f, hitAt: 0.49f, cooldown: 1.5f, bigHit: true, disarmChance: 0.4f) { passThrough = true, endAt = 0.72f };
        public GorillaMove slam = new GorillaMove("JumpAttack", 1.6f, travel: 1.05f, damage: 14f, range: 1.6f, hitAt: 0.5f, cooldown: 1f, bigHit: true, disarmChance: 0.35f) { passThrough = true };
        public GorillaMove lunge = new GorillaMove("Leap", 1.0f, travel: 2.2f, damage: 18f, range: 1.6f, hitAt: 0.55f, cooldown: 3f, bigHit: true, disarmChance: 0.5f) { passThrough = true };
        [Tooltip("Hammer and claw attacks do this much damage without the hammer (kicks are unaffected).")]
        [Range(0f, 1f)] public float unarmedDamage = 0.6f;

        [Header("Block (hold S)")]
        public GorillaMove block = new GorillaMove("GuardBlock", 1f);
        [Tooltip("Blocked hits do this much of their damage.")]
        [Range(0f, 1f)] public float blockedDamage = 0.2f;

        [Header("Special meter (fills when you land hits)")]
        public float specialMax = 100f;
        [Tooltip("Meter gained per point of damage you deal.")]
        public float specialPerDamageDealt = 4f;
        [Tooltip("Meter gained per point of damage you take.")]
        public float specialPerDamageTaken = 1.5f;
        [Tooltip("Special ability damage numbers are made for 1000 health; this shrinks them for gorilla health.")]
        public float abilityDamageScale = 0.2f;
        public GorillaMove roar = new GorillaMove("RoarMutant", 2.0f, hitAt: 0.22f);
        public GorillaMove flex = new GorillaMove("Flex", 2.2f);

        [Header("Getting hit")]
        [Tooltip("Small hits play one of these at random.")]
        public string[] flinchClips = { "HitHead", "HitStomach", "HitRib" };
        public float flinchSpeed = 1.6f;
        [Tooltip("Big hits knock the gorilla down with this, then it gets up.")]
        public GorillaMove knockdown = new GorillaMove("HitBody", 1.5f);
        public GorillaMove getUp = new GorillaMove("Roll", 1.3f);
        public GorillaMove dying = new GorillaMove("Dying", 1.2f);

        [Header("Taunts (T)")]
        public string[] tauntClips = { "Taunt", "Capoeira" };
    }


    /// One 3D gorilla in the ring. It moves anywhere on the floor (X and Z),
    /// turns to face the other gorilla when it's free, and can be hit from
    /// behind when it isn't facing the attacker.
    public class GorillaFighter : MonoBehaviour
    {
        public GorillaMoveSet moves = new GorillaMoveSet();
        [Tooltip("Half the ring's width: gorillas stay inside -this..+this on X and Z.")]
        public float arenaHalfWidth = 6.3f;
        /// The two special abilities this gorilla can use when the meter is full.
        public AbilityDefinition[] specials = new AbilityDefinition[2];
        [Tooltip("Hits on the back do this much more damage and can't be blocked.")]
        public float backHitMultiplier = 1.5f;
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
        public string displayName = "Gorilla";
        public string fighterId = "gorilla";

        public float Health { get; private set; }
        public float Special { get; private set; }
        public bool SpecialReady => Special >= moves.specialMax;
        public bool IsKO => Health <= 0f;
        public bool IsBlocking { get; private set; }
        public bool IsDown => Current == moves.knockdown || Current == moves.getUp;
        public bool HasWeapon => weapon != null && weapon.enabled;
        public GorillaMove Current { get; private set; }
        public bool IsAttacking => Current != null && Current.damage > 0f && !hitDone;
        /// In the air over the other gorilla (jump attack, flip kick, lunge).
        public bool IsAirborne => Current != null && Current.passThrough && Progress > 0.1f && Progress < 0.85f;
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
                return d.sqrMagnitude > 1e-6f ? d.normalized : Forward;
            }
        }
        public float Distance
        {
            get
            {
                if (opponent == null) return 99f;
                var d = opponent.transform.position - transform.position; d.y = 0f;
                return d.magnitude;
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
        private float stunnedUntil;
        private readonly System.Collections.Generic.Dictionary<GorillaMove, float> readyAt = new System.Collections.Generic.Dictionary<GorillaMove, float>();
        // Combos: pressing the same button again during or just after a combo move does the next one.
        private GorillaMove lastMove;
        private float lastMoveEnd = -99f;
        private GorillaMove queuedNext;
        // Buffs from Armor / PowerBuff / Haste specials.
        private float buffUntil;
        private string buffName;
        private float damageTakenMul = 1f, powerMul = 1f, speedMul = 1f;
        // Hitstop and knockback make hits feel heavy.
        private float hitstopUntil;
        private Vector3 knockVel;
        // A button pressed while busy is remembered for a moment.
        private GorillaCommand buffered = GorillaCommand.None;
        private float bufferedUntil;
        // Roar: blow the opponent back when the roar peaks.
        private bool roarPending;

        // ----- Signature specials (Q) -----
        public enum Signature { None, SkyPound, DizzyDash }
        [Tooltip("This fighter's own special on Q: SkyPound (gorilla) or DizzyDash (hedgehog).")]
        public Signature signature = Signature.None;
        public static string SignatureName(Signature s) => s == Signature.SkyPound ? "Sky Pound" : s == Signature.DizzyDash ? "Dizzy Dash" : "";
        /// The gorilla landed a Sky Pound (for the shockwave).
        public event Action<GorillaFighter> Pounded;
        public bool IsDizzy => Time.time < stunnedUntil;
        [Tooltip("Seconds the opponent stays dizzy after the Dizzy Dash ends.")]
        public float dizzySeconds = 3f;
        private bool sigActive;
        private bool sigHit;
        private Vector3 sigStart, sigTarget;
        private float sigAngle;
        private float spinUntil, spinSpeed;
        private GameObject stars;

        private void UseSignature()
        {
            Special = 0f;
            UsedSpecial?.Invoke(this, SignatureName(signature));
            sigActive = true;
            sigHit = false;
            sigStart = transform.position;
            if (signature == Signature.SkyPound)
            {
                // A huge jump: up, over, and down on top of the other gorilla.
                var jump = new GorillaMove(anim.Has("JumpAttack") ? "JumpAttack" : moves.slam.clip, 1.3f) { passThrough = true };
                Begin(jump);
                sigTarget = opponent != null ? opponent.transform.position : transform.position + Forward * 3f;
            }
            else
            {
                // Run rings around the other fighter, so fast it spins and gets dizzy.
                string dashClip = anim.Has("RunArc") ? "RunArc" : anim.Has(moves.runClip) ? moves.runClip : moves.walkClip;
                var dash = new GorillaMove(dashClip, 1f) { passThrough = true };
                Begin(dash);
                moveDuration = 2.4f; // ignore the walk's own length: the dash lasts this long
                anim.Play(dash.clip, true, dashClip == moves.walkClip ? 3.2f : 1.7f);
                Vector3 from = transform.position - (opponent != null ? opponent.transform.position : transform.position);
                sigAngle = Mathf.Atan2(from.z, from.x);
                if (opponent != null && !opponent.IsKO) opponent.MakeDizzy(moveDuration + dizzySeconds, 720f);
            }
        }

        private void RunSignature(float p)
        {
            if (signature == Signature.SkyPound)
            {
                const float up = 0.15f, down = 0.62f; // part of the move spent in the air
                float k = Mathf.InverseLerp(up, down, p);
                if (p < down && opponent != null) sigTarget = Vector3.Lerp(sigTarget, opponent.transform.position, Time.deltaTime * 2f); // steer toward them
                Vector3 flat = Vector3.Lerp(sigStart, sigTarget - ToOpponent * 0.4f * scale, k);
                transform.position = new Vector3(Mathf.Clamp(flat.x, -arenaHalfWidth, arenaHalfWidth), 0f, Mathf.Clamp(flat.z, -arenaHalfWidth, arenaHalfWidth));
                float peak = 3.2f * scale; // metres above the floor at the top of the jump
                if (body != null) body.localPosition = Vector3.up * (p > up && p < down ? 4f * peak * k * (1f - k) : 0f);
                if (opponent != null && p < down) TurnToward(ToOpponent);
                if (!sigHit && p >= down)
                {
                    sigHit = true;
                    if (body != null) body.localPosition = Vector3.zero;
                    Pounded?.Invoke(this);
                    if (opponent != null && !opponent.IsKO && Distance <= 2.6f * scale)
                    {
                        float dealt = opponent.TakeHit(25f * powerMul, true, 1f, transform.position);
                        AddSpecial(dealt * 1f);
                        Hitstop(0.18f);
                        opponent.Hitstop(0.18f);
                    }
                }
            }
            else if (opponent != null)
            {
                // Circle the opponent: about two and a half laps.
                float lapSpeed = Mathf.PI * 2f * 2.5f / Mathf.Max(0.1f, moveDuration);
                sigAngle += lapSpeed * Time.deltaTime;
                float r = 1.5f * Mathf.Max(scale, opponent.scale);
                Vector3 c = opponent.transform.position;
                Vector3 pos = c + new Vector3(Mathf.Cos(sigAngle), 0f, Mathf.Sin(sigAngle)) * r;
                Vector3 tangent = new Vector3(-Mathf.Sin(sigAngle), 0f, Mathf.Cos(sigAngle));
                transform.position = new Vector3(Mathf.Clamp(pos.x, -arenaHalfWidth, arenaHalfWidth), 0f, Mathf.Clamp(pos.z, -arenaHalfWidth, arenaHalfWidth));
                if (body != null) body.rotation = Quaternion.LookRotation(tangent);
                // A few quick hits while running past.
                if (!sigHit && p > 0.5f)
                {
                    sigHit = true;
                    opponent.Health = Mathf.Max(1f, opponent.Health - 6f * powerMul);
                    opponent.GotHit?.Invoke(opponent, 6f, false);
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
        public void MakeDizzy(float seconds, float degreesPerSecond)
        {
            if (IsKO) return;
            Current = null;
            queuedNext = null;
            IsBlocking = false;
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
        private float Progress => moveDuration <= 0f ? 1f : moveElapsed / moveDuration;

        public void Hitstop(float seconds) => hitstopUntil = Mathf.Max(hitstopUntil, Time.time + seconds);
        /// Pushes this gorilla along dir (flat) at the given speed, slowing down quickly.
        public void Knockback(Vector3 dir, float metresPerSecond)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) dir = -Forward;
            var v = dir.normalized * metresPerSecond;
            if (v.sqrMagnitude > knockVel.sqrMagnitude) knockVel = v;
        }
        /// Testing shortcut: fill the meter right away.
        public void FillSpecial() => Special = moves.specialMax;
        public void PickUpWeapon() { if (weapon != null) weapon.enabled = true; }

        private float ReadyAt(GorillaMove m) => readyAt.TryGetValue(m, out var t) ? t : 0f;

        public void ResetFighter(Vector3 position)
        {
            Health = moves.maxHealth;
            Special = 0f;
            readyAt.Clear();
            stunnedUntil = buffUntil = bufferedUntil = 0f;
            knockVel = Vector3.zero;
            queuedNext = null;
            roarPending = false;
            sigActive = false;
            spinUntil = 0f;
            if (stars != null) Destroy(stars);
            if (body != null) body.localPosition = Vector3.zero;
            IsBlocking = false;
            if (weapon != null) weapon.enabled = true;
            transform.position = new Vector3(position.x, 0f, position.z);
            if (body != null) body.rotation = Quaternion.LookRotation(ToOpponent);
            Current = null;
            if (anim.Has(moves.getUp.clip)) Begin(moves.getUp);
            else PlayIdle();
        }

        private void PlayIdle() => anim.Play(anim.Has(moves.idleClip) ? moves.idleClip : "Idle", true, 1f, restart: false);

        public void Tick(GorillaCommand cmd)
        {
            anim.Paused = InHitstop;
            if (InHitstop) return;
            if (knockVel.sqrMagnitude > 0.0001f)
            {
                Slide(knockVel * Time.deltaTime);
                knockVel *= Mathf.Exp(-7f * Time.deltaTime);
            }
            if (IsKO) return;
            if (Time.time >= buffUntil) damageTakenMul = powerMul = speedMul = 1f;

            // Remember attack presses made while busy.
            if (cmd.AnyAttack)
            {
                buffered = cmd;
                bufferedUntil = Time.time + (cmd.special >= 0 ? 0.9f : 0.35f);
            }
            else if (Time.time < bufferedUntil && Current == null)
            {
                cmd.swing = buffered.swing; cmd.kick = buffered.kick; cmd.flipKick = buffered.flipKick;
                cmd.slam = buffered.slam; cmd.lunge = buffered.lunge; cmd.special = buffered.special; cmd.signature = buffered.signature;
            }

            if (Current != null)
            {
                var next = NextInCombo(Current, cmd);
                if (next != null && Progress > 0.25f) queuedNext = next;
                RunMove();
                return;
            }
            if (Time.time < stunnedUntil)
            {
                if (anim.Has(moves.dizzyClip)) anim.Play(moves.dizzyClip, true, 1.2f, restart: false); // dazed
                else anim.Play(moves.block.clip, true, 0.3f, restart: false);
                if (Time.time < spinUntil && body != null) body.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
                return;
            }

            IsBlocking = cmd.block && anim.Has(moves.block.clip);
            if (IsBlocking)
            {
                anim.Play(moves.block.clip, true, 1f, restart: false);
                TurnToward(ToOpponent);
                return;
            }

            if (cmd.AnyAttack) bufferedUntil = 0f;
            bool chain = Time.time - lastMoveEnd < moves.comboWindow;
            if (cmd.signature && SpecialReady && signature != Signature.None)
                UseSignature();
            else if (cmd.special >= 0 && SpecialReady && cmd.special < specials.Length && specials[cmd.special] != null)
                UseSpecial(specials[cmd.special]);
            else if (cmd.lunge && Time.time >= ReadyAt(moves.lunge)) Begin(moves.lunge);
            else if (cmd.flipKick && Time.time >= ReadyAt(moves.flipKick)) Begin(moves.flipKick);
            else if (cmd.slam && Time.time >= ReadyAt(moves.slam)) Begin(moves.slam);
            else if (cmd.swing) Begin(chain && NextInCombo(lastMove, cmd) != null ? NextInCombo(lastMove, cmd) : FirstSwing());
            else if (cmd.kick) Begin(chain && NextInCombo(lastMove, cmd) != null ? NextInCombo(lastMove, cmd) : moves.kick1);
            else if (cmd.taunt && moves.tauntClips.Length > 0)
                Begin(new GorillaMove(moves.tauntClips[UnityEngine.Random.Range(0, moves.tauntClips.Length)], 1.2f), aim: false);
            else Walk(cmd.worldMove);
        }

        private GorillaMove FirstSwing() => HasWeapon ? moves.swing : moves.punch;

        /// The follow-up for a combo move if the matching button is pressed, else null.
        private GorillaMove NextInCombo(GorillaMove m, GorillaCommand cmd)
        {
            if (m == null) return null;
            if (cmd.swing && m == moves.swing) return moves.swing2;
            if (cmd.swing && m == moves.punch) return moves.swipe;
            if (cmd.swing && m == moves.swipe && weapon == null) return moves.punch; // fighters without a hammer can keep punching
            if (cmd.kick && m == moves.kick1) return moves.kick2;
            if (cmd.kick && m == moves.kick2) return moves.kick3;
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
                TurnToward(ToOpponent);
                return;
            }
            Vector3 to = ToOpponent;
            bool backing = Vector3.Dot(wish.normalized, to) < -0.5f;
            float speed = moves.walkSpeed * speedMul;
            float loopDistance = moves.walkLoopDistance;
            // Far away and heading toward the other fighter: run instead of walking.
            bool running = !backing && Distance > moves.runWhenFartherThan * scale && Vector3.Dot(wish.normalized, to) > 0.3f && anim.Has(moves.runClip);
            if (running)
            {
                clip = moves.runClip;
                loopDistance = moves.runLoopDistance;
                speed = moves.runSpeed * speedMul;
            }
            float metresPerSecond = loopDistance / Mathf.Max(0.01f, anim.Length(clip)) * speed * scale * wish.magnitude;
            if (backing)
            {
                // Back away while still facing the other gorilla.
                anim.Play(clip, true, -speed * 0.8f, restart: false);
                TurnToward(to);
                Slide(wish.normalized * metresPerSecond * 0.8f * Time.deltaTime);
            }
            else
            {
                // Walk where you're going, glancing toward the other gorilla.
                anim.Play(clip, true, speed, restart: false);
                TurnToward((wish.normalized + to * 0.35f).normalized);
                Slide(wish.normalized * metresPerSecond * Time.deltaTime);
            }
        }

        private void TurnToward(Vector3 dir)
        {
            if (body == null) return;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) return;
            body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);
        }

        /// aim: snap to face the other gorilla first (attacks). Hurt moves keep the current facing.
        private void Begin(GorillaMove m, bool aim = true)
        {
            if (m == null || !anim.Has(m.clip)) return;
            IsBlocking = false;
            if (aim && body != null) body.rotation = Quaternion.LookRotation(ToOpponent);
            moveDir = Forward; // the move travels this way even if it carries the gorilla past the other one
            Current = m;
            float speed = m.speed * (m.damage > 0f ? speedMul : 1f);
            moveElapsed = 0f;
            moveDuration = anim.Duration(m.clip, speed);
            hitDone = m.damage <= 0f;
            if (m.cooldown > 0f) readyAt[m] = Time.time + moveDuration + m.cooldown;
            anim.Play(m.clip, false, speed);
        }

        private void RunMove()
        {
            moveElapsed += Time.deltaTime;
            float p = Progress;
            if (Current.travel != 0f && moveDuration > 0f)
                Slide(moveDir * (Current.travel * scale * Time.deltaTime / moveDuration));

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
                bool inFront = Vector3.Dot(moveDir, ToOpponent) > 0.2f || Distance < 0.6f * scale;
                if (opponent != null && !opponent.IsKO && !opponent.IsDown && inFront && Distance <= (Current.range + 0.25f) * scale)
                {
                    bool weaponMove = Current == moves.swing || Current == moves.swing2 || Current == moves.punch || Current == moves.swipe;
                    float dmg = Current.damage * powerMul * (weaponMove && !HasWeapon ? moves.unarmedDamage : 1f);
                    float dealt = opponent.TakeHit(dmg, Current.bigHit, HasWeapon ? Current.disarmChance : 0f, transform.position);
                    AddSpecial(dealt * moves.specialPerDamageDealt);
                    float stop = Current.bigHit ? 0.13f : 0.08f;
                    Hitstop(stop);
                    opponent.Hitstop(stop);
                }
            }
            if (p >= Current.endAt)
            {
                var finished = Current;
                lastMove = finished;
                lastMoveEnd = Time.time;
                Current = null;
                if (queuedNext != null)
                {
                    var next = queuedNext;
                    queuedNext = null;
                    bufferedUntil = 0f;
                    Begin(next);
                    return;
                }
                if (finished == moves.knockdown)
                {
                    Begin(moves.getUp, aim: false);
                    return;
                }
                PlayIdle();
            }
        }

        /// Returns the damage actually taken. from: where the attacker stands.
        public float TakeHit(float damage, bool big, float disarmChance, Vector3 from)
        {
            if (IsKO) return 0f;
            Vector3 toAttacker = from - transform.position; toAttacker.y = 0f;
            Vector3 away = toAttacker.sqrMagnitude > 1e-6f ? -toAttacker.normalized : -Forward;
            bool fromBehind = Vector3.Dot(Forward, -away) < -0.3f;
            bool blocked = IsBlocking && Current == null && !fromBehind;
            float taken = damage * damageTakenMul * (blocked ? moves.blockedDamage : 1f) * (fromBehind ? backHitMultiplier : 1f);
            Health = Mathf.Max(0f, Health - taken);
            AddSpecial(taken * moves.specialPerDamageTaken);
            GotHit?.Invoke(this, taken, blocked);
            if (fromBehind) GotBackHit?.Invoke(this);
            queuedNext = null;
            roarPending = false;
            if (sigActive) { sigActive = false; if (body != null) body.localPosition = Vector3.zero; }

            if (IsKO)
            {
                Current = null;
                IsBlocking = false;
                DropWeapon();
                Knockback(away, 3f * scale);
                Begin(moves.dying, aim: false);
                return taken;
            }
            if (blocked)
            {
                Knockback(away, 1.5f * scale); // pushed back a little, guard stays up
                return taken;
            }
            if (UnityEngine.Random.value < disarmChance) DropWeapon();
            Knockback(away, (big ? 5f : 2.5f) * scale);
            // Turn to face whoever hit you (the hit reaction plays facing them).
            if (body != null) body.rotation = Quaternion.LookRotation(-away);
            if (big && anim.Has(moves.knockdown.clip)) Begin(moves.knockdown, aim: false);
            else
            {
                string clip = moves.flinchClips.Length > 0 ? moves.flinchClips[UnityEngine.Random.Range(0, moves.flinchClips.Length)] : "Punch";
                Begin(new GorillaMove(clip, moves.flinchSpeed), aim: false);
            }
            return taken;
        }

        private void DropWeapon()
        {
            if (weapon == null || !weapon.enabled) return;
            weapon.enabled = false;
            WeaponDropped?.Invoke(this);
        }

        private void AddSpecial(float amount) => Special = Mathf.Min(moves.specialMax, Special + amount);

        private void UseSpecial(AbilityDefinition a)
        {
            Special = 0f;
            UsedSpecial?.Invoke(this, a.displayName);
            switch (a.effect)
            {
                case AbilityEffect.Strike:
                    // A lunge with the ability's own reach and power. Always knocks the weapon away.
                    var strike = moves.lunge.Copy();
                    strike.damage = a.damage * moves.abilityDamageScale;
                    strike.travel = Mathf.Max(1f, a.dash);
                    strike.range = Mathf.Max(strike.range, a.range);
                    strike.disarmChance = 1f;
                    strike.cooldown = 0f;
                    Begin(strike);
                    break;
                case AbilityEffect.Stagger:
                    // Roar: the blast happens when the roar peaks (see RoarBlast).
                    Begin(moves.roar);
                    roarPending = true;
                    roarAbility = a;
                    break;
                default:
                    // Armor, PowerBuff and Haste: flex, then the buff lasts a few seconds.
                    Begin(moves.flex);
                    buffName = a.displayName;
                    buffUntil = Time.time + a.duration + moveDuration;
                    if (a.effect == AbilityEffect.Armor) damageTakenMul = a.magnitude;
                    if (a.effect == AbilityEffect.PowerBuff) powerMul = a.magnitude;
                    if (a.effect == AbilityEffect.Haste) speedMul = a.magnitude;
                    break;
            }
        }

        /// Anyone close is blown back, knocked down and dazed.
        private void RoarBlast()
        {
            if (opponent == null || opponent.IsKO) return;
            float reach = Mathf.Max(roarAbility != null ? roarAbility.range : 0f, 3.5f) * scale;
            if (Distance > reach) return;
            opponent.TakeHit(5f, true, 0.5f, transform.position);
            opponent.Knockback(ToOpponent, 9f * scale);
            opponent.stunnedUntil = Time.time + (roarAbility != null ? roarAbility.duration : 1f);
        }

        /// Moves on the floor, staying inside the ring. Gorillas bump into each
        /// other unless one of them is in the air (jumping or flipping over).
        private void Slide(Vector3 delta)
        {
            delta.y = 0f;
            Vector3 p = transform.position + delta;
            p.x = Mathf.Clamp(p.x, -arenaHalfWidth, arenaHalfWidth);
            p.z = Mathf.Clamp(p.z, -arenaHalfWidth, arenaHalfWidth);
            if (opponent != null && !IsAirborne && !opponent.IsAirborne)
            {
                Vector3 o = opponent.transform.position; o.y = 0f;
                Vector3 d = p - o; d.y = 0f;
                float gap = moves.minSeparation * scale;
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
