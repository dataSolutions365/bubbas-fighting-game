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
        public bool swing, slam, lunge;
        public bool block;   // held
        public bool pickUp;  // grab a dropped weapon
        public int special;  // -1 none, 0 or 1 = which equipped special
        public static GorillaCommand None => new GorillaCommand { special = -1 };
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
        [Tooltip("Tick to make the other gorilla stagger back instead of just flinching.")]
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
        [Tooltip("1 = the walk animation's own speed.")]
        public float walkSpeed = 1.2f;
        [Tooltip("Gorillas can't get closer than this (metres, centre to centre).")]
        public float minSeparation = 0.9f;

        [Header("Attacks (J, J again, K, L)")]
        [Tooltip("Overhead hammer smash (J).")]
        public GorillaMove swing = new GorillaMove("HammerSmash", 1.25f, travel: 0.25f, damage: 9f, range: 1.7f, hitAt: 0.46f, disarmChance: 0.15f);
        [Tooltip("Sideways hammer swing: press J again right after the smash for a combo.")]
        public GorillaMove swing2 = new GorillaMove("HammerSide", 1.35f, travel: 0.2f, damage: 7f, range: 1.6f, hitAt: 0.46f, disarmChance: 0.25f);
        [Tooltip("Seconds after a smash ends in which J does the follow-up swing.")]
        public float comboWindow = 0.45f;
        public GorillaMove slam = new GorillaMove("Jump", 1.4f, travel: 1.0f, damage: 14f, range: 1.5f, hitAt: 0.5f, cooldown: 0.5f, bigHit: true, disarmChance: 0.35f);
        public GorillaMove lunge = new GorillaMove("Leap", 1.0f, travel: 2.2f, damage: 20f, range: 1.6f, hitAt: 0.55f, cooldown: 3f, bigHit: true, disarmChance: 0.5f);
        [Tooltip("Attacks do this much of their damage without the hammer.")]
        [Range(0f, 1f)] public float unarmedDamage = 0.6f;

        [Header("Block (hold S)")]
        public GorillaMove block = new GorillaMove("Block", 1f);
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

        [Header("Getting hit")]
        public GorillaMove flinch = new GorillaMove("Punch", 2.0f, travel: -0.15f);
        public GorillaMove stagger = new GorillaMove("StepBack", 1.6f, travel: -0.65f);
        [Tooltip("Played backward for a knockout (ends lying down), forward to get up again.")]
        public GorillaMove getUp = new GorillaMove("Roll", 1.2f);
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
        public bool HasWeapon => weapon == null || weapon.enabled;
        public GorillaMove Current { get; private set; }
        public bool IsAttacking => Current != null && Current.damage > 0f && !hitDone;
        public float LungeReadyIn => Mathf.Max(0f, lungeReadyAt - Time.time);
        public string BuffText => Time.time < buffUntil ? buffName : null;
        public int Facing => opponent == null || opponent.transform.position.x >= transform.position.x ? 1 : -1;
        public float Distance => opponent == null ? 99f : Mathf.Abs(opponent.transform.position.x - transform.position.x);

        /// victim, damage, was blocked
        public event Action<GorillaFighter, float, bool> GotHit;
        /// The weapon flew out of this gorilla's hand.
        public event Action<GorillaFighter> WeaponDropped;
        /// attacker, ability name
        public event Action<GorillaFighter, string> UsedSpecial;

        private float moveStart;
        private float moveDuration;
        private bool hitDone;
        private float lungeReadyAt;
        private float slamReadyAt;
        private float stunnedUntil;
        // For the J, J combo.
        private GorillaMove lastMove;
        private float lastMoveEnd = -99f;
        private bool comboQueued;
        // Buffs from Armor / PowerBuff / Haste specials.
        private float buffUntil;
        private string buffName;
        private float damageTakenMul = 1f, powerMul = 1f, speedMul = 1f;
        // The move clock stops during hitstop, so a hit freezes both gorillas for a moment.
        private float moveElapsed;
        private float hitstopUntil;
        // Knockback: metres per second pushing this gorilla away from the opponent.
        private float knockSpeed;
        // A button pressed while busy is remembered for a moment and used as soon as possible.
        private GorillaCommand buffered = GorillaCommand.None;
        private float bufferedUntil;
        private float Progress => moveDuration <= 0f ? 1f : moveElapsed / moveDuration;
        public bool InHitstop => Time.time < hitstopUntil;

        /// Freezes this gorilla for a few hundredths of a second (makes hits feel heavy).
        public void Hitstop(float seconds) => hitstopUntil = Mathf.Max(hitstopUntil, Time.time + seconds);
        public void Knockback(float metresPerSecond) => knockSpeed = Mathf.Max(knockSpeed, metresPerSecond);

        public void ResetFighter(float x)
        {
            Health = moves.maxHealth;
            Special = 0f;
            lungeReadyAt = slamReadyAt = stunnedUntil = buffUntil = 0f;
            IsBlocking = false;
            if (weapon != null) weapon.enabled = true;
            transform.position = new Vector3(x, 0f, 0f);
            if (body != null) body.localRotation = Quaternion.Euler(0f, Facing > 0 ? 90f : -90f, 0f);
            Current = null;
            if (anim.Has(moves.getUp.clip)) Begin(moves.getUp);
            else anim.Play("Idle", true);
        }

        public void PickUpWeapon()
        {
            if (weapon != null) weapon.enabled = true;
        }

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

            // Remember attack and special presses made while busy.
            if (cmd.swing || cmd.slam || cmd.lunge || cmd.special >= 0)
            {
                buffered = cmd;
                bufferedUntil = Time.time + (cmd.special >= 0 ? 0.9f : 0.35f);
            }
            else if (Time.time < bufferedUntil && Current == null)
            {
                cmd.swing = buffered.swing;
                cmd.slam = buffered.slam;
                cmd.lunge = buffered.lunge;
                cmd.special = buffered.special;
            }

            if (Current != null)
            {
                // Pressing J during the smash queues the follow-up swing.
                if (cmd.swing && Current == moves.swing && Progress > 0.25f) comboQueued = true;
                RunMove();
                return;
            }
            if (Time.time < stunnedUntil)
            {
                anim.Play(moves.block.clip, true, 0.3f, restart: false);
                return;
            }

            IsBlocking = cmd.block && anim.Has(moves.block.clip);
            if (IsBlocking)
            {
                anim.Play(moves.block.clip, true, 1f, restart: false);
                FaceOpponent();
                return;
            }

            if (cmd.swing || cmd.slam || cmd.lunge || cmd.special >= 0) bufferedUntil = 0f;
            if (cmd.special >= 0 && SpecialReady && cmd.special < specials.Length && specials[cmd.special] != null)
                UseSpecial(specials[cmd.special]);
            else if (cmd.lunge && Time.time >= lungeReadyAt) Begin(moves.lunge);
            else if (cmd.slam && Time.time >= slamReadyAt) Begin(moves.slam);
            else if (cmd.swing)
            {
                bool combo = lastMove == moves.swing && Time.time - lastMoveEnd < moves.comboWindow;
                Begin(combo ? moves.swing2 : moves.swing);
            }
            else Walk(cmd.move);
            FaceOpponent();
        }

        private void Walk(float move)
        {
            if (Mathf.Abs(move) < 0.1f)
            {
                anim.Play("Idle", true, 1f, restart: false);
                return;
            }
            // The walk animation covers about 1.06 m per loop.
            float speed = moves.walkSpeed * speedMul;
            float metresPerSecond = 1.06f / Mathf.Max(0.01f, anim.Length("Walk")) * speed * scale;
            anim.Play("Walk", true, Mathf.Sign(move) * speed, restart: false);
            Slide(Mathf.Sign(move) * Facing * metresPerSecond * Time.deltaTime);
        }

        private void Begin(GorillaMove m)
        {
            if (!anim.Has(m.clip)) return;
            IsBlocking = false;
            FaceOpponent();
            Current = m;
            float speed = m.speed * (m.damage > 0f ? speedMul : 1f);
            moveStart = Time.time;
            moveElapsed = 0f;
            moveDuration = anim.Duration(m.clip, speed);
            hitDone = m.damage <= 0f;
            if (m == moves.lunge) lungeReadyAt = Time.time + moveDuration + m.cooldown;
            if (m == moves.slam) slamReadyAt = Time.time + moveDuration + m.cooldown;
            anim.Play(m.clip, false, speed);
        }

        private void RunMove()
        {
            moveElapsed += Time.deltaTime;
            float p = Progress;
            if (Current.travel != 0f && moveDuration > 0f)
                Slide(Current.travel * scale * Facing * Time.deltaTime / moveDuration);

            if (!hitDone && p >= Current.hitAt)
            {
                hitDone = true;
                if (opponent != null && !opponent.IsKO && Distance <= (Current.range + 0.25f) * scale)
                {
                    float dmg = Current.damage * powerMul * (HasWeapon ? 1f : moves.unarmedDamage);
                    float dealt = opponent.TakeHit(dmg, Current.bigHit, HasWeapon ? Current.disarmChance : 0f);
                    float stop = Current.bigHit ? 0.13f : 0.08f;
                    Hitstop(stop);
                    opponent.Hitstop(stop);
                    AddSpecial(dealt * moves.specialPerDamageDealt);
                }
            }
            if (p >= 1f)
            {
                lastMove = Current;
                lastMoveEnd = Time.time;
                Current = null;
                if (comboQueued && lastMove == moves.swing)
                {
                    comboQueued = false;
                    bufferedUntil = 0f;
                    Begin(moves.swing2);
                    return;
                }
                comboQueued = false;
                anim.Play("Idle", true);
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

            if (IsKO)
            {
                Current = null;
                IsBlocking = false;
                DropWeapon();
                anim.Play(moves.getUp.clip, false, -0.8f); // the get-up played backward ends lying down
                return taken;
            }
            if (blocked)
            {
                Knockback(1.5f * scale); // pushed back a little, guard stays up
                return taken;
            }
            if (UnityEngine.Random.value < disarmChance) DropWeapon();
            Knockback((big ? 5f : 2.5f) * scale);
            Begin(big ? moves.stagger : moves.flinch);
            return taken;
        }

        private void DropWeapon()
        {
            if (weapon == null || !weapon.enabled) return;
            weapon.enabled = false;
            WeaponDropped?.Invoke(this);
        }

        private void AddSpecial(float amount) => Special = Mathf.Min(moves.specialMax, Special + amount);
        /// Testing shortcut: fill the meter right away.
        public void FillSpecial() => Special = moves.specialMax;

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
                    Begin(strike);
                    break;
                case AbilityEffect.Stagger:
                    // Roar: arms up, and anyone close is blown back and dazed.
                    var roar = moves.block.Copy();
                    roar.speed = 1.5f;
                    Begin(roar);
                    if (opponent != null && Distance <= Mathf.Max(a.range, 3.5f) * scale && !opponent.IsKO)
                    {
                        opponent.TakeHit(5f, true, 0.5f);
                        opponent.Knockback(9f * scale);
                        opponent.Stun(a.duration);
                    }
                    break;
                default:
                    // Armor, PowerBuff and Haste: flex, then the buff lasts a few seconds.
                    var flex = moves.block.Copy();
                    flex.speed = 2f;
                    Begin(flex);
                    buffName = a.displayName;
                    buffUntil = Time.time + a.duration;
                    if (a.effect == AbilityEffect.Armor) damageTakenMul = a.magnitude;
                    if (a.effect == AbilityEffect.PowerBuff) powerMul = a.magnitude;
                    if (a.effect == AbilityEffect.Haste) speedMul = a.magnitude;
                    break;
            }
        }

        public void Stun(float seconds)
        {
            Current = null;
            IsBlocking = false;
            Begin(moves.stagger);
            stunnedUntil = Time.time + moveDuration + seconds;
            bufferedUntil = 0f;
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
