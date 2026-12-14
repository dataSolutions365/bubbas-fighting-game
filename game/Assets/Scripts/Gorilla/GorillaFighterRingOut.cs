using System;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The raised boxing ring: a knockdown, knockout or throw at the ropes sends a fighter through
    /// them and off the apron, down onto the arena floor. They land, get up, stand on the floor,
    /// and climb back in (walk at the ring, or press jump). Nobody can hit or be hit across the
    /// ropes while one of them is out, so a fighter outside is safe until they climb back.
    /// Only in the flat (side-on) fight; the arena sets ringDrop for the Boxing Ring.
    public partial class GorillaFighter
    {
        /// How far the ring's mat is above the arena floor, in metres. 0: no raised ring.
        [NonSerialized] public float ringDrop;
        /// The outside edge of the apron (the ledge the ring stands on), from the centre.
        [NonSerialized] public float apronHalf = 7.2f;
        /// How far out from the centre the floor around the ring goes.
        [NonSerialized] public float floorHalf = 10.5f;
        public event Action<GorillaFighter> FellOutOfRing;
        public event Action<GorillaFighter> ClimbedBackIn;
        public event Action<GorillaFighter> LandedOnFloor;

        private enum RingStep { None, Falling, Lying, Climbing }
        private RingStep ringStep;
        private bool outside;
        private float ringAt, ringSide = 1f, ringFromX, ringVelX, ringVelY, ringY, outsideSince, ringThrowDamage;

        private const float ClimbSeconds = 1.15f, ClimbUpPart = 0.5f;

        /// Standing on the floor outside the ring (or falling out, or climbing back in).
        public bool IsOutside => outside || ringStep != RingStep.None;
        /// Going through the ropes or climbing back: nobody else is in control of this body.
        private bool InRingMove => ringStep != RingStep.None;
        private bool RaisedRing => ringDrop > 0f && flat;
        /// One fighter is in the ring and the other isn't: they can't reach each other.
        private bool OtherLevel => opponent != null && IsOutside != opponent.IsOutside;
        /// The height of the floor this fighter stands on.
        private float LevelY => InRingMove ? ringY : outside ? -ringDrop : 0f;
        /// The nearest the middle of the body can get to the ring while standing outside.
        private float OutsideNear => apronHalf + Radius + 0.1f;

        /// True when a knockdown, knockout or throw has just carried this fighter through the ropes.
        private bool FallsOutOfRing(Vector3 p)
        {
            if (!RaisedRing || outside || InRingMove || falling) return false;
            // Knocked off your feet (or out, or thrown) up against the ropes: through them you go.
            if (Mathf.Abs(p.x) <= arenaHalfWidth - 0.6f) return false;
            bool knockedOff = flung || IsKO || Current == moves.knockdown;
            if (!knockedOff || Mathf.Abs(knockVel.x) < 0.5f || Mathf.Sign(knockVel.x) != Mathf.Sign(p.x)) return false;
            ringStep = RingStep.Falling;
            ringAt = Time.time;
            ringSide = Mathf.Sign(p.x);
            ringFromX = transform.position.x;
            ringVelX = ringSide * Mathf.Clamp(Mathf.Abs(knockVel.x), 3.6f, 5.5f);
            ringVelY = 2.4f; // up through the ropes, then down off the apron
            ringY = 0f;
            ringThrowDamage = flung && !landed ? flungDamage : 0f; // a throw through the ropes still hurts when it lands
            knockVel = iceVel = Vector3.zero;
            flung = false;
            popSpeed = 0f;
            StopJump();
            IsBlocking = charging = roarPending = false;
            queuedNext = null; hasLater = false;
            hitstopUntil = 0f;
            anim.Paused = false;
            if (stars != null) Destroy(stars);
            if (body != null) body.localPosition = Vector3.zero;
            if (pose != null) pose.airborne = true;
            if (!IsKO)
            {
                Current = null;
                anim.Play(anim.Has(moves.knockdown.clip) ? moves.knockdown.clip : anim.Has("KnockDown") ? "KnockDown" : moves.dying.clip, false, 1.1f);
            }
            FellOutOfRing?.Invoke(this);
            return true;
        }

        /// A throw toward the ropes from anywhere near them carries the fighter all the way out of the
        /// raised ring: fast enough to reach the ropes before landing.
        private void ThrowOutOfRing(Vector3 dir)
        {
            if (!RaisedRing || outside || Mathf.Abs(dir.x) < 0.5f) return;
            float toRopes = arenaHalfWidth - transform.position.x * Mathf.Sign(dir.x);
            if (toRopes > ThrowOutReach) return;
            // The flight lasts about 0.82 s and the slide after it about 1/9 s per metre per second.
            flungVel = dir.normalized * Mathf.Max(flungVel.magnitude, (toRopes + 0.4f) / 0.93f);
        }

        /// How far from the ropes a throw toward them still carries the fighter out of the ring, in metres.
        public float ThrowOutReach = 5f;
        /// How much of the full power meter a fighter loses when they hit the floor outside the ring.
        public float RingOutPowerLoss = 0.25f;
        /// The power lost by the last fall out of the ring (for the popup).
        public float LastPowerLost { get; private set; }

        /// Through the ropes, lying on the floor, or climbing back in. True while it has the body.
        private bool RingTick(GorillaCommand cmd)
        {
            if (!InRingMove) return false;
            anim.Paused = false;
            float t = Time.time - ringAt;
            var p = transform.position;
            switch (ringStep)
            {
                case RingStep.Falling:
                {
                    p.x += ringVelX * Dt;
                    p.x = ringSide * Mathf.Min(Mathf.Abs(p.x), floorHalf);
                    ringVelY -= 13f * Dt;
                    ringY += ringVelY * Dt;
                    // Still over the apron: the body skids along it until it goes over the edge.
                    bool overApron = Mathf.Abs(p.x) < apronHalf + Radius * 0.5f;
                    if (overApron && ringY < 0f) { ringY = 0f; ringVelY = Mathf.Max(ringVelY, 0f); }
                    if (!overApron && ringY <= -ringDrop)
                    {
                        ringY = -ringDrop;
                        outside = true;
                        ringStep = RingStep.Lying;
                        ringAt = Time.time;
                        if (pose != null) pose.airborne = false;
                        if (!IsKO)
                        {
                            Health = Mathf.Max(1f, Health - moves.maxHealth * 0.05f); // the floor is hard
                            GotHit?.Invoke(this, moves.maxHealth * 0.05f, false);
                            if (ringThrowDamage > 0f && opponent != null) opponent.GrabLanded(this, ringThrowDamage);
                            ringThrowDamage = 0f;
                        }
                        // The fall knocks the power out of them too.
                        LastPowerLost = Mathf.Min(Special, moves.specialMax * RingOutPowerLoss);
                        Special -= LastPowerLost;
                        LandedOnFloor?.Invoke(this);
                    }
                    transform.position = new Vector3(p.x, ringY, p.z);
                    return true;
                }
                case RingStep.Lying:
                {
                    transform.position = new Vector3(p.x, -ringDrop, p.z);
                    if (IsKO) return true; // out cold on the floor
                    if (t < 0.55f) return true;
                    ringStep = RingStep.None;
                    outsideSince = Time.time;
                    Begin(moves.getUp, aim: false);
                    return false;
                }
                case RingStep.Climbing:
                {
                    float k = Mathf.Clamp01(t / ClimbSeconds);
                    float inX = ringSide * (arenaHalfWidth - 0.25f);
                    float apronX = ringSide * (apronHalf - 0.25f);
                    if (body != null) body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(Vector3.right * -ringSide), 12f * Dt);
                    if (k < ClimbUpPart)
                    {
                        // Up onto the apron: a pull-up and a hop.
                        float s = Mathf.SmoothStep(0f, 1f, k / ClimbUpPart);
                        p.x = Mathf.Lerp(ringFromX, apronX, s);
                        ringY = Mathf.Lerp(-ringDrop, 0f, s) + 0.35f * Mathf.Sin(s * Mathf.PI);
                    }
                    else
                    {
                        // Then through the ropes, back onto the mat.
                        float s = Mathf.SmoothStep(0f, 1f, (k - ClimbUpPart) / (1f - ClimbUpPart));
                        if (anim.CurrentClip != WalkClip) anim.Play(WalkClip, true, 0.9f);
                        p.x = Mathf.Lerp(apronX, inX, s);
                        ringY = 0f;
                    }
                    transform.position = new Vector3(p.x, ringY, p.z);
                    if (k < 1f) return true;
                    ringStep = RingStep.None;
                    outside = false;
                    ringY = 0f;
                    Current = null;
                    PlayIdle(true);
                    ClimbedBackIn?.Invoke(this);
                    return false;
                }
            }
            return false;
        }

        private string WalkClip => anim.Has(moves.walkClip) ? moves.walkClip : "Walk";

        /// Standing on the floor outside: only walking works. Walk at the ring (or press jump) to
        /// climb back in; after a few seconds out, they head back in by themselves.
        private GorillaCommand OutsideCommand(GorillaCommand cmd)
        {
            var only = GorillaCommand.None;
            only.worldMove = cmd.worldMove;
            if (IsKO || Current != null || InRingMove) return only;
            float toRing = -ringSide;
            bool autoBack = Time.time - outsideSince > 3.5f;
            if (autoBack) only.worldMove = Vector3.right * toRing;
            bool atApron = Mathf.Abs(transform.position.x) <= OutsideNear + 0.2f;
            bool wantsIn = only.worldMove.x * toRing > 0.3f || (cmd.slam && cmd.worldMove.x * ringSide <= 0.3f);
            if (wantsIn && (atApron || cmd.slam)) StartRingClimb();
            return only;
        }

        private void StartRingClimb()
        {
            if (Mathf.Abs(transform.position.x) > OutsideNear + 0.2f)
            {
                // Walk over to the apron first (jump pressed from further out).
                outsideSince = -99f;
                return;
            }
            ringStep = RingStep.Climbing;
            ringAt = Time.time;
            ringFromX = transform.position.x;
            ringY = -ringDrop;
            Current = null;
            IsBlocking = charging = false;
            if (anim.Has("JumpAttack")) anim.Play("JumpAttack", false, anim.Length("JumpAttack") * 0.42f / (ClimbSeconds * ClimbUpPart));
        }

        /// Across the ropes, only harmless swings: no grabs or specials that would pull the other one in.
        private GorillaCommand AcrossTheRopes(GorillaCommand cmd)
        {
            cmd.grab = cmd.super = cmd.ultimate = cmd.signature = cmd.lunge = false;
            cmd.special = -1;
            return cmd;
        }

        /// Where a fighter standing outside may be: on its side of the ring, between the apron and the end of the floor.
        private Vector3 ClampOutside(Vector3 p) =>
            new Vector3(ringSide * Mathf.Clamp(p.x * ringSide, OutsideNear, floorHalf), -ringDrop, p.z);

        /// Puts the body back at the height of the floor it stands on, after anything else in the
        /// frame set it to the mat's height. Inside the ring, a body lying by the ropes is eased back
        /// so it doesn't hang out over the edge.
        public void KeepLevel()
        {
            if (!RaisedRing) return;
            var p = transform.position;
            if (outside && !InRingMove) p = ClampOutside(p);
            else if (!InRingMove)
            {
                p.y = 0f;
                var hips = Bone("Hips");
                var head = Bone("Head");
                float far = Mathf.Max(hips != null ? Mathf.Abs(hips.position.x) : 0f, head != null ? Mathf.Abs(head.position.x) : 0f);
                float over = far - (arenaHalfWidth + 0.25f);
                if (over > 0f && Mathf.Abs(p.x) > arenaHalfWidth - 1.6f * scale)
                    p.x -= Mathf.Sign(p.x) * over * Mathf.Min(1f, 6f * Time.deltaTime);
            }
            else p.y = ringY;
            transform.position = p;
            if (tailSpring == null && !tailLooked) { tailLooked = true; tailSpring = GetComponentInChildren<GorillaTailSpring>(); if (tailSpring != null) tailFloor = tailSpring.floorY; }
            if (tailSpring != null) tailSpring.floorY = tailFloor + p.y;
        }

        private GorillaTailSpring tailSpring;
        private bool tailLooked;
        private float tailFloor;

        private void ResetRing()
        {
            ringStep = RingStep.None;
            outside = false;
            ringY = 0f;
            if (tailSpring != null) tailSpring.floorY = tailFloor;
        }
    }
}
