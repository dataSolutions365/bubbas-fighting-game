using System;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// What a gorilla wants to do this frame. The keyboard fills it for the
    /// player, and GorillaCpu fills it for the computer.
    public struct GorillaCommand
    {
        public float move;   // -1 back toward own side ... +1 toward the opponent
        public bool swing, slam, lunge;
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

        public GorillaMove(string clip, float speed, float travel = 0f, float damage = 0f, float range = 0f,
                           float hitAt = 0.5f, float cooldown = 0f, bool bigHit = false)
        {
            this.clip = clip; this.speed = speed; this.travel = travel; this.damage = damage;
            this.range = range; this.hitAt = hitAt; this.cooldown = cooldown; this.bigHit = bigHit;
        }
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

        [Header("Attacks (J, W, K)")]
        public GorillaMove swing = new GorillaMove("StaffSmash", 1.7f, travel: 0.2f, damage: 8f, range: 1.6f, hitAt: 0.55f);
        public GorillaMove slam = new GorillaMove("Jump", 1.4f, travel: 1.0f, damage: 14f, range: 1.5f, hitAt: 0.5f, cooldown: 0.5f, bigHit: true);
        public GorillaMove lunge = new GorillaMove("Leap", 1.0f, travel: 2.2f, damage: 20f, range: 1.6f, hitAt: 0.55f, cooldown: 3f, bigHit: true);

        [Header("Getting hit")]
        public GorillaMove flinch = new GorillaMove("Punch", 2.0f, travel: -0.15f);
        public GorillaMove stagger = new GorillaMove("StepBack", 1.6f, travel: -0.65f);
        [Tooltip("Played backward for a knockout (ends lying down), forward to get up again.")]
        public GorillaMove getUp = new GorillaMove("Roll", 1.2f);
    }

    /// One 3D gorilla on the arena floor (the X axis). Turns commands into
    /// moves and checks whether attacks land.
    public class GorillaFighter : MonoBehaviour
    {
        public GorillaMoveSet moves = new GorillaMoveSet();
        public float arenaHalfWidth = 7f;

        public GorillaFighter opponent;
        public GorillaAnimator anim;
        /// The model's pivot, turned to face left or right.
        public Transform body;
        /// How much bigger the gorilla is in the game than in its model file.
        public float scale = 1f;

        public float Health { get; private set; }
        public bool IsKO => Health <= 0f;
        public GorillaMove Current { get; private set; }
        public float LungeReadyIn => Mathf.Max(0f, lungeReadyAt - Time.time);
        public int Facing => opponent == null || opponent.transform.position.x >= transform.position.x ? 1 : -1;
        public float Distance => opponent == null ? 99f : Mathf.Abs(opponent.transform.position.x - transform.position.x);

        /// victim, damage
        public event Action<GorillaFighter, float> GotHit;

        private float moveStart;
        private float moveDuration;
        private bool hitDone;
        private float lungeReadyAt;
        private float slamReadyAt;
        private float Progress => moveDuration <= 0f ? 1f : (Time.time - moveStart) / moveDuration;

        public void ResetFighter(float x)
        {
            Health = moves.maxHealth;
            lungeReadyAt = slamReadyAt = 0f;
            transform.position = new Vector3(x, 0f, 0f);
            if (body != null) body.localRotation = Quaternion.Euler(0f, Facing > 0 ? 90f : -90f, 0f);
            Current = null;
            if (anim.Has(moves.getUp.clip)) Begin(moves.getUp);
            else anim.Play("Idle", true);
        }

        public void Tick(GorillaCommand cmd)
        {
            if (IsKO) return;

            if (Current != null)
            {
                RunMove();
                return;
            }

            if (cmd.lunge && Time.time >= lungeReadyAt) Begin(moves.lunge);
            else if (cmd.slam && Time.time >= slamReadyAt) Begin(moves.slam);
            else if (cmd.swing) Begin(moves.swing);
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
            float metresPerSecond = 1.06f / Mathf.Max(0.01f, anim.Length("Walk")) * moves.walkSpeed * scale;
            anim.Play("Walk", true, Mathf.Sign(move) * moves.walkSpeed, restart: false);
            Slide(Mathf.Sign(move) * Facing * metresPerSecond * Time.deltaTime);
        }

        private void Begin(GorillaMove m)
        {
            if (!anim.Has(m.clip)) return;
            FaceOpponent();
            Current = m;
            moveStart = Time.time;
            moveDuration = anim.Duration(m.clip, m.speed);
            hitDone = m.damage <= 0f;
            if (m == moves.lunge) lungeReadyAt = Time.time + moveDuration + m.cooldown;
            if (m == moves.slam) slamReadyAt = Time.time + moveDuration + m.cooldown;
            anim.Play(m.clip, false, m.speed);
        }

        private void RunMove()
        {
            float p = Progress;
            if (Current.travel != 0f && moveDuration > 0f)
                Slide(Current.travel * scale * Facing * Time.deltaTime / moveDuration);

            if (!hitDone && p >= Current.hitAt)
            {
                hitDone = true;
                if (opponent != null && !opponent.IsKO && Distance <= Current.range * scale)
                    opponent.TakeHit(Current.damage, Current.bigHit);
            }
            if (p >= 1f)
            {
                Current = null;
                anim.Play("Idle", true);
            }
        }

        public void TakeHit(float damage, bool big)
        {
            if (IsKO) return;
            Health = Mathf.Max(0f, Health - damage);
            GotHit?.Invoke(this, damage);
            if (IsKO)
            {
                Current = null;
                anim.Play(moves.getUp.clip, false, -0.8f); // the get-up played backward ends lying down
                return;
            }
            Begin(big ? moves.stagger : moves.flinch);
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
