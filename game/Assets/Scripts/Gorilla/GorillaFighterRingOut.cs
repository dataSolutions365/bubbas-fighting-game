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

        private enum RingStep { None, Falling, Lying, Rising, Climbing }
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
            ringAt = GorillaClock.time;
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
                // Timed so the fall is over (flat on the floor) about when they land.
                string fallClip = anim.Has(moves.knockdown.clip) ? moves.knockdown.clip : anim.Has("KnockDown") ? "KnockDown" : moves.dying.clip;
                // The hedgehog's knockdown ends curled up in a ball; off the ring he lands flat out instead.
                if (fighterId == "hedgehog" && anim.Has(moves.dying.clip)) fallClip = moves.dying.clip;
                anim.Play(fallClip, false, Mathf.Max(1.1f, anim.Length(fallClip) / 0.75f));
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
            float t = GorillaClock.time - ringAt;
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
                    bool overApron = Mathf.Abs(p.x) < apronHalf + Radius * 0.5f || NearestToRing() < apronHalf + 0.1f;
                    if (overApron && ringY < 0f) { ringY = 0f; ringVelY = Mathf.Max(ringVelY, 0f); }
                    if (!overApron && ringY <= -ringDrop)
                    {
                        ringY = -ringDrop;
                        outside = true;
                        ringStep = RingStep.Lying;
                        ringAt = GorillaClock.time;
                        if (pose != null) pose.airborne = false;
                        if (!IsKO)
                        {
                            Health = Mathf.Max(1f, Health - moves.maxHealth * 0.05f); // the floor is hard
                            GotHit?.Invoke(this, moves.maxHealth * 0.05f, false);
                            if (ringThrowDamage > 0f && opponent != null) opponent.GrabLanded(this, ringThrowDamage);
                            ringThrowDamage = 0f;
                        }
                        // Preston (Dec 24): the power meter is kept until it's used, so a fall out of the ring
                        // no longer knocks power out of them (it took a quarter of the meter, and a knockout
                        // through the ropes cost the loser that power going into the next round).
                        LastPowerLost = 0f;
                        LandedOnFloor?.Invoke(this);
                    }
                    transform.position = new Vector3(p.x, ringY, p.z);
                    return true;
                }
                case RingStep.Lying:
                {
                    transform.position = new Vector3(p.x, -ringDrop, p.z);
                    if (IsKO) return true; // out cold on the floor
                    if (t < 0.8f) return true;
                    // Up off the floor in one smooth move from the pose they're lying in, feet kept on the
                    // floor all the way (no get-up clip: those either play the fall backwards or start from
                    // a kneel, and both hang in the air).
                    ringStep = RingStep.Rising;
                    ringAt = GorillaClock.time;
                    anim.Play(anim.Has(moves.idleClip) ? moves.idleClip : "Idle", true, 1f, blend: RiseSeconds);
                    return true;
                }
                case RingStep.Rising:
                {
                    transform.position = new Vector3(p.x, -ringDrop, p.z);
                    if (body != null) body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(FaceDir), 3f * Dt);
                    if (t < RiseSeconds) return true;
                    ringStep = RingStep.None;
                    outsideSince = GorillaClock.time;
                    Current = null;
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

        private const float RiseSeconds = 0.35f; // quick, like springing up: the in-between poses have nothing under them

        private string WalkClip => anim.Has(moves.walkClip) ? moves.walkClip : "Walk";

        /// Standing on the floor outside: only walking works. Walk at the ring (or press jump) to
        /// climb back in; after a few seconds out, they head back in by themselves.
        private GorillaCommand OutsideCommand(GorillaCommand cmd)
        {
            var only = GorillaCommand.None;
            only.worldMove = cmd.worldMove;
            if (IsKO || Current != null || InRingMove) return only;
            float toRing = -ringSide;
            bool autoBack = GorillaClock.time - outsideSince > 3.5f;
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
            ringAt = GorillaClock.time;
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
            // Around the World: he runs off past the ropes and round a planet far above the ring. Leave him be:
            // this would pull him down onto the mat (so he vanished from the planet shot), and its push back from
            // the ropes reads his bones, which online could put him in a different spot on each device.
            if (IsWorldRunning) return;
            var p = transform.position;
            if (outside && !InRingMove) p = ClampOutside(IsKO ? OffTheRingSide(p) : p);
            else if (ringStep == RingStep.Lying || ringStep == RingStep.Rising || (ringStep == RingStep.Falling && ringY < -0.2f)) { p = OffTheRingSide(p); p.y = ringY; }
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
            FloorShadow(p);
            if (pose != null) pose.bodyOnly = outside || (InRingMove && ringY < -0.05f);
            if (tailSpring == null && !tailLooked) { tailLooked = true; tailSpring = GetComponentInChildren<GorillaTailSpring>(); if (tailSpring != null) tailFloor = tailSpring.floorY; }
            if (tailSpring != null) tailSpring.floorY = tailFloor + p.y;
        }

        private Transform floorShadow;
        private Material floorShadowMat;
        private static Texture2D softDisc;

        /// A soft dark patch on the floor under a fighter beside the raised ring. The arena floor down there
        /// gets no clear shadow from the ring's spotlights, and without one the body seems to hover over it.
        private void FloorShadow(Vector3 root)
        {
            bool show = ringDrop > 0f && (outside || (InRingMove && ringY < -0.05f));
            if (!show) { if (floorShadow != null) floorShadow.gameObject.SetActive(false); return; }
            if (floorShadow == null)
            {
                if (softDisc == null)
                {
                    const int n = 64;
                    softDisc = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                        {
                            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                            float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                            softDisc.SetPixel(x, y, new Color(0f, 0f, 0f, alpha * alpha * (3f - 2f * alpha)));
                        }
                    softDisc.Apply();
                }
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "Floor shadow";
                Destroy(q.GetComponent<Collider>());
                var r = q.GetComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                floorShadowMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = softDisc };
                r.sharedMaterial = floorShadowMat;
                floorShadow = q.transform;
            }
            floorShadow.gameObject.SetActive(true);
            // Under the whole body: from the head to the feet when lying down, a round patch when standing.
            // It spans the body from end to end (head, hips, hands and feet), darkest where the body is lowest.
            float floorY = -ringDrop;
            float minX = float.MaxValue, maxX = float.MinValue, low = float.MaxValue;
            foreach (var t in BodyEnds)
            {
                if (t == null) continue;
                var q = t.position;
                minX = Mathf.Min(minX, q.x); maxX = Mathf.Max(maxX, q.x); low = Mathf.Min(low, q.y);
            }
            if (minX > maxX) { minX = maxX = root.x; low = root.y; }
            float lift = Mathf.Max(0f, low - floorY); // fainter and wider while still in the air
            float length = (maxX - minX) * 1.15f + Radius * 1.6f;
            float fade = Mathf.Clamp01(1f - lift / (height * 0.8f));
            floorShadow.position = new Vector3((minX + maxX) * 0.5f, floorY + 0.015f, root.z);
            floorShadow.rotation = Quaternion.Euler(90f, 0f, 0f);
            floorShadow.localScale = new Vector3(length + lift * 0.5f, Radius * 2.6f + lift * 0.3f, 1f);
            floorShadowMat.color = new Color(1f, 1f, 1f, 0.85f * fade);
        }

        private float NearestToRing()
        {
            float nearest = float.MaxValue;
            foreach (var t in BodyEnds) if (t != null) nearest = Mathf.Min(nearest, t.position.x * ringSide);
            return nearest;
        }

        /// A body lying (or getting up) right by the ring is eased out so no part of it is inside the ring's side.
        private Vector3 OffTheRingSide(Vector3 p)
        {
            float nearest = float.MaxValue;
            foreach (var t in BodyEnds)
                if (t != null) nearest = Mathf.Min(nearest, t.position.x * ringSide);
            float into = apronHalf + 0.12f - nearest;
            if (nearest < float.MaxValue && into > 0f) p.x += ringSide * Mathf.Min(into, 4f * Time.deltaTime + into * 0.5f);
            return p;
        }

        private Transform[] bodyEnds;
        /// The hips, head, hands, feet and toes, whatever the rig calls them (found once).
        private Transform[] BodyEnds
        {
            get
            {
                if (bodyEnds != null) return bodyEnds;
                var list = new System.Collections.Generic.List<Transform>();
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name;
                    if (n.Contains("Hips") || n.EndsWith("Head") || n.EndsWith("Hand") || n.EndsWith("Foot") || n.Contains("ToeBase") || n.EndsWith("Toe")
                        || n.EndsWith("Head_end") || n.EndsWith("Spine2"))
                        list.Add(t);
                }
                return bodyEnds = list.ToArray();
            }
        }

        private void OnDestroy()
        {
            if (floorShadow != null) Destroy(floorShadow.gameObject);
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
