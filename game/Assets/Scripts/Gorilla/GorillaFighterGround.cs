using UnityEngine;

namespace Bubba.Gorilla
{
    /// Hitting a fighter who is on the floor. Press punch or kick next to a
    /// knocked-down fighter:
    ///   fighters with arms   drop on top of them and rain down punches (the takedown's ground punches)
    ///   the dino             stomps on them
    /// Each fall can be punished once (see groundHitsPerFall), then they roll away and get up.
    public partial class GorillaFighter
    {
        [Header("Hitting a fighter on the ground")]
        [Tooltip("Ground attacks a fighter can take each time it is knocked down.")]
        public int groundHitsPerFall = 1;
        [Tooltip("Damage of a stomp on a fighter lying down (before strength).")]
        public float stompDamage = 7f;
        [Tooltip("How far (metres, past touching) a fighter can be from someone lying down and still hit them there.")]
        public float groundReach = 1.3f;
        [Tooltip("Extra reach for heavy hitters, whose hits throw people further (times impact past 1).")]
        public float groundReachPerImpact = 1.2f;

        private int groundHitsTaken;   // this fall
        private bool pounding;         // the takedown's ground punches, joined after the tackle
        private Vector3 poundFrom;     // where the attacker stood when it dropped on them
        /// Frame of the takedown animation where a ground pound joins it: diving on top of them.
        private const float PoundStartFrame = 40f;

        /// Lying on the floor, open to being hit there.
        public bool LyingOpen => !IsKO && heldBy == null && !Untouchable && !IsGrappling && groundHitsTaken < groundHitsPerFall
            && ((Current == moves.knockdown && Progress >= 0.3f) || (Current == moves.getUp && Progress < 0.3f) || (flung && landed));

        /// Close enough to a fighter on the floor to hit them there, and has a move for it.
        public bool CanHitDowned => opponent != null && opponent.LyingOpen && !OtherLevel && !jumping && !InSpecial && grab == Grab.None
            && Distance <= Gap + GroundReach && (anim.Has("GroundPunch") || anim.Has("FootStomp"));

        private float GroundReach => (groundReach + groundReachPerImpact * Mathf.Max(0f, impact - 1f)) * Mathf.Max(1f, scale);

        /// Called every frame: a fighter back on its feet can be punished again next time it falls.
        private void GroundTick()
        {
            if (!IsDown && heldBy == null) groundHitsTaken = 0;
        }

        /// Punch or kick pressed next to a fighter lying down.
        private void HitDowned()
        {
            var v = opponent;
            v.groundHitsTaken++;
            if (anim.Has("GroundPunch")) { StartPound(); return; }
            // The dino has no hands for it: a big stomp on them instead.
            var stomp = new GorillaMove("FootStomp", 1.1f, damage: stompDamage, hitAt: 0.444f) { limb = "RightFoot", aimAt = "Hips", stepIn = 1.6f, groundHit = true };
            Begin(stomp);
            // Step up to the middle of the body: it lies further back than where they stood.
            float lying = v.height * 0.35f;
            float off = Distance + lying - Mathf.Max(ContactDistance(stomp), Gap);
            stepTotal = Mathf.Clamp(off, 0f, GroundReach + lying);
            connecting = true;
        }

        /// Drop on top of them and punch, using the end of the takedown.
        private void StartPound()
        {
            var v = opponent;
            if (HammerDrawn) SetHammer(true, false);
            v.flung = false;
            v.DropWeapon();
            v.GetHeld(this, lifted: false);
            v.LieOnBack(0.45f); // a soft roll onto the back, not a snap
            grabDir = ToOpponent;
            float size = height / 1.8f;
            // Line the takedown up so the one on the floor stays where they fell.
            float path = TakedownPathAt(PoundStartFrame) * 0.7f * size;
            float apart = PoundApart(PoundStartFrame, size);
            Vector3 them = v.transform.position; them.y = 0f;
            grabFrom = them - grabDir * (path + apart);
            poundFrom = transform.position;
            Current = null;
            IsBlocking = charging = false;
            queuedNext = null; hasLater = false;
            pounding = true;
            NextGrab(Grab.Takedown, "GroundPunch", 1.15f);
            float start = PoundStartFrame / (30f * 1.15f);
            grabAt = Time.time - start;
            anim.Skip(Mathf.Clamp01(PoundStartFrame / 30f / Mathf.Max(0.01f, anim.Length("GroundPunch"))), keepBlend: true);
            grabStep = 2; // they're already down: straight to the punches
            Grappled?.Invoke(this, "GROUND POUND!", them, false);
        }

        private static float TakedownPathAt(float frame)
        {
            int i = Mathf.Min((int)(frame / 9f), TakedownPath.Length - 1), j = Mathf.Min(i + 1, TakedownPath.Length - 1);
            return Mathf.Lerp(TakedownPath[i], TakedownPath[j], Mathf.Clamp01(frame / 9f - i));
        }

        private float PoundApart(float frame, float size) => Mathf.Lerp(Gap, 0.12f * size, Mathf.SmoothStep(0f, 1f, (frame - 18f) / 40f));

        /// While joining the takedown, ease from where the attacker stood instead of jumping there.
        private Vector3 PoundEase(Vector3 me, float frame)
        {
            if (!pounding) return me;
            float k = Mathf.SmoothStep(0f, 1f, (frame - PoundStartFrame) / 10f);
            return Vector3.Lerp(new Vector3(poundFrom.x, me.y, poundFrom.z), me, k);
        }

        /// A stomp landed on someone lying down: it hurts and they stay down a moment longer.
        private float GroundHit(GorillaFighter v, float damage)
        {
            float dealt = Mathf.Min(v.Health, damage * v.damageTakenMul);
            v.Health = Mathf.Max(0f, v.Health - dealt);
            v.AddSpecial(dealt * v.moves.specialPerDamageTaken);
            v.GotHit?.Invoke(v, dealt, false);
            Grappled?.Invoke(this, "STOMP!", v.transform.position, true);
            if (v.feel != null) v.feel.Recoil(v.transform.position - transform.position, 0.6f, false);
            if (v.IsKO) { v.DropWeapon(); v.Collapse(); return dealt; }
            // Knocked flat again if it was already getting up.
            if (v.Current == v.moves.getUp)
            {
                v.Begin(v.moves.knockdown, aim: false);
                v.anim.Skip(0.6f, keepBlend: true);
                v.moveElapsed = v.moveDuration * 0.6f;
            }
            return dealt;
        }
    }
}
