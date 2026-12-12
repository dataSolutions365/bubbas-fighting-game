using System;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Grappling (O). Grab the other fighter, then:
    ///   O               shoulder throw
    ///   direction + O   swing them around and fling them that way (into dumpsters, cars, off the cliff)
    ///   J or K          takedown and ground punches
    ///   U               choke slam (big fighters only)
    /// A grab goes through a block. Hitting the grabber first stops it, and
    /// mashing buttons while held breaks free.
    public partial class GorillaFighter
    {
        private enum Grab { None, Reach, Hold, Throw, Fling, Takedown, Rise, Choke }

        [Header("Grapple (damage before strength is counted)")]
        public float throwDamage = 9f;
        public float flingDamage = 7f;
        public float groundPunchDamage = 1.8f;
        public float chokeSlamDamage = 10f;
        [Tooltip("Button presses needed to break free.")]
        public int pressesToEscape = 4;

        /// who did it, what to show on screen (or null), where, and whether it was a body hitting the floor
        public event Action<GorillaFighter, string, Vector3, bool> Grappled;
        public bool IsHolding => grab == Grab.Hold;
        /// Holding someone up in the air (the camera steps back for this).
        public bool IsLifting => grab == Grab.Choke;
        public bool IsGrappling => grab > Grab.Reach;
        /// Grabbed, and can still break free.
        public bool CanEscape => heldBy != null && heldBy.grab == Grab.Hold;
        public bool CanChokeSlam => opponent != null && height >= opponent.height;

        private const float HoldSeconds = 0.6f;
        private static readonly GorillaMove GrabMove = new GorillaMove("Grab", 1f);
        private Grab grab;
        private Grab nextGrab;
        private float grabAt;
        private int grabStep, presses;
        private Vector3 grabFrom, grabDir, flingDir;
        private float grabSafeUntil;
        // Being flung through the air.
        private bool flung, landed;
        private float flungAt, flungDamage;
        private Vector3 flungVel;

        /// Can't act: held, falling, on a car or flying through the air.
        private bool Helpless => heldBy != null || falling || onCar != null || flung;
        private bool CanBeGrabbed => !IsKO && !IsDown && !IsAirborne && !Helpless && Seizable && !IsGrappling && Time.time >= grabSafeUntil;
        /// Nobody can grab or catch you in a special while you are doing one, or for a moment after it ends.
        private bool Seizable => !InSpecial && !Untouchable && Time.time >= specialSafeUntil;
        private float specialSafeUntil;
        private bool wasInSpecial;
        private const float SpecialCover = 0.6f;

        private void TrackSpecialCover()
        {
            bool now = InSpecial;
            if (wasInSpecial && !now && !IsKO) specialSafeUntil = Time.time + SpecialCover;
            wasInSpecial = now;
        }

        // The real motion-captured path of both people in the throw, every 3 frames:
        // metres to the right, height of the hips, metres forward (for someone 1.8 m tall).
        private static readonly float[] ThrowerPath = { 0f, 0.69f, 0f, 0.04f, 0.61f, 0.18f, 0.07f, 0.59f, 0.27f, 0.08f, 0.60f, 0.33f, 0.08f, 0.63f, 0.34f, 0.08f, 0.67f, 0.31f, 0.08f, 0.70f, 0.26f, 0.07f, 0.77f, 0.22f, 0.05f, 0.86f, 0.22f, 0.04f, 0.90f, 0.24f, 0.05f, 0.90f, 0.28f, 0.07f, 0.86f, 0.34f, 0.08f, 0.81f, 0.42f, 0.13f, 0.81f, 0.50f, 0.18f, 0.73f, 0.56f, 0.18f, 0.67f, 0.59f, 0.17f, 0.64f, 0.59f, 0.15f, 0.66f, 0.58f, 0.11f, 0.70f, 0.57f, 0.03f, 0.76f, 0.52f, -0.10f, 0.84f, 0.42f };
        private static readonly float[] ThrownPath = { -0.20f, 0.91f, 0.81f, -0.21f, 0.85f, 0.90f, -0.26f, 0.81f, 0.94f, -0.30f, 0.75f, 0.93f, -0.31f, 0.71f, 0.88f, -0.31f, 0.77f, 0.79f, -0.33f, 0.92f, 0.65f, -0.37f, 1.08f, 0.48f, -0.44f, 1.26f, 0.29f, -0.54f, 1.37f, 0.09f, -0.62f, 1.35f, -0.12f, -0.68f, 1.23f, -0.28f, -0.74f, 1.02f, -0.42f, -0.81f, 0.74f, -0.55f, -0.83f, 0.35f, -0.69f, -0.79f, 0.11f, -0.76f, -0.79f, 0.15f, -0.78f, -0.79f, 0.11f, -0.76f, -0.80f, 0.11f, -0.75f, -0.81f, 0.11f, -0.75f, -0.81f, 0.11f, -0.74f };
        // Metres forward during the takedown, every 9 frames.
        private static readonly float[] TakedownPath = { 0f, 0.60f, 0.94f, 1.50f, 2.10f, 2.43f, 2.56f, 2.59f };

        private static Vector3 PathAt(float[] path, float step)
        {
            int last = path.Length / 3 - 1, i = Mathf.Clamp((int)step, 0, last), j = Mathf.Min(i + 1, last);
            float k = Mathf.Clamp01(step - i);
            return new Vector3(Mathf.Lerp(path[i * 3], path[j * 3], k), Mathf.Lerp(path[i * 3 + 1], path[j * 3 + 1], k), Mathf.Lerp(path[i * 3 + 2], path[j * 3 + 2], k));
        }

        private void StartGrab()
        {
            // The dino has no arms to grab with: his grab is the Jaw Clamp (bite, hold on, spin, fling).
            if (!anim.Has(GrabMove.clip))
            {
                var bite = moves.power;
                if (bite != null && IsClampMove(bite) && Time.time >= ReadyAt(bite)) Begin(bite);
                return;
            }
            Begin(GrabMove);
            if (Current != GrabMove) return; // this model has no grapple moves
            if (HammerDrawn) SetHammer(true, false);
            anim.Play("Grab", false, 1.5f);
            grab = Grab.Reach;
            grabAt = Time.time;
            presses = grabStep = 0;
        }

        private void ResetGrapple()
        {
            grab = Grab.None;
            flung = pounding = false;
            grabSafeUntil = specialSafeUntil = 0f;
            wasInSpecial = false;
            anim.blendTime = anim.DefaultBlend;
        }

        private void NextGrab(Grab g, string clip, float speed)
        {
            grab = g;
            grabAt = Time.time;
            grabStep = 0;
            anim.Play(clip, false, speed);
        }

        /// Settles flat on the back, feet toward where the body faces.
        private void LieOnBack(float blend)
        {
            anim.blendTime = blend;
            anim.Play("ThrowV", false, 0.01f);
            anim.Skip(0.99f, keepBlend: true);
        }

        private void EndGrab()
        {
            grab = Grab.None;
            pounding = false;
            Current = null;
            lastMoveEnd = Time.time;
            if (pose != null) { pose.grip = pose.weight = 0f; pose.airborne = false; }
            if (body != null) body.localPosition = Vector3.zero;
            PlayIdle();
        }

        /// Takes health and tells the arena to show and play the hit.
        private void GrabHurt(GorillaFighter victim, float amount, string text, Vector3 at, bool slam)
        {
            float dealt = amount * Strength * power * victim.damageTakenMul;
            victim.Health = Mathf.Max(0f, victim.Health - dealt);
            AddSpecial(amount * moves.specialPerDamageDealt);
            victim.AddSpecial(dealt * moves.specialPerDamageTaken);
            Grappled?.Invoke(this, text, at, slam);
            if (!slam) return;
            Hitstop(0.08f);
            if (victim.IsKO) victim.DropWeapon();
        }

        /// Lets go of a fighter that is lying on its back.
        private void LeaveLying(GorillaFighter v)
        {
            v.heldBy = null;
            v.grabSafeUntil = Time.time + 2f;
            v.anim.blendTime = v.anim.DefaultBlend;
            if (v.pose != null) { v.pose.free = v.pose.airborne = false; }
            if (v.body != null) v.body.localPosition = Vector3.zero;
            if (!v.IsKO) v.Begin(v.moves.getUp, aim: false);
        }

        /// Runs grabbing and being flung. Returns true when that's all the fighter does this frame.
        private bool GrappleTick(GorillaCommand cmd)
        {
            if (CanEscape && (cmd.AnyAttack || cmd.grab)) heldBy.presses++;
            if (flung) { FlungTick(); return true; }
            if (grab == Grab.None) return false;
            if (opponent == null || IsKO || (grab > Grab.Reach && grab != Grab.Rise && grab != Grab.Fling && opponent.heldBy != this))
            {
                bool ko = IsKO;
                if (opponent != null && opponent.heldBy == this) opponent.LetGo();
                EndGrab();
                if (ko) Collapse();
                return true;
            }
            anim.Paused = InHitstop;
            if (InHitstop) { grabAt += Dt; return true; }
            float t = Time.time - grabAt;
            switch (grab)
            {
                case Grab.Reach: Reaching(t); break;
                case Grab.Hold: Holding(t, cmd); break;
                case Grab.Throw: Throwing(t); break;
                case Grab.Fling: Flinging(t); break;
                case Grab.Takedown: TakingDown(t); break;
                case Grab.Choke: Choking(t); break;
                case Grab.Rise:
                    if (body != null) body.localPosition = Vector3.MoveTowards(body.localPosition, Vector3.zero, 1.2f * Dt);
                    transform.position = ClampToArena(transform.position - grabDir * 1.7f * Dt);
                    if (t < 0.85f) break;
                    EndGrab();
                    break;
            }
            return true;
        }

        private void Reaching(float t)
        {
            TurnToward(FaceDir);
            if (grabStep == 0 && t < 0.26f) Slide(Forward * Mathf.Min(3.2f * Dt, Mathf.Max(0f, Distance - Gap)));
            if (t >= 0.12f && t < 0.38f && Distance <= Gap + 0.45f && opponent.CanBeGrabbed && Vector3.Dot(Forward, ToOpponent) > 0.5f)
            {
                opponent.DropWeapon();
                opponent.grab = Grab.None;
                opponent.GetHeld(this, lifted: false);
                opponent.anim.Paused = false;
                opponent.anim.Play(opponent.anim.Has("Dizzy") ? "Dizzy" : "Idle", true, 2.2f);
                if (opponent.body != null) opponent.body.rotation = Quaternion.LookRotation(-ToOpponent);
                grab = Grab.Hold;
                grabAt = Time.time;
                nextGrab = Grab.None;
                flingDir = Vector3.zero;
                presses = 0;
                Grappled?.Invoke(this, null, GripPoint(), false);
                return;
            }
            if (t > 0.6f) EndGrab(); // missed
        }

        /// The other fighter's collar, as high as these arms can comfortably reach.
        private Vector3 GripPoint()
        {
            var chest = opponent.Bone("Spine2");
            Vector3 p = chest != null ? chest.position : opponent.transform.position + Vector3.up * opponent.height * 0.6f;
            p.y = Mathf.Min(p.y, transform.position.y + height * 0.85f);
            return p - ToOpponent * opponent.Radius * 0.5f;
        }

        private void Holding(float t, GorillaCommand cmd)
        {
            var v = opponent;
            if (pose != null) { pose.grip = Mathf.Clamp01(t / 0.12f); pose.gripAt = GripPoint(); }
            // The struggle: both get tugged back and forth.
            if (body != null && v.body != null)
            {
                float tug = Mathf.Sin(t * 13f) * 5f;
                body.rotation = Quaternion.LookRotation(ToOpponent) * Quaternion.Euler(0f, tug, 0f);
                v.body.rotation = Quaternion.LookRotation(-ToOpponent) * Quaternion.Euler(0f, -tug * 1.6f, 0f);
            }
            if (presses >= pressesToEscape)
            {
                // Broke free: both stumble apart.
                Vector3 away = ToOpponent;
                v.LetGo();
                EndGrab();
                v.grabSafeUntil = Time.time + 1.2f;
                v.PlayIdle();
                v.Knockback(away, 3.5f);
                Knockback(-away, 3.5f);
                Begin(new GorillaMove("HitStomach", moves.flinchSpeed) { endAt = 0.6f }, aim: false);
                Grappled?.Invoke(v, "BROKE FREE!", transform.position + Vector3.up * height * 0.6f, false);
                return;
            }
            if (nextGrab == Grab.None && t > 0.05f)
            {
                if (cmd.heavy) nextGrab = CanChokeSlam ? Grab.Choke : Grab.Throw;
                else if (cmd.swing || cmd.kick) nextGrab = Grab.Takedown;
                else if (cmd.grab)
                {
                    Vector3 d = cmd.worldMove; d.y = 0f;
                    if (flat) d = Mathf.Abs(d.x) > 0.3f ? Vector3.right * Mathf.Sign(d.x) : Vector3.zero;
                    flingDir = d.normalized;
                    nextGrab = d.magnitude > 0.3f ? Grab.Fling : Grab.Throw;
                }
            }
            if (t < HoldSeconds || (nextGrab == Grab.None && t < HoldSeconds * 2f)) return;

            grabFrom = transform.position;
            grabDir = ToOpponent;
            if (body != null) body.rotation = Quaternion.LookRotation(grabDir);
            switch (nextGrab)
            {
                case Grab.Fling:
                    NextGrab(Grab.Fling, "Fling", 1f);
                    break;
                case Grab.Takedown:
                    NextGrab(Grab.Takedown, "GroundPunch", 1.15f);
                    break;
                case Grab.Choke:
                    NextGrab(Grab.Choke, "ChokeLift", 1.2f);
                    break;
                default:
                    NextGrab(Grab.Throw, "ThrowA", 1.1f);
                    v.anim.Play("ThrowV", false, 1.1f);
                    break;
            }
        }

        /// Size of the paired moves: halfway between the two fighters.
        private float PairSize => (height + opponent.height) * 0.5f / 1.8f;

        /// Puts both fighters where the move needs them, shifted if that would leave the arena.
        private void PlacePair(Vector3 me, Vector3 them)
        {
            Vector3 shift = ClampToArena(them) - them;
            shift += ClampToArena(me + shift) - (me + shift);
            shift.y = 0f;
            transform.position = me + shift;
            opponent.transform.position = them + shift;
        }

        private Vector3 InPair(Vector3 p, float size) =>
            grabFrom + (Vector3.Cross(Vector3.up, grabDir) * p.x + grabDir * p.z) * size;

        // ----- Shoulder throw -----

        private void Throwing(float t)
        {
            var v = opponent;
            float frame = t * 30f * 1.1f, size = PairSize;
            Vector3 a = PathAt(ThrowerPath, frame / 3f), b = PathAt(ThrownPath, frame / 3f);
            // The motion was recorded with people of the same size: start from where these two really stand.
            float ease = 1f - Mathf.SmoothStep(0f, 1f, frame / 14f);
            Vector3 start = grabFrom + grabDir * Gap;
            Vector3 them = InPair(b, size);
            them = Vector3.Lerp(them, start, ease);
            PlacePair(InPair(a, size), them);
            float turn = Mathf.SmoothStep(0f, 1f, frame / 62f);
            if (body != null) body.rotation = Quaternion.LookRotation(grabDir) * Quaternion.Euler(0f, -170f * turn, 0f);
            if (v.body != null)
            {
                v.body.rotation = Quaternion.LookRotation(grabDir) * Quaternion.Euler(0f, -180f + 35f * turn, 0f);
                // Over the thrower's back, not through it.
                float over = Mathf.SmoothStep(0f, 1f, (frame - 10f) / 12f) * (1f - Mathf.SmoothStep(0f, 1f, (frame - 34f) / 9f));
                v.body.localPosition = Vector3.up * Mathf.Max(0f, b.y * (Mathf.Max(height / 1.8f, size) - v.height / 1.8f) + 0.12f * size) * over;
            }
            if (v.pose != null) v.pose.airborne = frame > 14f && frame < 43f;
            if (pose != null)
            {
                // Holding on to the arm all the way over.
                var arm = v.Bone("RightForeArm");
                pose.grip = frame < 36f ? 1f : Mathf.Clamp01(1f - (frame - 36f) / 5f);
                if (arm != null) pose.gripAt = frame < 12f ? Vector3.Lerp(GripPoint(), arm.position, frame / 12f) : arm.position;
            }
            if (grabStep == 0 && frame >= 43f)
            {
                grabStep = 1;
                GrabHurt(v, throwDamage, "SHOULDER THROW!", v.transform.position, true);
            }
            if (frame < 61f) return;
            LeaveLying(v);
            EndGrab();
            Knockback(-ToOpponent, 3f); // a step back to give them room
        }

        // ----- Swing them around and let go -----

        private void Flinging(float t)
        {
            var v = opponent;
            const float letGo = 0.87f;
            float k = Mathf.Clamp01(t / letGo);
            if (grabStep == 0)
            {
                // One turn, ending in the chosen direction.
                float from = Mathf.Atan2(grabDir.x, grabDir.z) * Mathf.Rad2Deg, to = Mathf.Atan2(flingDir.x, flingDir.z) * Mathf.Rad2Deg;
                float turn = Mathf.Repeat(to - from, 360f);
                if (turn < 120f) turn += 360f;
                float yaw = from + turn * k * k * (3f - 2f * k);
                Vector3 d = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                if (body != null) body.rotation = Quaternion.LookRotation(d);
                PlacePair(grabFrom, grabFrom + d * Gap);
                // They get pulled off balance and turned to face the way they will fly.
                if (v.body != null) v.body.rotation = Quaternion.LookRotation(d) * Quaternion.Euler(0f, 180f + 180f * Mathf.SmoothStep(0f, 1f, (k - 0.2f) / 0.7f), 0f);
                if (k > 0.35f && v.anim.CurrentClip != "Thrown") v.anim.Play("Thrown", false, 0.9f);
                if (pose != null) { pose.grip = 1f; pose.gripAt = GripPoint(); }
                if (k < 1f) return;
                grabStep = 1;
                if (pose != null) pose.grip = 0f;
                v.Fly(flingDir, flingDamage * Strength * power);
                Grappled?.Invoke(this, "THROWN!", v.transform.position + Vector3.up, false);
            }
            if (t > letGo + 0.4f) EndGrab();
        }

        private void Fly(Vector3 dir, float damage)
        {
            heldBy = null;
            flung = true;
            landed = false;
            flungAt = Time.time;
            flungDamage = damage;
            flungVel = dir * 5f;
            flingDirNow = dir;
            anim.Speed = 1f;
            if (body != null) { body.localPosition = Vector3.zero; body.rotation = Quaternion.LookRotation(dir); }
            if (pose != null) { pose.free = false; pose.airborne = true; }
        }

        private void FlungTick()
        {
            anim.Paused = InHitstop;
            if (InHitstop) { flungAt += Dt; return; }
            const float air = 0.82f, down = 1.3f;
            float t = Time.time - flungAt;
            bool hitSomething = false;
            if (!IsKO || !landed)
            {
                knockVel = flungVel;
                bool wasOut = IsKO;
                Slide(flungVel * Dt, true);
                if (falling || onCar != null || (IsKO && !wasOut))
                {
                    flung = false;
                    if (pose != null) pose.airborne = false;
                    return;
                }
                hitSomething = Vector3.Dot(knockVel, flungVel) < 0f; // bounced off a dumpster
                if (hitSomething) flungVel = knockVel;
                knockVel = Vector3.zero;
            }
            if (body != null)
            {
                // The clip turns the body as it rolls onto its back.
                float turn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(anim.Progress));
                Vector3 d = hitSomething || landed ? Vector3.zero : flungVel;
                if (d.sqrMagnitude > 1f && Vector3.Dot(d, flingDirNow) >= 0f) flingDirNow = d.normalized;
                body.rotation = Quaternion.LookRotation(flingDirNow) * Quaternion.Euler(0f, -122f * turn, 0f);
            }
            if (!landed && t >= air)
            {
                landed = true;
                if (pose != null) pose.airborne = false;
                opponent.GrabLanded(this, flungDamage);
            }
            if (landed) flungVel *= Mathf.Exp(-9f * Dt);
            if (t < down) return;
            flung = false;
            grabSafeUntil = Time.time + 2f;
            if (!IsKO) Begin(moves.getUp, aim: false);
        }
        private Vector3 flingDirNow;

        private void GrabLanded(GorillaFighter v, float damage)
        {
            v.Health = Mathf.Max(0f, v.Health - damage * v.damageTakenMul);
            AddSpecial(damage / Mathf.Max(0.1f, power) * moves.specialPerDamageDealt);
            Grappled?.Invoke(this, null, v.transform.position, true);
        }

        // ----- Takedown and ground punches -----

        private static readonly int[] PunchFrames = { 68, 75, 86, 94, 104 };

        private void TakingDown(float t)
        {
            var v = opponent;
            float frame = t * 30f * 1.15f, size = height / 1.8f;
            int i = Mathf.Min((int)(frame / 9f), TakedownPath.Length - 1), j = Mathf.Min(i + 1, TakedownPath.Length - 1);
            float path = Mathf.Lerp(TakedownPath[i], TakedownPath[j], Mathf.Clamp01(frame / 9f - i)) * 0.7f * size;
            // Drive them backward, then climb on top.
            Vector3 me = grabFrom + grabDir * path;
            float apart = Mathf.Lerp(Gap, 0.12f * size, Mathf.SmoothStep(0f, 1f, (frame - 18f) / 40f));
            PlacePair(PoundEase(me, frame), me + grabDir * apart);
            if (body != null)
            {
                body.rotation = Quaternion.LookRotation(grabDir);
                // A small fighter sits on top of a big one, not inside it.
                body.localPosition = Vector3.up * Mathf.Max(0f, v.height - height) * 0.8f * Mathf.SmoothStep(0f, 1f, (frame - 30f) / 25f);
            }
            if (v.body != null) v.body.rotation = Quaternion.LookRotation(-grabDir);
            if (grabStep == 0 && frame >= 5f)
            {
                grabStep = 1;
                v.anim.Play("KnockDown", false, 1.7f);
            }
            if (grabStep == 1 && frame >= 22f && v.anim.CurrentClip == "KnockDown") v.LieOnBack(0.3f);
            if (grabStep == 1 && frame >= 32f)
            {
                grabStep = 2;
                GrabHurt(v, 2f, "TAKEDOWN!", v.transform.position, true);
            }
            if (pose != null)
            {
                pose.weight = 0f;
                pose.grip = Mathf.Clamp01(1f - frame / 8f);
                pose.gripAt = GripPoint();
                var head = v.Bone("Head");
                for (int n = 0; n < PunchFrames.Length && head != null; n++)
                {
                    float near = 1f - Mathf.Abs(frame - PunchFrames[n]) / 3.5f;
                    if (near <= 0f) continue;
                    string side = n % 2 == 0 ? "Right" : "Left";
                    pose.upper = Bone(side + "Arm"); pose.lower = Bone(side + "ForeArm"); pose.tip = Bone(side + "Hand");
                    pose.target = head.position + Vector3.up * 0.16f * v.scale;
                    pose.weight = Mathf.SmoothStep(0f, 1f, near);
                }
            }
            int punch = grabStep - 2;
            if (punch >= 0 && punch < PunchFrames.Length && frame >= PunchFrames[punch])
            {
                grabStep++;
                var head = v.Bone("Head");
                GrabHurt(v, groundPunchDamage, null, head != null ? head.position : v.transform.position, false);
                Hitstop(0.05f);
                if (v.IsKO) frame = 999f;
            }
            if (frame < 110f) return;
            if (pose != null) pose.weight = 0f;
            // Step back off them before they get up.
            LeaveLying(v);
            pounding = false;
            NextGrab(Grab.Rise, "GroundRise", 1.6f);
        }

        // ----- Choke slam -----

        private void Choking(float t)
        {
            var v = opponent;
            float frame = t * 30f * 1.2f;
            const float seize = 12f, slam = 79f, floor = 86f;
            var hand = Bone("RightHand");
            var neck = v.Bone("Neck") != null ? v.Bone("Neck") : v.Bone("Head");
            if (body != null) body.rotation = Quaternion.LookRotation(grabDir);
            Vector3 spot = ClampToArena(grabFrom + grabDir * (Gap + 0.25f));
            if (grabStep == 0)
            {
                if (pose != null && neck != null)
                {
                    // One hand closes around the neck.
                    pose.grip = 0f;
                    pose.upper = Bone("RightArm"); pose.lower = Bone("RightForeArm"); pose.tip = hand;
                    pose.target = neck.position - grabDir * 0.1f * scale;
                    pose.weight = 1f;
                }
                if (frame < seize) return;
                grabStep = 1;
                if (pose != null) pose.weight = 0f;
                if (v.pose != null) v.pose.free = true;
                chokeFrom = v.body != null ? v.body.position : v.transform.position;
            }
            if (grabStep == 1 && hand != null && neck != null && v.body != null)
            {
                // Hanging by the neck, kicking, then driven down into the ground.
                float fall = Mathf.Clamp01((frame - slam) / (floor - slam));
                float sway = Mathf.Sin(t * 11f) * 6f * (1f - fall);
                v.body.rotation = Quaternion.LookRotation(-grabDir) * Quaternion.Euler(sway * 0.5f - 85f * fall * fall, 0f, sway);
                Vector3 grip = hand.position + grabDir * 0.1f * scale;
                Vector3 held = v.body.position + grip - neck.position;
                held = Vector3.Lerp(chokeFrom, held, Mathf.SmoothStep(0f, 1f, (frame - seize) / 10f));
                v.body.position = Vector3.Lerp(held, spot + Vector3.up * 0.2f * v.scale, fall * fall);
                if (fall < 1f) return;
                grabStep = 2;
                v.transform.position = spot;
                v.body.localPosition = Vector3.zero;
                v.body.rotation = Quaternion.LookRotation(-grabDir);
                if (v.pose != null) v.pose.free = false;
                v.LieOnBack(0f);
                GrabHurt(v, chokeSlamDamage, "CHOKE SLAM!", spot, true);
            }
            if (frame < 102f) return;
            LeaveLying(v);
            EndGrab();
            Knockback(-ToOpponent, 2f);
        }
        private Vector3 chokeFrom;
    }
}
