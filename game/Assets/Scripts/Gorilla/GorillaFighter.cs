using System;
using Bubba.Abilities;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// What a gorilla wants to do this frame. The keyboard fills it for the
    /// player, and GorillaCpu fills it for the computer.
    public struct GorillaCommand
    {
        public float move;   // -1 back toward own side ... +1 toward the opponent
        public bool swing, kick, flipKick, slam, lunge, taunt;
        public bool block;   // held
        public bool pickUp;  // grab a dropped weapon
        public int special;  // -1 none, 0 or 1 = which equipped special
        public static GorillaCommand None => new GorillaCommand { special = -1 };
        public bool AnyAttack => swing || kick || flipKick || slam || lunge || special >= 0;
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
        public GorillaMove flipKick = new GorillaMove("FlipKick", 1.4f, travel: 0.8f, damage: 14f, range: 1.7f, hitAt: 0.49f, cooldown: 1.5f, bigHit: true, disarmChance: 0.4f);
        public GorillaMove slam = new GorillaMove("JumpAttack", 1.6f, travel: 1.05f, damage: 14f, range: 1.6f, hitAt: 0.5f, cooldown: 1f, bigHit: true, disarmChance: 0.35f);
        public GorillaMove lunge = new GorillaMove("Leap", 1.0f, travel: 2.2f, damage: 18f, range: 1.6f, hitAt: 0.55f, cooldown: 3f, bigHit: true, disarmChance: 0.5f);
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

    /// One 3D gorilla on the arena floor (the X axis). Turns commands into
    /// moves, checks whether attacks land, and keeps the special meter.
    public class GorillaFighter : MonoBehaviour
    {
        public GorillaMoveSet moves = new GorillaMoveSet();
        public float arenaHalfWidth = 7f;
        /// The two special abilities this gorilla can use when the meter is full.
        public AbilityDefinition[] specials = new AbilityDefinition[2];

        public GorillaFighter opponent;
        public GorillaAnimator anim;
        /// The model's pivot, turned to face left or right.
        public Transform body;
        /// The hammer in the gorilla's hand (hidden when it gets knocked away).
        public Renderer weapon;
        /// How much bigger the gorilla is in the game than in its model file.
        public float scale = 1f;

        public float Health { get; private set; }
        public float Special { get; private set; }
        public bool SpecialReady => Special >= moves.specialMax;
        public bool IsKO => Health <= 0f;
        public bool IsBlocking { get; private set; }
        public bool IsDown => Current == moves.knockdown || Current == moves.getUp;
        public bool HasWeapon => weapon == null || weapon.enabled;
        public GorillaMove Current { get; private set; }
        public bool IsAttacking => Current != null && Current.damage > 0f && !hitDone;
        public float LungeReadyIn => Mathf.Max(0f, ReadyAt(moves.lunge) - Time.time);
        public string BuffText => Time.time < buffUntil ? buffName : null;
        public int Facing => opponent == null || opponent.transform.position.x >= transform.position.x ? 1 : -1;
        public float Distance => opponent == null ? 99f : Mathf.Abs(opponent.transform.position.x - transform.position.x);
        public bool InHitstop => Time.time < hitstopUntil;

        /// victim, damage, was blocked
        public event Action<GorillaFighter, float, bool> GotHit;
        /// The weapon flew out of this gorilla's hand.
        public event Action<GorillaFighter> WeaponDropped;
        /// attacker, ability name
        public event Action<GorillaFighter, string> UsedSpecial;

        private float moveDuration;
        private float moveElapsed;
        private bool hitDone;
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
        private float knockSpeed;
        // A button pressed while busy is remembered for a moment.
        private GorillaCommand buffered = GorillaCommand.None;
        private float bufferedUntil;
        // Roar: blow the opponent back when the roar peaks.
        private bool roarPending;
        private AbilityDefinition roarAbility;
        private float Progress => moveDuration <= 0f ? 1f : moveElapsed / moveDuration;

        public void Hitstop(float seconds) => hitstopUntil = Mathf.Max(hitstopUntil, Time.time + seconds);
        public void Knockback(float metresPerSecond) => knockSpeed = Mathf.Max(knockSpeed, metresPerSecond);
        /// Testing shortcut: fill the meter right away.
        public void FillSpecial() => Special = moves.specialMax;
        public void PickUpWeapon() { if (weapon != null) weapon.enabled = true; }

        private float ReadyAt(GorillaMove m) => readyAt.TryGetValue(m, out var t) ? t : 0f;

        public void ResetFighter(float x)
        {
            Health = moves.maxHealth;
            Special = 0f;
            readyAt.Clear();
            stunnedUntil = buffUntil = bufferedUntil = 0f;
            knockSpeed = 0f;
            queuedNext = null;
            roarPending = false;
            IsBlocking = false;
            if (weapon != null) weapon.enabled = true;
            transform.position = new Vector3(x, 0f, 0f);
            if (body != null) body.localRotation = Quaternion.Euler(0f, Facing > 0 ? 90f : -90f, 0f);
            Current = null;
            if (anim.Has(moves.getUp.clip)) Begin(moves.getUp);
            else PlayIdle();
        }

        private void PlayIdle() => anim.Play(anim.Has(moves.idleClip) ? moves.idleClip : "Idle", true, 1f, restart: false);

        public void Tick(GorillaCommand cmd)
        {
            anim.Paused = InHitstop;
            if (InHitstop) return;
            if (knockSpeed > 0.01f)
            {
                Slide(-Facing * knockSpeed * Time.deltaTime);
                knockSpeed *= Mathf.Exp(-7f * Time.deltaTime);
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
                cmd.slam = buffered.slam; cmd.lunge = buffered.lunge; cmd.special = buffered.special;
            }

            if (Current != null)
            {
                // Pressing the same button during a combo move queues the next hit.
                var next = NextInCombo(Current, cmd);
                if (next != null && Progress > 0.25f) queuedNext = next;
                RunMove();
                return;
            }
            if (Time.time < stunnedUntil)
            {
                anim.Play(moves.block.clip, true, 0.3f, restart: false); // dazed
                return;
            }

            IsBlocking = cmd.block && anim.Has(moves.block.clip);
            if (IsBlocking)
            {
                anim.Play(moves.block.clip, true, 1f, restart: false);
                FaceOpponent();
                return;
            }

            if (cmd.AnyAttack) bufferedUntil = 0f;
            bool chain = Time.time - lastMoveEnd < moves.comboWindow;
            if (cmd.special >= 0 && SpecialReady && cmd.special < specials.Length && specials[cmd.special] != null)
                UseSpecial(specials[cmd.special]);
            else if (cmd.lunge && Time.time >= ReadyAt(moves.lunge)) Begin(moves.lunge);
            else if (cmd.flipKick && Time.time >= ReadyAt(moves.flipKick)) Begin(moves.flipKick);
            else if (cmd.slam && Time.time >= ReadyAt(moves.slam)) Begin(moves.slam);
            else if (cmd.swing) Begin(chain && NextInCombo(lastMove, cmd) != null ? NextInCombo(lastMove, cmd) : FirstSwing());
            else if (cmd.kick) Begin(chain && NextInCombo(lastMove, cmd) != null ? NextInCombo(lastMove, cmd) : moves.kick1);
            else if (cmd.taunt && moves.tauntClips.Length > 0)
                Begin(new GorillaMove(moves.tauntClips[UnityEngine.Random.Range(0, moves.tauntClips.Length)], 1.2f));
            else Walk(cmd.move);
            FaceOpponent();
        }

        private GorillaMove FirstSwing() => HasWeapon ? moves.swing : moves.punch;

        /// The follow-up for a combo move if the matching button is pressed, else null.
        private GorillaMove NextInCombo(GorillaMove m, GorillaCommand cmd)
        {
            if (m == null) return null;
            if (cmd.swing && m == moves.swing) return moves.swing2;
            if (cmd.swing && m == moves.punch) return moves.swipe;
            if (cmd.kick && m == moves.kick1) return moves.kick2;
            if (cmd.kick && m == moves.kick2) return moves.kick3;
            return null;
        }

        private void Walk(float move)
        {
            string clip = anim.Has(moves.walkClip) ? moves.walkClip : "Walk";
            if (Mathf.Abs(move) < 0.1f)
            {
                PlayIdle();
                return;
            }
            float speed = moves.walkSpeed * speedMul;
            float metresPerSecond = moves.walkLoopDistance / Mathf.Max(0.01f, anim.Length(clip)) * speed * scale;
            // Walking backward plays the walk a bit slower, in reverse.
            float animSpeed = move > 0f ? speed : -speed * 0.8f;
            anim.Play(clip, true, animSpeed, restart: false);
            Slide(Mathf.Sign(move) * Facing * metresPerSecond * (move > 0f ? 1f : 0.8f) * Time.deltaTime);
        }

        private void Begin(GorillaMove m)
        {
            if (m == null || !anim.Has(m.clip)) return;
            IsBlocking = false;
            FaceOpponent();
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
                Slide(Current.travel * scale * Facing * Time.deltaTime / moveDuration);

            if (roarPending && p >= moves.roar.hitAt)
            {
                roarPending = false;
                RoarBlast();
            }

            if (!hitDone && p >= Current.hitAt)
            {
                hitDone = true;
                if (opponent != null && !opponent.IsKO && !opponent.IsDown && Distance <= (Current.range + 0.25f) * scale)
                {
                    bool weaponMove = Current == moves.swing || Current == moves.swing2 || Current == moves.punch || Current == moves.swipe;
                    float dmg = Current.damage * powerMul * (weaponMove && !HasWeapon ? moves.unarmedDamage : 1f);
                    float dealt = opponent.TakeHit(dmg, Current.bigHit, HasWeapon ? Current.disarmChance : 0f);
                    AddSpecial(dealt * moves.specialPerDamageDealt);
                    float stop = Current.bigHit ? 0.13f : 0.08f;
                    Hitstop(stop);
                    opponent.Hitstop(stop);
                }
            }
            if (p >= 1f)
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
                    Begin(moves.getUp);
                    return;
                }
                PlayIdle();
            }
        }

        /// Returns the damage actually taken.
        public float TakeHit(float damage, bool big, float disarmChance)
        {
            if (IsKO) return 0f;
            bool blocked = IsBlocking && Current == null;
            float taken = damage * damageTakenMul * (blocked ? moves.blockedDamage : 1f);
            Health = Mathf.Max(0f, Health - taken);
            AddSpecial(taken * moves.specialPerDamageTaken);
            GotHit?.Invoke(this, taken, blocked);
            queuedNext = null;
            roarPending = false;

            if (IsKO)
            {
                Current = null;
                IsBlocking = false;
                DropWeapon();
                Knockback(3f * scale);
                Begin(moves.dying);
                return taken;
            }
            if (blocked)
            {
                Knockback(1.5f * scale); // pushed back a little, guard stays up
                return taken;
            }
            if (UnityEngine.Random.value < disarmChance) DropWeapon();
            Knockback((big ? 5f : 2.5f) * scale);
            if (big && anim.Has(moves.knockdown.clip)) Begin(moves.knockdown);
            else
            {
                string clip = moves.flinchClips.Length > 0 ? moves.flinchClips[UnityEngine.Random.Range(0, moves.flinchClips.Length)] : "Punch";
                Begin(new GorillaMove(clip, moves.flinchSpeed));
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
            opponent.TakeHit(5f, true, 0.5f);
            opponent.Knockback(9f * scale);
            opponent.stunnedUntil = Time.time + (roarAbility != null ? roarAbility.duration : 1f);
        }

        /// Moves along X, staying inside the arena and not walking through the other gorilla.
        private void Slide(float dx)
        {
            Vector3 p = transform.position;
            float x = Mathf.Clamp(p.x + dx, -arenaHalfWidth, arenaHalfWidth);
            if (opponent != null)
            {
                float ox = opponent.transform.position.x;
                float gap = moves.minSeparation * scale;
                if (p.x <= ox && x > ox - gap) x = Mathf.Min(x, Mathf.Max(p.x, ox - gap));
                if (p.x > ox && x < ox + gap) x = Mathf.Max(x, Mathf.Min(p.x, ox + gap));
            }
            transform.position = new Vector3(x, p.y, p.z);
        }

        private void FaceOpponent()
        {
            if (body == null) return;
            Quaternion target = Quaternion.Euler(0f, Facing > 0 ? 90f : -90f, 0f);
            body.localRotation = Quaternion.RotateTowards(body.localRotation, target, 720f * Time.deltaTime);
        }
    }
}
