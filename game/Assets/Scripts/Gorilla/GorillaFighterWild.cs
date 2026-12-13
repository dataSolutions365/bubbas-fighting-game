using System;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The wild stuff: ultimate specials (G), being grabbed, falling off
    /// cliffs, burning, sliding on ice and throwing things.
    public partial class GorillaFighter
    {
        [Tooltip("This fighter's wildest special, on G.")]
        public Signature ultimate = Signature.None;
        /// The fighter that has hold of this one.
        [NonSerialized] public GorillaFighter heldBy;
        /// A snowball, rock or brick in the hand.
        [NonSerialized] public GorillaThrowable held;
        [Tooltip("The arena has a drop at the edge.")]
        public bool ledge;
        [Tooltip("The arena floor is ice.")]
        public bool slippery;

        /// Finds the car or dumpster a fighter is being pushed into (set by the arena).
        [NonSerialized] public Func<Vector3, float, GorillaProp> propAt;
        /// Finds the closest car to be thrown onto, or null.
        [NonSerialized] public Func<Vector3, GorillaProp> nearestCar;
        public event Action<GorillaFighter, GorillaProp, Vector3> Smashed;
        private GorillaProp onCar;
        private Vector3 carFrom;
        private float carAt, carDamage, smashedAt = -9f;
        private bool carLanded;
        /// Being thrown onto a car, or lying on one.
        public bool IsOnCar => onCar != null;

        public bool Busy => Current != null || InRingMove || onCar != null || flung || charging || falling || IsKO || IsBlocking || heldBy != null || Time.time < stunnedUntil;
        public bool OnGlobe { get; private set; }
        /// The camera stays with the other fighter during this.
        public bool IsWorldRunning => sigActive && activeSig == Signature.WorldRun;
        public bool IsSlamming => sigActive && activeSig == Signature.FootSlam && wildPhase > 0;
        /// Can't be hit while pulling off an ultimate.
        private bool Untouchable => IsGrappling || (sigActive && (activeSig == Signature.WorldRun || activeSig == Signature.DizzyDash || (IsWild(activeSig) && wildPhase > 0)));

        /// where, how many hits so far
        public event Action<Vector3, int> WildHit;
        public event Action<GorillaFighter> FellOff;

        private static readonly string[] Barrage = { "Jab", "FrontKick", "Cross", "HighKick", "Hook", "BodyCross" };
        private Signature activeSig;
        private int wildPhase, wildCount;
        private float wildAt;
        private Vector3 wildDir, wildSpot, iceVel, fallVel;
        private bool falling;
        private ParticleSystem flames;
        private float burnUntil, burnSaidAt = -99f;

        public void Gesture(string clip, float speed)
        {
            if (Current == null) Begin(new GorillaMove(clip, speed));
        }

        /// Returns true when the fighter has just caught fire.
        public bool Burn(float damage)
        {
            Health = Mathf.Max(0f, Health - damage);
            burnUntil = Time.time + 0.7f;
            if (flames == null) flames = GorillaStage.Flames(transform, Vector3.up * 0.5f * height, new Vector3(0.5f, height * 0.6f, 0.5f), 70f, 0.55f);
            if (IsKO) Collapse();
            if (Time.time < burnSaidAt + 3f) return false;
            burnSaidAt = Time.time;
            return true;
        }

        private void Collapse()
        {
            Current = null;
            IsBlocking = false;
            charging = false;
            if (stars != null) Destroy(stars);
            Begin(moves.dying, aim: false);
        }

        private void ResetWild()
        {
            heldBy = null;
            held = null;
            OnGlobe = falling = false;
            onCar = null;
            wildPhase = 0;
            Uncurl();
            iceVel = Vector3.zero;
            if (flames != null) Destroy(flames.gameObject);
            if (pose != null) { pose.free = false; pose.grip = 0f; }
            if (body != null) { body.localPosition = Vector3.zero; body.rotation = Quaternion.LookRotation(Forward); }
        }

        /// Returns true when the fighter isn't in control of itself this frame.
        private bool WildTick()
        {
            if (flames != null)
            {
                var e = flames.emission;
                e.enabled = Time.time < burnUntil;
            }
            if (falling)
            {
                if (transform.position.y > -38f)
                {
                    fallVel.y -= 13f * Dt;
                    transform.position += fallVel * Dt;
                    if (body != null) body.Rotate(90f * Dt, 0f, 0f, Space.Self);
                }
                return true;
            }
            if (onCar != null) { CarTick(); return true; }
            if (heldBy == null) return false;
            if ((heldBy.sigActive || heldBy.IsGrappling || heldBy.clamping) && !heldBy.IsKO) { anim.Paused = false; return true; }
            LetGo();
            return false;
        }

        private void GetHeld(GorillaFighter by, bool lifted)
        {
            heldBy = by;
            slowUntil = popSpeed = 0f;
            Streak = 0;
            StopJump();
            turnLockUntil = 0f;
            if (body != null) body.localPosition = Vector3.zero;
            Current = null;
            queuedNext = null; hasLater = false;
            IsBlocking = charging = roarPending = false;
            knockVel = iceVel = Vector3.zero;
            stunnedUntil = 0f;
            if (pose != null) { pose.free = lifted; pose.weight = 0f; }
            ClearHands();
        }

        private void LetGo()
        {
            heldBy = null;
            ClearHands();
            if (pose != null) pose.free = false;
            if (body != null)
            {
                var f = body.forward; f.y = 0f;
                body.localPosition = Vector3.zero;
                body.rotation = Quaternion.LookRotation(f.sqrMagnitude > 0.01f ? f : ToOpponent);
            }
        }

        private void StartWild()
        {
            if (IsSuper(activeSig)) { wildCount = 0; StartSuper(); return; }
            if (IsDinoSig(activeSig)) { StartDino(); return; }
            if (IsNewcomerSig(activeSig)) { StartNewcomer(); return; }
            wildPhase = wildCount = ballPasses = 0;
            wildAt = 0f;
            if (activeSig == Signature.SpikyBall)
            {
                Begin(new GorillaMove("Roll", 1f) { passThrough = true, airFrom = -1f, airTo = 2f });
                anim.Play(Current.clip, false, 1.6f);
            }
            else if (IsSword(activeSig)) StartSword();
            else if (activeSig != Signature.WorldRun)
            {
                Begin(new GorillaMove(anim.Has(moves.runClip) ? moves.runClip : moves.walkClip, 1f));
                anim.Play(Current.clip, true, tough ? 1.8f : 3f);
            }
            else
            {
                Begin(new GorillaMove(anim.Has(moves.runClip) ? moves.runClip : moves.walkClip, 1f) { passThrough = true, airFrom = -1f, airTo = 2f });
                anim.Play(Current.clip, true, 3f);
                // Off the screen, to come back from the other side.
                float away = opponent != null && opponent.transform.position.x < transform.position.x ? 1f : -1f;
                wildDir = flat ? Vector3.right * away : Vector3.Cross(Vector3.up, ToOpponent);
                if (body != null) body.rotation = Quaternion.LookRotation(wildDir);
            }
            moveDuration = 30f; // ends when the special says so
        }

        private void EndWild()
        {
            if (opponent != null && opponent.heldBy == this) opponent.LetGo();
            if (OnGlobe && opponent != null) transform.position = opponent.transform.position - opponent.ToOpponent;
            OnGlobe = false;
            sigActive = false;
            wildPhase = 0;
            Uncurl();
            if (pose != null) { pose.free = false; pose.grip = 0f; }
            if (body != null) { body.localPosition = Vector3.zero; body.rotation = Quaternion.LookRotation(ToOpponent); }
            Current = null;
            lastMoveEnd = Time.time;
            PlayIdle();
        }

        private void RunWild()
        {
            if (opponent == null || opponent.IsKO && opponent.heldBy != this) { EndWild(); return; }
            if (IsSuper(activeSig)) { RunSuper(); return; }
            if (IsDinoSig(activeSig)) { RunDino(); return; }
            if (IsNewcomerSig(activeSig)) { RunNewcomer(); return; }
            if (activeSig == Signature.FootSlam) RunFootSlam();
            else if (activeSig == Signature.WorldRun) RunWorld();
            else if (activeSig == Signature.Flurry) RunFlurry();
            else if (activeSig == Signature.SpikyBall) RunBall();
            else if (IsSword(activeSig)) RunSword();
            else RunArenaHit();
        }

        private void WildDamage(float amount, Vector3 at)
        {
            wildCount++;
            if (!opponent.IsKO) opponent.Health = Mathf.Max(1f, opponent.Health - amount * Strength * power * opponent.damageTakenMul); // the finisher does the knocking out
            WildHit?.Invoke(at, wildCount);
        }

        // ----- Gorilla: grab them by the foot and slam them left and right -----

        private void RunFootSlam()
        {
            float t = moveElapsed;
            if (wildPhase == 0)
            {
                // Charge in and grab: standing, lying down or out of the air.
                TurnToward(ToOpponent);
                Slide(ToOpponent * Mathf.Min(9f * Dt, Mathf.Max(0f, Distance - Gap)));
                if (Distance <= Gap + 0.25f && !opponent.Helpless && opponent.Seizable)
                {
                    if (opponent.IsBlocking && opponent.Current == null)
                    {
                        opponent.TakeHit(20f * power, false, 0f, transform.position, special: true);
                        EndWild();
                        return;
                    }
                    if (TryPairedSlam()) return; // the motion-captured lift and slam, when it's installed
                    opponent.DropWeapon();
                    opponent.GetHeld(this, lifted: true);
                    opponent.anim.Play(opponent.anim.Has("Dizzy") ? "Dizzy" : "Idle", true, 2.5f); // hanging limp
                    anim.Play(anim.Has(moves.guardClip) ? moves.guardClip : "Idle", true, 1f);
                    if (HammerDrawn) SetHammer(true, false);
                    // Turn toward the camera, so the slams go left and right across the screen.
                    wildDir = ToOpponent;
                    if (Camera.main != null)
                    {
                        Vector3 c = Camera.main.transform.position - transform.position; c.y = 0f;
                        if (c.sqrMagnitude > 1f) wildDir = c.normalized;
                    }
                    if (flat) wildDir = Vector3.back;
                    opponent.transform.position = ClampToArena(transform.position + wildDir * 0.6f * scale);
                    wildPhase = 1;
                    wildAt = t;
                }
                else if (t > 2.2f) Missed();
                return;
            }

            const float beat = 0.46f;
            const int slams = 6;
            float u = (t - wildAt) / beat;
            int n = (int)u;
            float k = u - n;
            k = k * k * (2f - k); // slow lift, fast slam
            float from = n == 0 ? Mathf.PI * 0.5f : n % 2 == 1 ? 0f : Mathf.PI;
            float to = n % 2 == 0 ? 0f : Mathf.PI;
            float angle = Mathf.Lerp(from, to, k);
            Vector3 right = Vector3.Cross(Vector3.up, wildDir);
            // The body swings a little past flat, so the head and back hit the floor.
            float lean = Mathf.Lerp(-0.12f, Mathf.PI + 0.12f, angle / Mathf.PI);
            Vector3 along = right * Mathf.Cos(lean) + Vector3.up * Mathf.Sin(lean);
            Vector3 grip = transform.position + wildDir * 0.62f * scale + right * Mathf.Cos(angle) * 0.35f * scale
                           + Vector3.up * Mathf.Lerp(0.3f, 1.75f, Mathf.Sin(angle)) * scale;

            if (n > wildCount)
            {
                Vector3 spot = transform.position + wildDir * 0.62f * scale + right * ((n - 1) % 2 == 0 ? 1f : -1f) * 1.4f;
                WildDamage(3f, spot);
                if (n >= slams)
                {
                    // And throw them away.
                    var victim = opponent;
                    Vector3 toss = flat ? Vector3.right : wildDir; // the last slam was to the right
                    victim.transform.position = ClampToArena(transform.position + toss * (Gap + 0.2f));
                    EndWild();
                    var car = victim.nearestCar?.Invoke(transform.position);
                    if (car != null) victim.ThrowOnto(car, 6f * Strength * power);
                    else
                    {
                        victim.TakeHit(4f * Strength * power, true, 1f, transform.position, special: true);
                        victim.Knockback(toss, 8f);
                    }
                    Hitstop(0.1f);
                    return;
                }
            }
            if (body != null) body.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(Mathf.Cos(angle) * 32f, Vector3.up) * wildDir);
            if (pose != null) { pose.grip = 1f; pose.gripAt = grip; }
            if (opponent.body != null)
            {
                opponent.body.rotation = Quaternion.LookRotation(-wildDir, along);
                var foot = opponent.Bone("LeftFoot");
                if (foot != null) opponent.body.position += grip - foot.position;
            }
        }

        // ----- Hedgehog: run around the world, then a blur of hits -----

        private void RunWorld()
        {
            const float leave = 0.45f, back = 2.7f, gapTime = 0.11f;
            const int hits = 14;
            float t = moveElapsed;
            if (t < leave)
            {
                transform.position += wildDir * 45f * Dt;
                return;
            }
            if (t < back)
            {
                // Three and a half laps of planet Earth.
                OnGlobe = true;
                if (pose != null) pose.free = true;
                float a = Mathf.PI * 0.5f - (t - leave) / (back - leave) * 3.5f * Mathf.PI * 2f;
                var up = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                transform.position = GorillaGlobe.Home + up * GorillaGlobe.Radius;
                if (body != null) body.rotation = Quaternion.LookRotation(new Vector3(Mathf.Sin(a), -Mathf.Cos(a), 0f), up);
                return;
            }
            if (wildPhase == 0)
            {
                OnGlobe = false;
                if (pose != null) pose.free = false;
                transform.position = ClampToArena(opponent.transform.position - wildDir * 5f);
                if (flat && Distance < Gap) transform.position = ClampToArena(opponent.transform.position + wildDir * 5f); // no room on that side
                FaceOpponentNow();
                wildPhase = 1;
                wildAt = t;
            }
            if (wildPhase == 1)
            {
                // Back home at full speed.
                transform.position = Vector3.MoveTowards(transform.position, opponent.transform.position, Mathf.Min(38f * Dt, Mathf.Max(0f, Distance - Gap)));
                FaceOpponentNow();
                if (Distance > Gap + 0.15f || !opponent.Seizable) return;
                if (opponent.IsBlocking && opponent.Current == null)
                {
                    opponent.TakeHit(20f * power, false, 0f, transform.position, special: true);
                    EndWild();
                    return;
                }
                opponent.GetHeld(this, lifted: false);
                wildPhase = 2;
                wildAt = t;
                wildSpot = transform.position;
            }
            if (wildPhase == 2)
            {
                if (t >= wildAt + wildCount * gapTime)
                {
                    if (wildCount >= hits)
                    {
                        wildPhase = 3;
                        wildAt = t;
                        if (flat)
                        {
                            // Finish from the side, with the most room for them to fly.
                            float s = opponent.transform.position.x > 0f ? 1f : -1f;
                            transform.position = ClampToArena(opponent.transform.position + Vector3.right * s * (Gap + 0.1f));
                            FaceOpponentNow();
                        }
                        anim.Play("Uppercut", false, 1.5f);
                        return;
                    }
                    // Hit, and flash to another side.
                    string clip = Barrage[wildCount % Barrage.Length];
                    if (anim.Has(clip)) anim.Play(clip, false, 3.2f);
                    opponent.anim.Play(wildCount % 2 == 0 ? "HitHead" : "HitRib", false, 2f);
                    var chest = opponent.Bone("Spine2");
                    WildDamage(1.5f, chest != null ? chest.position : opponent.transform.position + Vector3.up);
                    Vector3 side = Quaternion.Euler(0f, UnityEngine.Random.Range(70f, 170f) * (wildCount % 2 == 0 ? 1f : -1f), 0f) * -ToOpponent;
                    wildSpot = opponent.transform.position - ToOpponent * Gap + (side + ToOpponent).normalized * Gap * 1.5f;
                    Vector3 off = wildSpot - opponent.transform.position; off.y = 0f;
                    wildSpot = opponent.transform.position + off.normalized * (Gap + 0.1f);
                }
                transform.position = Vector3.MoveTowards(transform.position, wildSpot, 24f * Dt);
                FaceOpponentNow();
                return;
            }
            // The finisher: an uppercut that sends them flying.
            if (wildPhase != 3) return;
            float p = (t - wildAt) / Mathf.Max(0.05f, anim.Duration("Uppercut", 1.5f));
            if (p >= 0.3f && opponent.heldBy == this)
            {
                opponent.LetGo();
                opponent.TakeHit(9f * Strength * power, true, 0.5f, transform.position, special: true);
                opponent.Knockback(ToOpponent, 6f);
                Hitstop(0.14f);
                opponent.Hitstop(0.14f);
            }
            if (p >= 0.95f) EndWild();
        }

        // ----- Cars and dumpsters -----

        /// Knocked hard into something at the edge of the street.
        private bool Crashes(Vector3 p)
        {
            if (propAt == null || onCar != null || knockVel.magnitude < 1.3f * (opponent != null ? opponent.impact : 1f) || Time.time < smashedAt + 1f) return false;
            if (Mathf.Abs(p.x) < arenaHalfWidth && Mathf.Abs(p.z) < arenaHalfWidth) return false;
            var prop = propAt(p, Radius);
            if (prop == null) return false;
            smashedAt = Time.time;
            if (prop.car && !IsKO) { ThrowOnto(prop, 9f); return true; }
            Vector3 push = knockVel;
            knockVel *= -0.3f; // bounce off
            prop.Smash(push);
            if (!IsKO)
            {
                Health = Mathf.Max(0f, Health - 7f);
                if (IsKO) Collapse();
            }
            Smashed?.Invoke(this, prop, transform.position + push.normalized * Radius + Vector3.up * 0.9f);
            Hitstop(0.1f);
            return true;
        }

        /// Sends this fighter flying through the air onto a car roof.
        public void ThrowOnto(GorillaProp car, float damage)
        {
            onCar = car;
            carFrom = transform.position;
            carAt = Time.time;
            carDamage = damage;
            carLanded = false;
            StopJump();
            Current = null;
            queuedNext = null; hasLater = false;
            IsBlocking = charging = roarPending = false;
            knockVel = iceVel = Vector3.zero;
            hitstopUntil = stunnedUntil = 0f;
            anim.Paused = false;
            if (pose != null) { pose.free = pose.airborne = false; pose.weight = 0f; pose.propAt = null; }
            anim.Play(anim.Has("KnockDown") ? "KnockDown" : moves.dying.clip, false, 1.9f);
        }

        private void CarTick()
        {
            const float fly = 0.55f, rest = 1f, off = 0.4f;
            float t = Time.time - carAt;
            Vector3 roof = onCar.transform.position; roof.y = 0f;
            anim.Paused = false;
            if (t < fly)
            {
                float k = t / fly;
                transform.position = Vector3.Lerp(carFrom, roof, k);
                if (body != null) body.localPosition = Vector3.up * (Mathf.Lerp(0f, onCar.top, k) + 4f * 1.1f * k * (1f - k));
                return;
            }
            if (!carLanded)
            {
                carLanded = true;
                onCar.Smash(roof - carFrom);
                Health = Mathf.Max(0f, Health - carDamage);
                if (IsKO) DropWeapon();
                Smashed?.Invoke(this, onCar, roof + Vector3.up * onCar.top);
            }
            if (t < fly + rest || IsKO)
            {
                transform.position = roof;
                if (body != null) body.localPosition = Vector3.up * onCar.top;
                return;
            }
            // Roll off the car, back into the fight.
            float back = (t - fly - rest) / off;
            Vector3 edge = ClampToArena(roof * 0.75f);
            transform.position = Vector3.Lerp(roof, edge, back);
            if (body != null) body.localPosition = Vector3.up * onCar.top * (1f - back * back);
            if (back < 1f) return;
            onCar = null;
            transform.position = edge;
            if (body != null) body.localPosition = Vector3.zero;
            Begin(moves.getUp, aim: false);
        }

        // ----- Cliffs and ice -----

        private Vector3 ClampToArena(Vector3 p) => outside && RaisedRing ? ClampOutside(p) :
            new Vector3(Mathf.Clamp(p.x, -arenaHalfWidth, arenaHalfWidth), 0f, Mathf.Clamp(p.z, -arenaHalfWidth, arenaHalfWidth));

        /// Walking on ice builds up and dies down slowly. Returns the move for this frame.
        private void IceSlide()
        {
            if (!slippery) return;
            if (iceVel.sqrMagnitude > 0.0004f) Slide(iceVel * Dt);
            iceVel *= Mathf.Exp(-0.9f * Dt);
        }

        /// True if a hard hit has just carried this fighter over the edge of the cliff.
        private bool GoesOver(Vector3 p)
        {
            if (!ledge || falling || knockVel.magnitude < 1.9f * (opponent != null ? opponent.impact : 1f)) return false;
            if (Mathf.Abs(p.x) <= arenaHalfWidth + 0.1f && Mathf.Abs(p.z) <= arenaHalfWidth + 0.1f) return false;
            falling = true;
            fallVel = knockVel.normalized * 3.2f + Vector3.up * 1.5f;
            Health = 0f;
            Current = null;
            IsBlocking = charging = false;
            hitstopUntil = 0f;
            anim.Paused = false;
            if (stars != null) Destroy(stars);
            if (pose != null) { pose.free = true; pose.weight = 0f; }
            anim.Play(anim.Has("KnockDown") ? "KnockDown" : moves.dying.clip, false, 0.7f);
            FellOff?.Invoke(this);
            return true;
        }
    }
}
