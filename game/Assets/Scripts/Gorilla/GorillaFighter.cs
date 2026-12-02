using System;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// What a gorilla wants to do this frame. The keyboard fills it for the
    /// player, and GorillaCpu fills it for the computer.
    public struct GorillaCommand
    {
        public float move;   // -1 back toward own side ... +1 toward the opponent
        public bool punch, smash, jump, roll, stepBack, leap;
    }

    /// One 3D gorilla on the arena floor (the X axis). Turns commands into
    /// the moves from the model file and checks whether attacks land.
    public class GorillaFighter : MonoBehaviour
    {
        [Serializable]
        public class Move
        {
            public string clip;
            public float speed = 1f;
            /// Metres the gorilla travels forward over the whole move (negative = backward).
            public float travel;
            /// 0 = not an attack.
            public float damage;
            public float range;
            /// When the hit lands, as a fraction of the move (0..1).
            public float hitAt = 0.5f;
            /// While true the gorilla can't be hit (rolls, the top of a jump).
            public bool dodges;
            public float cooldown;

            public Move(string clip, float speed, float travel, float damage = 0f, float range = 0f,
                        float hitAt = 0.5f, bool dodges = false, float cooldown = 0f)
            {
                this.clip = clip; this.speed = speed; this.travel = travel; this.damage = damage;
                this.range = range; this.hitAt = hitAt; this.dodges = dodges; this.cooldown = cooldown;
            }
        }

        // Distances are in the model file's metres; they are scaled with the model.
        public Move punch = new Move("Punch", 1.6f, 0f, damage: 7f, range: 1.7f, hitAt: 0.42f);
        public Move smash = new Move("StaffSmash", 1.4f, 0.3f, damage: 13f, range: 2.3f, hitAt: 0.5f);
        public Move jump = new Move("Jump", 1.3f, 1.0f, damage: 11f, range: 1.6f, hitAt: 0.72f);
        public Move roll = new Move("Roll", 1.5f, -0.4f, dodges: true);
        public Move stepBack = new Move("StepBack", 1.6f, -0.65f);
        public Move leap = new Move("Leap", 1.0f, 2.55f, damage: 20f, range: 1.8f, hitAt: 0.8f, cooldown: 4f);
        public Move hurt = new Move("StepBack", 2.4f, -0.45f);

        public float walkSpeedScale = 1.2f;
        public float maxHealth = 100f;
        public float arenaHalfWidth = 7f;
        public float minSeparation = 1.1f;

        public GorillaFighter opponent;
        public GorillaAnimator anim;
        /// The model's pivot, turned to face left or right.
        public Transform body;
        /// How much bigger the gorilla is in the game than in its model file.
        public float scale = 1f;

        public float Health { get; private set; }
        public bool IsKO => Health <= 0f;
        public Move Current { get; private set; }
        public bool IsDodging => Current != null && Current.dodges && Progress > 0.1f && Progress < 0.85f;
        public float LeapReadyIn => Mathf.Max(0f, leapReadyAt - Time.time);
        public int Facing => opponent == null || opponent.transform.position.x >= transform.position.x ? 1 : -1;
        public float Distance => opponent == null ? 99f : Mathf.Abs(opponent.transform.position.x - transform.position.x);

        public event Action<GorillaFighter, float> GotHit;

        private float moveStart;
        private float moveDuration;
        private bool hitDone;
        private float leapReadyAt;
        private float Progress => moveDuration <= 0f ? 1f : (Time.time - moveStart) / moveDuration;

        private void Awake() => Health = maxHealth;

        public void ResetFighter(float x)
        {
            Health = maxHealth;
            Current = null;
            leapReadyAt = 0f;
            transform.position = new Vector3(x, 0f, 0f);
            anim.Play("Idle", true);
        }

        public void Tick(GorillaCommand cmd)
        {
            if (IsKO) return;

            if (Current != null)
            {
                RunMove();
                return;
            }

            if (cmd.leap && Time.time >= leapReadyAt) Begin(leap);
            else if (cmd.smash) Begin(smash);
            else if (cmd.punch) Begin(punch);
            else if (cmd.jump) Begin(jump);
            else if (cmd.roll) Begin(roll);
            else if (cmd.stepBack) Begin(stepBack);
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
            // The walk clip covers about 1.06 m per loop.
            float metresPerSecond = 1.06f / Mathf.Max(0.01f, anim.Length("Walk")) * walkSpeedScale * scale;
            anim.Play("Walk", true, Mathf.Sign(move) * walkSpeedScale, restart: false);
            Slide(Mathf.Sign(move) * Facing * metresPerSecond * Time.deltaTime);
        }

        private void Begin(Move m)
        {
            if (!anim.Has(m.clip)) return;
            FaceOpponent();
            Current = m;
            moveStart = Time.time;
            moveDuration = anim.Duration(m.clip, m.speed);
            hitDone = m.damage <= 0f;
            if (m.cooldown > 0f) leapReadyAt = Time.time + m.cooldown + moveDuration;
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
                if (opponent != null && !opponent.IsKO && !opponent.IsDodging && Distance <= Current.range * scale)
                    opponent.TakeHit(Current.damage, Facing);
            }
            if (p >= 1f)
            {
                Current = null;
                anim.Play("Idle", true);
            }
        }

        public void TakeHit(float damage, int fromFacing)
        {
            if (IsKO) return;
            Health = Mathf.Max(0f, Health - damage);
            GotHit?.Invoke(this, damage);
            if (IsKO)
            {
                Current = null;
                anim.Play("Roll", false, -0.8f); // played backwards it ends lying down
                return;
            }
            Begin(hurt);
        }

        /// Moves along X, staying inside the arena and not walking through the other gorilla.
        private void Slide(float dx)
        {
            Vector3 p = transform.position;
            float x = Mathf.Clamp(p.x + dx, -arenaHalfWidth, arenaHalfWidth);
            if (opponent != null)
            {
                float ox = opponent.transform.position.x;
                float gap = minSeparation * scale;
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
