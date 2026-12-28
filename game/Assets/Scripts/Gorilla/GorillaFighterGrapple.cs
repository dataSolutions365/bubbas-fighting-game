using System;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Grappling (O). Grab the other fighter, then:
    ///   O               shoulder throw (a fighter a fifth taller or more lifts them overhead and slams them)
    ///   direction + O   swing them around and fling them that way (into dumpsters, cars, off the cliff)
    ///   J or K          takedown and ground punches
    ///   U               choke slam (big fighters only); a small fighter jumps on a big one, rides them to the floor and pounds the face
    /// A grab goes through a block. Hitting the grabber first stops it, and
    /// mashing buttons while held breaks free.
    public partial class GorillaFighter
    {
        private enum Grab { None, Reach, Hold, Throw, Fling, Takedown, Rise, Choke, Climb, Slam, Paired }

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
        public bool IsLifting => grab == Grab.Choke || grab == Grab.Slam;
        public bool IsGrappling => grab > Grab.Reach;
        /// Grabbed, and can still break free. (Not with someone on the dino's back: like being mounted, he can't
        /// shake them off; they hit until they're done, then hop down.)
        public bool CanEscape => heldBy != null && (heldBy.grab == Grab.Hold || (heldBy.grab == Grab.Climb && heldBy.climbFront));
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
        private bool Helpless => heldBy != null || falling || onCar != null || flung || InRingMove;
        private bool CanBeGrabbed => !IsKO && !IsDown && !IsAirborne && !Helpless && Seizable && !IsGrappling && GorillaClock.time >= grabSafeUntil;
        /// Nobody can grab or catch you in a special while you are doing one, or for a moment after it ends.
        private bool Seizable => !InSpecial && !Untouchable && GorillaClock.time >= specialSafeUntil;
        private float specialSafeUntil;
        private bool wasInSpecial;
        private const float SpecialCover = 0.6f;

        private void TrackSpecialCover()
        {
            bool now = InSpecial;
            if (wasInSpecial && !now && !IsKO) specialSafeUntil = GorillaClock.time + SpecialCover;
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
                if (bite != null && IsClampMove(bite) && GorillaClock.time >= ReadyAt(bite)) Begin(bite);
                return;
            }
            Begin(GrabMove);
            if (Current != GrabMove) return; // this model has no grapple moves
            if (HammerDrawn) SetHammer(true, false);
            anim.Play("Grab", false, 1.5f);
            grab = Grab.Reach;
            grabAt = GorillaClock.time;
            presses = grabStep = 0;
        }

        private void ResetGrapple()
        {
            grab = Grab.None;
            flung = pounding = false;
            ClearHands();
            grabSafeUntil = specialSafeUntil = 0f;
            wasInSpecial = false;
            anim.blendTime = anim.DefaultBlend;
        }

        private void NextGrab(Grab g, string clip, float speed)
        {
            grab = g;
            grabAt = GorillaClock.time;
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
            EndPaired();
            grab = Grab.None;
            pounding = false;
            Current = null;
            lastMoveEnd = GorillaClock.time;
            if (pose != null) { pose.grip = pose.weight = 0f; pose.airborne = false; }
            ClearHands();
            if (opponent != null && opponent.pose != null && opponent.pose.holding == pose) opponent.ClearHands();
            if (body != null) body.localPosition = Vector3.zero;
            PlayIdle();
        }

        /// Takes health and tells the arena to show and play the hit.
        private void GrabHurt(GorillaFighter victim, float amount, string text, Vector3 at, bool slam, bool freeze = true)
        {
            float dealt = amount * Strength * power * victim.damageTakenMul;
            victim.Health = Mathf.Max(0f, victim.Health - dealt);
            GainForHit(victim, dealt);
            victim.GainForHurt(dealt);
            Grappled?.Invoke(this, text, at, slam);
            if (!slam) return;
            if (freeze) Hitstop(0.08f);
            if (victim.IsKO) victim.DropWeapon();
        }

        /// Lets go of a fighter that is lying on its back.
        private Vector3 riseDir; // which way the takedown's attacker steps off them (zero = straight back)

        private void LeaveLying(GorillaFighter v, bool sitUp = false)
        {
            v.heldBy = null;
            v.ClearHands();
            v.grabSafeUntil = GorillaClock.time + 2f;
            v.anim.blendTime = v.anim.DefaultBlend;
            if (v.pose != null) { v.pose.free = v.pose.airborne = false; }
            if (v.body != null) v.body.localPosition = Vector3.zero;
            if (v.IsKO) return;
            v.Begin(v.moves.getUp, aim: false);
            // (still their get-up move, so it counts as down; only the clip differs)
            if (sitUp && v.anim.Has("GroundRise")) v.anim.Play("GroundRise", false, 1.1f, true, 0.4f); // eased in from lying (a quick blend snapped them half up in 2 frames)
        }

        /// Runs grabbing and being flung. Returns true when that's all the fighter does this frame.
        private bool GrappleTick(GorillaCommand cmd)
        {
            if (CanEscape && (cmd.AnyAttack || cmd.grab)) heldBy.presses++;
            if (flung) { FlungTick(); return true; }
            StoopTick();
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
            if (grab == Grab.Paired && opponent != null) opponent.anim.Paused = InHitstop; // both halves stay in step
            if (InHitstop) { grabAt += Dt; return true; }
            float t = GorillaClock.time - grabAt;
            switch (grab)
            {
                case Grab.Reach: Reaching(t); break;
                case Grab.Hold: Holding(t, cmd); break;
                case Grab.Throw: Throwing(t); break;
                case Grab.Fling: Flinging(t); break;
                case Grab.Takedown: TakingDown(t); break;
                case Grab.Choke: Choking(t); break;
                case Grab.Climb: Climbing(t); break;
                case Grab.Slam: Slamming(t); break;
                case Grab.Paired: PairedTick(t); break;
                case Grab.Rise:
                    if (body != null) body.localPosition = Vector3.MoveTowards(body.localPosition, Vector3.zero, 1.2f * Dt);
                    transform.position = ClampToArena(transform.position + (riseDir.sqrMagnitude > 1e-4f ? riseDir : -grabDir) * 1.7f * Dt);
                    if (t < 0.85f) break;
                    EndGrab();
                    break;
            }
            return true;
        }

        private void Reaching(float t)
        {
            TurnToward(FaceDir);
            // The hands go out to where they'll take hold (down to a small fighter, level, or round a big one's
            // middle) as the reach plays, so the grab follows the other fighter's size.
            if (opponent.pose != null && pose != null && Distance <= Gap + 0.9f && opponent.CanBeGrabbed)
            {
                if (pose.holding != opponent.pose) { SetGripSpots(); pose.leftFrom = pose.rightFrom = default; }
                reachHold = 0.9f * Mathf.SmoothStep(0f, 1f, t / 0.1f); // on the way from the first frames: never out over their head
                pose.holdLeft = pose.holdRight = reachHold;
            }
            if (grabStep == 0 && t < 0.26f) Slide(Forward * Mathf.Min(3.2f * Dt, Mathf.Max(0f, Distance - Gap)));
            if (t >= 0.12f && t < 0.38f && Distance <= Gap + 0.45f && opponent.CanBeGrabbed && Vector3.Dot(Forward, ToOpponent) > 0.5f)
            {
                opponent.DropWeapon();
                opponent.grab = Grab.None;
                float held = reachHold;
                opponent.GetHeld(this, lifted: false);
                opponent.anim.Paused = false;
                opponent.anim.Play(opponent.anim.Has("Dizzy") ? "Dizzy" : "Idle", true, 2.2f);
                if (opponent.body != null) opponent.body.rotation = Quaternion.LookRotation(-ToOpponent);
                LockUp();
                reachHold = held;
                if (pose != null) pose.holdLeft = pose.holdRight = held; // (this frame too: no flash of the bare clip's arms)
                grab = Grab.Hold;
                grabAt = GorillaClock.time;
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
            // Both hands on (each on its own spot), and the two step in chest to chest.
            if (pose != null) pose.holdLeft = pose.holdRight = Mathf.Lerp(reachHold, 1f, Mathf.SmoothStep(0f, 1f, t / 0.14f));
            // (not the dino: his long arms reaching for my shoulders went straight through my head and chest)
            if (v.pose != null) v.pose.holdLeft = v.pose.holdRight = v.fighterId == "dino" ? 0f : 0.9f * Mathf.SmoothStep(0f, 1f, (t - 0.04f) / 0.2f);
            CloseIn(clinch, 2.4f);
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
                v.grabSafeUntil = GorillaClock.time + 1.2f;
                v.PlayIdle();
                v.Knockback(away, 3.5f);
                Knockback(-away, 3.5f);
                Begin(new GorillaMove("HitStomach", moves.flinchSpeed) { endAt = 0.6f }, aim: false);
                Grappled?.Invoke(v, "BROKE FREE!", transform.position + Vector3.up * height * 0.6f, false);
                return;
            }
            if (nextGrab == Grab.None && t > 0.05f)
            {
                climbAsked = cmd.heavy;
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
            if (IsQueen)
            {
                QueenFrostbite(v, t);
                // Frostbite Throw: she always spins them and flings them away across the ice.
                if (nextGrab == Grab.Throw) { flingDir = flat ? Vector3.right * Mathf.Sign(ToOpponent.x == 0f ? 1f : ToOpponent.x) : ToOpponent; nextGrab = Grab.Fling; }
            }
            if (t < HoldSeconds || (nextGrab == Grab.None && t < HoldSeconds * 2f)) return;

            grabFrom = transform.position;
            grabDir = ToOpponent;
            grabApart = Distance;
            if (body != null) body.rotation = Quaternion.LookRotation(grabDir);
            // Nobody throws or swings round someone a fifth taller or more (warrior or hedgehog on the gorilla, anyone
            // on the dino): they go for the legs instead.
            // U (heavy) jumps up on them instead.
            // Nobody lifts the dino (his tail and bulk), whatever their size.
            if (v.height > height * 1.2f || v.fighterId == "dino") nextGrab = climbAsked ? Grab.Climb : Grab.Takedown;
            // The dino can't be laid on the floor properly (he ended up tipped back stiff like a statue, arms up, with
            // the attacker half inside his legs): on him, any follow-up is the climb onto his back instead.
            if (v.fighterId == "dino" && nextGrab == Grab.Takedown) nextGrab = Grab.Climb;
            // A motion-captured version of the move, when both fighters have it. (Nothing chosen: the throw.)
            var recorded = PickPaired(nextGrab == Grab.None ? Grab.Throw : nextGrab, v);
            if (recorded != null) { StartPaired(recorded); return; }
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
                case Grab.Climb:
                    StartClimb();
                    break;
                default:
                    // Much bigger than them: up over the head and down into the floor.
                    if (height >= v.height * 1.2f) { StartSlam(); break; }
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
            Vector3 start = grabFrom + grabDir * grabApart;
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
                // Holding on to the arm all the way over: one hand on the wrist, one on the upper arm.
                if (grabStep == 0 && !throwGrip) { throwGrip = true; MoveHands(v.Bone("RightForeArm"), v.Bone("RightArm")); }
                pose.swap = Mathf.Clamp01(frame / 12f);
                pose.holdLeft = pose.holdRight = frame < 36f ? 1f : Mathf.Clamp01(1f - (frame - 36f) / 5f);
            }
            // They grab at the thrower's shoulders as they're loaded up, then let go going over.
            if (v.pose != null) v.pose.holdLeft = v.pose.holdRight = 0.9f * Mathf.Clamp01(1f - frame / 10f);
            if (grabStep == 0 && frame >= 43f)
            {
                grabStep = 1;
                GrabHurt(v, throwDamage, "SHOULDER THROW!", v.transform.position, true);
            }
            if (frame < 61f) return;
            throwGrip = false;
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
                PlacePair(grabFrom, grabFrom + d * grabApart);
                // They get pulled off balance and turned to face the way they will fly.
                if (v.body != null) v.body.rotation = Quaternion.LookRotation(d) * Quaternion.Euler(0f, 180f + 180f * Mathf.SmoothStep(0f, 1f, (k - 0.2f) / 0.7f), 0f);
                if (k > 0.35f && v.anim.CurrentClip != "Thrown") v.anim.Play("Thrown", false, 0.9f);
                if (pose != null) pose.holdLeft = pose.holdRight = 1f;
                // They hang on to the shoulders until they're pulled off their feet.
                if (v.pose != null) v.pose.holdLeft = v.pose.holdRight = 0.9f * Mathf.Clamp01(1f - (k - 0.3f) / 0.15f);
                if (k < 1f) return;
                grabStep = 1;
                ClearHands();
                v.Fly(flingDir, flingDamage * Strength * power);
                Grappled?.Invoke(this, "THROWN!", v.transform.position + Vector3.up, false);
            }
            if (t > letGo + 0.4f) EndGrab();
        }

        private void Fly(Vector3 dir, float damage)
        {
            heldBy = null;
            ClearHands();
            flung = true;
            landed = false;
            flungAt = GorillaClock.time;
            flungDamage = damage;
            flungVel = dir * 5f;
            ThrowOutOfRing(dir);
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
            float t = GorillaClock.time - flungAt;
            bool hitSomething = false;
            if (!IsKO || !landed)
            {
                knockVel = flungVel;
                bool wasOut = IsKO;
                Slide(flungVel * Dt, true);
                if (falling || onCar != null || InRingMove || (IsKO && !wasOut))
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
            grabSafeUntil = GorillaClock.time + 2f;
            if (!IsKO) Begin(moves.getUp, aim: false);
        }
        private Vector3 flingDirNow;

        private void GrabLanded(GorillaFighter v, float damage)
        {
            v.Health = Mathf.Max(0f, v.Health - damage * v.damageTakenMul);
            GainForHit(v, damage * v.damageTakenMul);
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
            // A small fighter taking down a big one tips them over backward from the legs (their own knockdown
            // clips are big flying falls), kneels by their hips and hits the body.
            bool tipOver = v.height > height * 1.2f && v.fighterId != "dino";
            // The dino goes down on his side with his own knockdown: there's no climbing on top of all that body and
            // tail (it put the attacker inside him, the dino twisted round them). Kneel beside his belly and hit that.
            bool besideDino = v.fighterId == "dino";
            float apart = Mathf.Lerp(grabApart, tipOver ? grabApart * 0.6f : besideDino ? Mathf.Max(grabApart * 0.85f, Gap * 0.9f) : 0.12f * size,
                Mathf.SmoothStep(0f, 1f, (frame - 18f) / 40f));
            // Once a big fighter is down, the small one crawls up onto their chest to hit the face (kneeling at the
            // hips, the punches landed between their legs).
            // (Their hips on the chest, minus a bit for a small body: the smallest sat past the head.)
            float crawl = tipOver ? (apart + v.height * 0.58f - height * 0.12f) * Mathf.SmoothStep(0f, 1f, (frame - 30f) / 24f) : 0f;
            // Never further than their chest: measured from where their head really lies (takedown v3 still sat the
            // small one on top of the head, punching past it), so the face is just in front of the fists.
            if (tipOver && frame >= 30f)
            {
                var lyingHead = v.Bone("Head");
                if (lyingHead != null) crawl = Mathf.Min(crawl, Vector3.Dot(lyingHead.position - me, grabDir) - v.height * 0.24f);
            }
            // Same size or smaller (no tip-over): they lie with their head a body's length past his knees, out of arm's
            // reach, so the punches landed on the chest (Phantom, takedown v5). Shuffle up until the face is in reach.
            if (!tipOver && !besideDino && frame >= 30f)
            {
                var lyingHead = v.Bone("Head");
                if (lyingHead != null)
                {
                    float need = Vector3.Dot(lyingHead.position - me, grabDir) - height * 0.36f;
                    crawl = Mathf.Max(0f, need) * Mathf.SmoothStep(0f, 1f, (frame - 30f) / 20f);
                }
            }
            PlacePair(PoundEase(me + grabDir * crawl, frame), me + grabDir * apart);
            if (body != null)
            {
                body.rotation = Quaternion.LookRotation(grabDir);
                // A small fighter sits on top of a big one, not inside it.
                if (!besideDino) body.localPosition = Vector3.up * Mathf.Max(0f, v.Radius - Radius) * (tipOver ? 0.85f : 1.2f) * Mathf.SmoothStep(0f, 1f, (frame - 30f) / 25f); // (on a lying big one: sitting on, not above)
            }
            if (v.body != null) v.body.rotation = Quaternion.LookRotation(-grabDir);
            if (tipOver)
            {
                IsDucking = frame < 26f; // low, at the legs
                if (grabStep == 0 && frame >= 5f) { grabStep = 1; if (v.anim.Has("Dizzy")) v.anim.Play("Dizzy", true, 1f); }
                // Falls backward like a tree, pivoting on the feet, faster and faster, then lies on the back.
                if (grabStep == 1 && v.body != null && v.anim.CurrentClip != "ThrowV")
                {
                    float k = Mathf.Clamp01((frame - 5f) / 17f);
                    v.body.rotation = Quaternion.LookRotation(-grabDir) * Quaternion.Euler(-86f * k * k, 0f, 0f);
                }
                if (grabStep == 1 && frame >= 22f && v.anim.CurrentClip != "ThrowV") v.LieOnBack(0.12f);
            }
            else if (grabStep == 0 && frame >= 5f)
            {
                grabStep = 1;
                v.anim.Play("KnockDown", false, 1.7f);
            }
            // A bigger fighter (or the dino) just falls with their own knockdown; blending them into the
            // throw's lying pose flipped them over.
            if (grabStep == 1 && frame >= 22f && v.anim.CurrentClip == "KnockDown" && v.height <= height && v.fighterId != "dino") v.LieOnBack(0.3f);
            if (grabStep == 1 && frame >= 32f)
            {
                grabStep = 2;
                GrabHurt(v, 2f, "TAKEDOWN!", v.transform.position, true);
            }
            if (pose != null)
            {
                pose.weight = 0f;
                // Arms locked round the waist as they drive them down, let go once they hit the floor.
                if (!throwGrip)
                {
                    throwGrip = true;
                    if (tipOver) MoveHands(v.Bone("LeftUpLeg"), v.Bone("RightUpLeg"), waist: true); // round the thighs
                    else MoveHands(v.Bone("Hips"), v.Bone("Spine"), waist: true);
                }
                pose.swap = Mathf.Clamp01(frame / 7f);
                pose.holdLeft = pose.holdRight = Mathf.Clamp01(1f - (frame - 22f) / 8f);
                if (v.pose != null) v.pose.holdLeft = v.pose.holdRight = 0.9f * Mathf.Clamp01(1f - (frame - 6f) / 8f);
                var head = besideDino ? v.Bone("Spine1") : v.Bone("Head");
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
            throwGrip = false;
            // Step back off them before they get up. Off a big one's chest it's a hop to the side (stepping back
            // walked over their legs), and they sit up and stand (their backward roll swung the legs up over them).
            bool onChest = v.height > height * 1.2f && v.fighterId != "dino";
            riseDir = onChest ? Vector3.Cross(Vector3.up, grabDir).normalized : Vector3.zero;
            LeaveLying(v, sitUp: onChest);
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
                // The other hand lets go, and they grab at the arm reaching for their neck.
                if (pose != null) pose.holdLeft = pose.holdRight = Mathf.Clamp01(1f - frame / 6f);
                if (v.pose != null) v.pose.holdLeft = v.pose.holdRight = 0.5f * Mathf.Clamp01(1f - frame / 6f);
                if (frame < seize) return;
                grabStep = 1;
                if (pose != null) { pose.weight = 0f; pose.holdLeft = pose.holdRight = 0f; }
                PryAt(Bone("RightForeArm"), Bone("RightHand"));
                if (v.pose != null) v.pose.free = true;
                chokeFrom = v.body != null ? v.body.position : v.transform.position;
            }
            if (grabStep == 1 && hand != null && neck != null && v.body != null)
            {
                // Hanging by the neck, kicking, then driven down into the ground.
                float fall = Mathf.Clamp01((frame - slam) / (floor - slam));
                // Both hands on the wrist, trying to pull it off their throat, until they're driven down.
                if (v.pose != null) v.pose.holdLeft = v.pose.holdRight = Mathf.SmoothStep(0f, 1f, (frame - seize) / 6f) * (1f - fall);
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
                v.ClearHands();
                v.LieOnBack(0f);
                GrabHurt(v, chokeSlamDamage, "CHOKE SLAM!", spot, true);
            }
            if (frame < 102f) return;
            LeaveLying(v);
            EndGrab();
            Knockback(-ToOpponent, 2f);
        }
        private Vector3 chokeFrom;
            // ----- Hands on each other -----
        // Each hand holds its own spot on the other fighter's skin (found from the real mesh), and the
        // grabbed fighter's hands hold on to the grabber, so the two read as locked together.

        private float clinch, grabApart;
        private bool throwGrip;

        /// Lets go with both hands and stops reaching, turning or hanging.
        private void ClearHands()
        {
            if (pose == null) return;
            pose.holdLeft = pose.holdRight = pose.holdLegs = 0f;
            pose.leftFrom = pose.rightFrom = pose.leftAt = pose.rightAt = default;
            pose.swap = 1f;
            pose.holding = null;
            pose.pin = 0f;
            pose.pinBody = null;
            pose.aimWeight = 0f;
            throwGrip = false;
        }

        /// The lock-up: one arm round the back of the neck, the other round the back at the waist, elbows out.
        /// They put both hands on the grabber's shoulders and push back.
        private void LockUp()
        {
            var v = opponent;
            if (pose == null || v.pose == null) return;
            ClearHands(); v.ClearHands();
            pose.size = scale; v.pose.size = v.scale;
            Vector3 f = ToOpponent; f.y = 0f; f.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, f);
            float hand = 0.035f * scale;
            SetGripSpots();
            // Their hands (they face me: their left is on my right) on my shoulders.
            float theirs = 0.03f * v.scale;
            v.pose.leftAt = pose.Surface(-f + Vector3.up * 0.5f + right * 0.6f, theirs, Bone("RightShoulder"), Bone("RightArm"), Bone("Spine2"));
            v.pose.rightAt = pose.Surface(-f + Vector3.up * 0.5f - right * 0.6f, theirs, Bone("LeftShoulder"), Bone("LeftArm"), Bone("Spine2"));
            v.pose.elbowsOut = new Vector3(0.35f, -1f, 0f);
            v.pose.holding = pose;
            // Chest to chest: just far enough apart that the two bodies touch.
            // (the grab clip leans the grabber forward into them, so a little more room than the bodies alone)
            clinch = Mathf.Clamp(pose.Front(f) + v.pose.Front(-f) + 0.15f * PairSize, Gap * 0.95f, Gap * 1.1f);
            // Hugging a much taller one round the middle: their belly sticks out further than their chest, so a bit
            // more room, or the hugger sinks into it.
            if (HeightRatio > 1.2f) clinch = Mathf.Min(clinch + 0.14f * v.scale, Gap * 1.3f);
            // Bent over a much shorter one: a little room so the face stays clear of their head.
            else if (HeightRatio < 0.85f) clinch = Mathf.Min(clinch + 0.16f * scale, Gap * 1.3f);
            // The dino's head and arms stick out well in front of his chest: hold him at arm's length, or a big
            // grabber (Megaton) ends up with his chest through the dino's head and arms.
            if (v.fighterId == "dino") clinch = Mathf.Max(clinch, Gap * 1.6f);
        }

        private float reachHold;

        /// How the two compare: above 1.2 they're much taller than me, below 0.83 much shorter.
        private float HeightRatio => opponent != null && height > 0.01f ? opponent.height / height : 1f;

        /// Where my hands take hold, by size. A much taller fighter: both arms round their middle, at my own
        /// chest height (a bear hug). Otherwise (level, or reaching down to a shorter one, bent over them):
        /// collar and underhook, one hand on the neck and one arm under theirs round the back.
        private void SetGripSpots()
        {
            var v = opponent;
            Vector3 f = ToOpponent; f.y = 0f; f.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, f);
            float hand = 0.035f * scale;
            if (HeightRatio > 1.2f)
            {
                // (the sides of the waist, a little round toward the back: where short arms can reach and be seen)
                pose.leftAt = v.pose.Surface(f * 0.25f - right, hand, v.Bone("Spine"), v.Bone("Hips"));
                pose.rightAt = v.pose.Surface(f * 0.25f + right, hand, v.Bone("Spine"), v.Bone("Hips"));
                pose.elbowsOut = new Vector3(0.9f, -0.2f, 0f);
            }
            else
            {
                pose.leftAt = v.pose.Surface(f + Vector3.up * 0.7f - right * 0.35f, hand, v.Bone("Neck"), v.Bone("Spine2"));
                pose.rightAt = v.pose.Surface(f + right * 0.45f, hand, v.Bone("Spine1"), v.Bone("Spine"));
                pose.elbowsOut = new Vector3(0.8f, -0.55f, 0.1f);
            }
            pose.holding = v.pose;
        }

        /// A big fighter bends over a much shorter one while reaching for and holding them (up to 34 degrees).
        private void StoopTick()
        {
            if (pose == null) return;
            if (pose.spine == null) pose.spine = new[] { Bone("Spine"), Bone("Spine1"), Bone("Spine2") };
            float want = 0f;
            if ((grab == Grab.Reach || grab == Grab.Hold) && opponent != null && HeightRatio < 0.85f)
                want = Mathf.Clamp((1f - HeightRatio) * 120f, 0f, 34f);
            pose.stoop = Mathf.MoveTowards(pose.stoop, want, 160f * Dt);
        }

        /// Moves my hands to new spots (smoothly, as pose.swap goes from 0 to 1).
        /// waist: both arms round the lower back. Otherwise one hand on each bone (an arm: wrist and upper arm).
        private void MoveHands(Transform leftBone, Transform rightBone, bool waist = false)
        {
            var v = opponent;
            if (pose == null || v.pose == null) return;
            pose.leftFrom = pose.leftAt; pose.rightFrom = pose.rightAt;
            pose.swap = 0f;
            Vector3 f = ToOpponent; f.y = 0f; f.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, f);
            float hand = 0.035f * scale;
            if (waist)
            {
                pose.leftAt = v.pose.Surface(f - right * 0.5f, hand, leftBone, rightBone);
                pose.rightAt = v.pose.Surface(f + right * 0.5f, hand, leftBone, rightBone);
                pose.elbowsOut = new Vector3(0.9f, -0.3f, 0f);
            }
            else
            {
                pose.leftAt = v.pose.Surface(Vector3.up - f * 0.3f, hand, leftBone);
                pose.rightAt = v.pose.Surface(Vector3.up - f * 0.3f, hand, rightBone);
                pose.elbowsOut = Vector3.zero; // the throw's own elbows
            }
        }

        /// The held fighter grabs my arm with both hands (the choke).
        private void PryAt(Transform forearm, Transform wrist)
        {
            var v = opponent;
            if (pose == null || v.pose == null) return;
            v.pose.leftAt = pose.Surface(Vector3.up, 0.03f * v.scale, forearm);
            v.pose.rightAt = pose.Surface(Vector3.down, 0.03f * v.scale, wrist != null ? wrist : forearm);
            v.pose.elbowsOut = new Vector3(0.6f, -0.6f, 0f);
            v.pose.swap = 1f;
            v.pose.holding = pose;
        }

        /// Steps the two of us toward this centre-to-centre distance.
        private void CloseIn(float want, float speed)
        {
            if (want <= 0f) return;
            Vector3 me = transform.position, them = opponent.transform.position, d = them - me;
            d.y = 0f;
            float now = d.magnitude;
            if (now < 1e-4f) return;
            d /= now;
            float next = Mathf.MoveTowards(now, want, speed * Dt);
            Vector3 mid = (me + them) * 0.5f;
            PlacePair(mid - d * next * 0.5f, mid + d * next * 0.5f);
        }
        // ----- Small fighter climbing a big one -----
        // Leaps up onto their chest, legs round their body and hands on their shoulders, and pounds the face with
        // both fists until shaken off. The dino's head sticks out in front, so on him they jump on his back instead.

        private bool climbAsked, climbFront;
        private Vector3 climbFace; // the way the climbed fighter faces at the start
        private float climbLift, climbGap, climbNeckY, climbHitAt = -1f;
        private GorillaBody.Anchor climbHit;
        private static readonly float[] ChestPunches = { 0.7f, 0.98f, 1.26f, 1.54f, 1.82f, 2.1f, 2.38f };
        // On the dino's back: as many punches as kneeling on someone's chest (MountPunches), and he can't shake you off.
        private static readonly float[] BackPunches = { 0.8f, 1.25f, 1.7f, 2.15f, 2.6f, 3.05f };
        private const float ClimbShake = 3.6f, ClimbHop = 0.45f;

        private void StartClimb()
        {
            var v = opponent;
            NextGrab(Grab.Climb, "Grab", 1.4f);
            presses = 0;
            climbHitAt = -1f;
            climbFront = v.fighterId != "dino";
            climbFace = -grabDir; // they face me
            // Chest to chest (or against their back): how far their skin sticks out that way plus how far mine does
            // (on the chest, a little room more: a big jutting face and arms are in front of it too).
            if (climbFront)
                climbGap = (v.pose != null ? v.pose.Front(climbFace) : v.Radius * 0.55f) + (pose != null ? pose.Front(-climbFace) : Radius * 0.35f) + 0.12f * v.scale;
            else
                climbGap = (v.pose != null ? v.pose.Front(-climbFace) : v.Radius * 0.55f) + (pose != null ? pose.Front(climbFace) * 0.9f : Radius * 0.35f);
            // The dino's back spikes stand out past his back: sit on them, not sunk into them.
            if (v.fighterId == "dino") climbGap += 0.22f * v.scale;
            // Up at their shoulders: my chest level with their neck (on the chest, just under it, so my head clears
            // their chin), and my fists are at their face.
            var neck = v.Bone("Neck") != null ? v.Bone("Neck") : v.Bone("Spine2");
            var chest = Bone("Spine2");
            float neckY = neck != null ? neck.position.y - v.transform.position.y : v.height * 0.8f;
            float chestY = chest != null ? chest.position.y - transform.position.y - (body != null ? body.localPosition.y : 0f) : height * 0.7f;
            climbLift = Mathf.Max(0f, neckY - chestY - (climbFront ? 0.12f * v.scale : 0f));
            if (v.fighterId == "dino") climbLift += 0.1f * v.scale;
            climbNeckY = neckY;
            var hips = Bone("Hips");
            climbHipsY = hips != null ? hips.position.y - transform.position.y - (body != null ? body.localPosition.y : 0f) : height * 0.5f;
            climbExitAt = -1f;
            climbTurn = 0f;
            climbBackDepth = v.pose != null ? v.pose.Front(-climbFace) : v.Radius * 0.5f;
            climbChest = v.pose != null ? v.pose.Surface(climbFace, 0f, v.Bone("Spine2"), v.Bone("Spine1")) : default;
            Vector3 myFwd = climbFront ? -climbFace : climbFace;
            Vector3 myRight = Vector3.Cross(Vector3.up, myFwd);
            if (pose != null && v.pose != null)
            {
                pose.free = true;
                pose.holdLeft = pose.holdRight = pose.holdLegs = 0f;
                pose.leftFrom = pose.leftAt; pose.rightFrom = pose.rightAt;
                pose.swap = 0f;
                float hand = 0.035f * scale;
                // Both hands gripping the tops of the shoulders (each lets go to punch). Facing them, my left hand
                // is on their right shoulder; from behind, on their left.
                string myLeftOn = climbFront ? "RightShoulder" : "LeftShoulder", myRightOn = climbFront ? "LeftShoulder" : "RightShoulder";
                pose.leftAt = v.pose.Surface(Vector3.up + myFwd * 0.3f, hand, v.Bone(myLeftOn), v.Bone("Spine2"));
                pose.rightAt = v.pose.Surface(Vector3.up + myFwd * 0.3f, hand, v.Bone(myRightOn), v.Bone("Spine2"));
                pose.elbowsOut = new Vector3(0.9f, 0.2f, 0f);
                // Legs round their middle, feet on their sides reaching round toward the far side.
                pose.leftFootAt = v.pose.Surface(-myRight + myFwd * 0.5f, 0.03f * scale, v.Bone("Spine1"), v.Bone("Spine"));
                pose.rightFootAt = v.pose.Surface(myRight + myFwd * 0.5f, 0.03f * scale, v.Bone("Spine1"), v.Bone("Spine"));
                pose.kneesOut = new Vector3(1f, 0.15f, -0.2f);
                pose.holding = v.pose;
                climbHit = v.pose.Surface(climbFront ? climbFace : -climbFace + Vector3.up * 0.4f, 0.02f * v.scale, v.Bone("Head"));
            }
            if (v.pose != null)
            {
                if (climbFront)
                {
                    // They grab my arms, trying to shove me off.
                    v.pose.leftAt = pose.Surface(myRight + myFwd * 0.3f, 0.03f * v.scale, Bone("RightArm"), Bone("Spine2"));
                    v.pose.rightAt = pose.Surface(-myRight + myFwd * 0.3f, 0.03f * v.scale, Bone("LeftArm"), Bone("Spine2"));
                    v.pose.elbowsOut = new Vector3(0.7f, -0.6f, 0f);
                }
                else
                {
                    // They reach back over their shoulders, trying to pull me off.
                    v.pose.leftAt = pose.Surface(Vector3.up, 0.03f * v.scale, Bone("LeftArm"), Bone("Spine2"));
                    v.pose.rightAt = pose.Surface(Vector3.up, 0.03f * v.scale, Bone("RightArm"), Bone("Spine2"));
                    v.pose.elbowsOut = new Vector3(0.5f, 1f, 0f); // elbows up, hands back over the shoulders
                }
                v.pose.swap = 1f;
                v.pose.holdLeft = v.pose.holdRight = 0f;
                v.pose.holding = pose;
            }
            if (v.anim.Has("Dizzy")) v.anim.Play("Dizzy", true, 1.6f);
            Grappled?.Invoke(this, climbFront ? "IN HIS FACE!" : "ON HIS BACK!", transform.position + Vector3.up * height, false);
        }

        private void Climbing(float t)
        {
            if (climbFront) { ChestClimb(t); return; }
            var v = opponent;
            float tNow = t;
            bool roundDino = v.fighterId == "dino";
            float jump = roundDino ? 0.8f : 0.32f;
            float up = Mathf.SmoothStep(0f, 1f, t / jump);
            // (round the dino first, then up: no lift until halfway round)
            float late = roundDino ? 0.35f : 0f; // (the punches wait for the longer way round)
            float rise = roundDino ? Mathf.SmoothStep(0f, 1f, (t - jump * 0.45f) / (jump * 0.55f)) : up;
            // They twist side to side trying to throw me, harder near the end.
            float sway = Mathf.Sin(t * (climbFront ? 6f : 7f)) * Mathf.Lerp(climbFront ? 8f : 12f, climbFront ? 22f : 30f, Mathf.Clamp01((t - 1f) / 1.6f)) * up;
            Vector3 face = Quaternion.Euler(0f, sway, 0f) * climbFace;
            // Each punch snaps them back a little; on the chest they also lean back and stagger under the weight.
            float since = climbHitAt < 0f ? 9f : t - climbHitAt;
            float recoil = since < 0.06f ? Mathf.Sin(since / 0.06f * Mathf.PI * 0.5f) : 1f - Mathf.SmoothStep(0f, 1f, (since - 0.06f) / 0.24f);
            float lean = climbFront ? 4f * up + 7f * recoil : 0f;
            if (v.body != null) v.body.rotation = Quaternion.LookRotation(face) * Quaternion.Euler(-lean, 0f, 0f);
            if (climbFront && up >= 1f) v.transform.position = v.ClampToArena(v.transform.position - climbFace * 0.35f * Dt);
            Vector3 myFwd = climbFront ? -face : face;
            // Against them, following their chest as they lean back.
            float back = Mathf.Sin(lean * Mathf.Deg2Rad) * climbNeckY * 0.8f;
            Vector3 onThem = v.transform.position - myFwd * (climbGap - (climbFront ? back : 0f));
            // On the chest, a little off to one side: my head beside their face, so the punches landing show.
            if (climbFront) onThem -= Vector3.Cross(Vector3.up, climbFace) * 0.16f * v.scale;
            // Up in an arc (round the side when going for the back).
            Vector3 side = Vector3.Cross(Vector3.up, climbFace);
            Vector3 me = Vector3.Lerp(grabFrom, onThem, up);
            if (!climbFront && !roundDino) me += side * Mathf.Sin(up * Mathf.PI) * (v.Radius + Radius) * 0.6f;
            if (roundDino)
            {
                // Round his side at arm's length (his head, arms and chest stick out every way but the back), and
                // only then up onto his back.
                Vector3 c = v.transform.position; c.y = grabFrom.y;
                Vector3 from = grabFrom - c; from.y = 0f;
                // (wide of his arms, which reach well out past his chest)
                float r = Mathf.Lerp(from.magnitude, Mathf.Max(from.magnitude, v.Radius * 1.9f + Radius), Mathf.SmoothStep(0f, 1f, t / (jump * 0.25f))); // (stepping out to it, not jumping)
                float a = 180f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (jump * 0.7f)));
                Vector3 dir0 = from.sqrMagnitude > 1e-6f ? from.normalized : climbFace;
                // Round the side nearer the camera, so the walk shows (round the far side he vanished behind the
                // dino and looked to go straight through him).
                if (climbTurn == 0f)
                {
                    var cam = Camera.main;
                    Vector3 l = c + Quaternion.AngleAxis(90f, Vector3.up) * dir0 * r, rr = c + Quaternion.AngleAxis(-90f, Vector3.up) * dir0 * r;
                    climbTurn = cam == null || (cam.transform.position - l).sqrMagnitude <= (cam.transform.position - rr).sqrMagnitude ? 1f : -1f;
                }
                Vector3 round = c + Quaternion.AngleAxis(a * climbTurn, Vector3.up) * dir0 * r;
                me = Vector3.Lerp(round, onThem, Mathf.SmoothStep(0f, 1f, (t - jump * 0.6f) / (jump * 0.4f)));
            }
            transform.position = ClampToArena(new Vector3(me.x, grabFrom.y, me.z));
            if (body != null)
            {
                body.rotation = Quaternion.LookRotation(myFwd);
                body.localPosition = Vector3.up * (climbLift * rise + Mathf.Sin(rise * Mathf.PI) * 0.3f * scale);
            }
            float[] punches = climbFront ? ChestPunches : BackPunches;
            if (pose != null)
            {
                // (round the dino: hands and legs take hold once I'm behind him, not reaching across him)
                float holdFrom = roundDino ? jump * 0.6f : 0.15f;
                float on = Mathf.SmoothStep(0f, 1f, (t - holdFrom) / 0.22f);
                pose.swap = on;
                pose.holdLeft = pose.holdRight = on;
                pose.holdLegs = Mathf.SmoothStep(0f, 1f, (t - holdFrom - 0.05f) / 0.2f);
                pose.weight = 0f;
                var head = v.Bone("Head");
                for (int n = 0; n < punches.Length && head != null; n++)
                {
                    float d = t - late - punches[n];
                    Vector3 hit = climbHit.Ok ? climbHit.At : head.position + face * 0.1f * v.scale;
                    if (climbFront)
                    {
                        // Left, right, left...: the fist pulled back past my shoulder, then straight into the face.
                        // wind up 0.08 s, hold 0.05 s, strike 0.05 s, stay 0.04 s, back 0.06 s
                        if (d < -0.18f || d > 0.1f) continue;
                        bool right = n % 2 == 0;
                        Vector3 out_ = Vector3.Cross(Vector3.up, myFwd) * (right ? 1f : -1f);
                        Vector3 cocked = hit - myFwd * 0.5f * scale + Vector3.up * 0.3f * scale + out_ * 0.5f * scale;
                        float strike = Mathf.Clamp01((d + 0.05f) / 0.05f);
                        string s = right ? "Right" : "Left";
                        pose.upper = Bone(s + "Arm"); pose.lower = Bone(s + "ForeArm"); pose.tip = Bone(s + "Hand");
                        pose.target = Vector3.Lerp(cocked, hit, strike * strike);
                        pose.weight = d < -0.1f ? Mathf.SmoothStep(0f, 1f, (d + 0.18f) / 0.08f) : d > 0.04f ? 1f - Mathf.SmoothStep(0f, 1f, (d - 0.04f) / 0.06f) : 1f;
                        if (right) pose.holdRight = Mathf.Min(pose.holdRight, 1f - pose.weight);
                        else pose.holdLeft = Mathf.Min(pose.holdLeft, 1f - pose.weight);
                    }
                    else
                    {
                        // Fist pulled back up high, then driven down onto the head, then back to the shoulder.
                        // wind up 0.12 s, hold high 0.12 s, strike 0.07 s, stay 0.06 s, back 0.1 s
                        if (d < -0.31f || d > 0.16f) continue;
                        // high and out to the side, so it shows past spikes, a cape or a big head
                        Vector3 cocked = hit + Vector3.up * 0.75f * scale - face * 0.2f * scale + Vector3.Cross(Vector3.up, face) * 0.45f * scale;
                        float strike = Mathf.Clamp01((d + 0.07f) / 0.07f);
                        pose.upper = Bone("RightArm"); pose.lower = Bone("RightForeArm"); pose.tip = Bone("RightHand");
                        pose.target = Vector3.Lerp(cocked, hit, strike * strike);
                        pose.weight = d < -0.19f ? Mathf.SmoothStep(0f, 1f, (d + 0.31f) / 0.12f) : d > 0.06f ? 1f - Mathf.SmoothStep(0f, 1f, (d - 0.06f) / 0.1f) : 1f;
                        pose.holdRight = Mathf.Min(pose.holdRight, 1f - pose.weight);
                    }
                }
            }
            // (not the dino: his long arms reaching back went through the one on his back)
            if (v.pose != null) v.pose.holdLeft = v.pose.holdRight = roundDino ? 0f : 0.8f * Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.3f);
            int punch = grabStep;
            if (punch < punches.Length && t - late >= punches[punch])
            {
                grabStep++;
                climbHitAt = t;
                var head = v.Bone("Head");
                Vector3 at = climbHit.Ok ? climbHit.At : head != null ? head.position : v.transform.position + Vector3.up * v.height;
                GrabHurt(v, groundPunchDamage * (climbFront ? 0.75f : 1.2f), null, at, false);
                Hitstop(0.05f);
                if (v.IsKO) t = 99f;
            }
            // After the punches (or once they're out) I hop down off their back and land on my feet. Only when they
            // mash free do they throw me to the floor.
            bool escaped = presses >= pressesToEscape;
            if (!escaped && (tNow >= ClimbShake + late || v.IsKO))
            {
                if (climbExitAt < 0f) { climbExitAt = tNow; climbTop = transform.position; climbKneel = body != null ? body.localPosition.y : climbLift; }
                float h = Mathf.Clamp01((tNow - climbExitAt) / ClimbHop);
                float hk = Mathf.SmoothStep(0f, 1f, h);
                Vector3 land = v.transform.position - face * (v.Radius + Radius + 0.3f * scale);
                Vector3 hopAt = Vector3.Lerp(climbTop, land, hk);
                transform.position = ClampToArena(new Vector3(hopAt.x, grabFrom.y, hopAt.z));
                if (body != null)
                {
                    body.rotation = Quaternion.LookRotation(face);
                    body.localPosition = Vector3.up * (climbKneel * (1f - hk) + Mathf.Sin(h * Mathf.PI) * 0.45f * scale);
                }
                if (pose != null)
                {
                    float let = Mathf.Clamp01(1f - h * 3f);
                    pose.holdLeft = pose.holdRight = pose.holdLegs = let;
                    pose.weight = 0f;
                }
                if (v.pose != null) v.pose.holdLeft = v.pose.holdRight = 0f;
                if (h < 1f) return;
                if (pose != null) { pose.free = false; pose.weight = 0f; }
                if (body != null) body.localPosition = Vector3.zero;
                bool wasOut = v.IsKO;
                v.LetGo();
                EndGrab();
                v.grabSafeUntil = GorillaClock.time + 1.2f;
                if (wasOut) v.Collapse(); else v.PlayIdle();
                PlayIdle();
                return;
            }
            // Shaken off: when they've mashed enough.
            if (!escaped) return;
            Vector3 away = climbFront ? face : -face;
            if (pose != null) { pose.free = false; pose.weight = 0f; }
            if (body != null) body.localPosition = Vector3.zero;
            bool ko = v.IsKO;
            v.LetGo();
            EndGrab();
            v.grabSafeUntil = GorillaClock.time + 1.2f;
            if (ko) v.Collapse(); else v.PlayIdle();
            transform.position = ClampToArena(v.transform.position + away * (v.Radius + Radius + 0.2f));
            Knockback(away, 4f);
            // Thrown off onto the floor, then up again.
            if (anim.Has(moves.knockdown.clip)) Begin(moves.knockdown, aim: false);
            else Begin(new GorillaMove("HitStomach", moves.flinchSpeed) { endAt = 0.6f }, aim: false);
            if (!ko && presses >= pressesToEscape) Grappled?.Invoke(v, "SHOOK HIM OFF!", v.transform.position + Vector3.up * v.height * 0.8f, false);
        }

        // ----- On the chest: ride them down and pound the face -----
        // A couple of punches hanging on, then the weight tips them over backward like a tree; I ride them down,
        // kneel on their chest with my legs round them and pound the face, then hop off.

        private static readonly float[] HangPunches = { 0.6f, 0.85f };
        private static readonly float[] MountPunches = { 1.75f, 2f, 2.25f, 2.5f, 2.75f, 3f };
        private const float ToppleAt = 1f, ToppleTime = 0.45f, MountEnd = 3.35f;
        private float climbHipsY;
        private GorillaBody.Anchor climbChest;

        private void ChestClimb(float t)
        {
            var v = opponent;
            const float jump = 0.32f;
            float up = Mathf.SmoothStep(0f, 1f, t / jump);
            float fall = Mathf.Clamp01((t - ToppleAt) / ToppleTime);
            bool down = t >= ToppleAt + ToppleTime;
            // Still standing: they twist, rock back from each punch and stagger under the weight.
            float since = climbHitAt < 0f ? 9f : t - climbHitAt;
            float recoil = since < 0.06f ? Mathf.Sin(since / 0.06f * Mathf.PI * 0.5f) : 1f - Mathf.SmoothStep(0f, 1f, (since - 0.06f) / 0.24f);
            float sway = Mathf.Sin(t * 6f) * 8f * up * (1f - fall);
            Vector3 face = Quaternion.Euler(0f, sway, 0f) * climbFace;
            float lean = (4f * up + 7f * recoil) * (1f - fall);
            // After the punches (or once they're out) I hop off to the side and they rock back up onto their feet.
            bool leaving = down && (t >= MountEnd || v.IsKO);
            if (leaving && climbExitAt < 0f) climbExitAt = t;
            float exit = leaving ? Mathf.Clamp01((t - climbExitAt) / 0.6f) : 0f;
            // Over backward, pivoting on the feet, faster and faster, and left lying there in the same pose (the lying
            // and get-up clips put the body somewhere else, which jumped). Raised by the depth of their back as they
            // go over, so they lie on the mat, not half through it.
            float tip = 88f * fall * fall * (v.IsKO ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (exit - 0.15f) / 0.85f));
            if (v.pose != null) v.pose.free = fall > 0f; // (the floor fix lifts along the body, which is sideways now)
            if (v.body != null)
            {
                v.body.rotation = Quaternion.LookRotation(face) * Quaternion.Euler(-lean - tip, 0f, 0f);
                v.body.localPosition = Vector3.up * Mathf.Sin(tip * Mathf.Deg2Rad) * climbBackDepth;
            }
            if (up >= 1f && fall <= 0f) v.transform.position = v.ClampToArena(v.transform.position - climbFace * 0.35f * Dt);

            Vector3 myFwd = -climbFace;
            Vector3 aside = -Vector3.Cross(Vector3.up, climbFace) * 0.16f * v.scale; // head beside their face
            var spine = v.Bone("Spine2");
            // Standing: against their chest. Going over and lying: kneeling on the front of their chest (a spot on
            // their skin, so wherever it ends up), a little toward the belly.
            float back = Mathf.Sin(lean * Mathf.Deg2Rad) * climbNeckY * 0.8f;
            Vector3 onChest = v.transform.position - myFwd * (climbGap - back) + aside;
            Vector3 chestSkin = climbChest.Ok ? climbChest.At : spine != null ? spine.position : v.transform.position;
            Vector3 onTop = chestSkin + climbFace * 0.1f * v.scale + aside * 0.4f;
            onTop.y = v.transform.position.y;
            float k = Mathf.SmoothStep(0f, 1f, fall);
            if (!leaving) climbTop = onTop;
            float hop = Mathf.SmoothStep(0f, 1f, exit / 0.6f);
            Vector3 off = climbTop - Vector3.Cross(Vector3.up, climbFace) * (v.Radius + Radius + 0.35f * scale);
            Vector3 me = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(grabFrom, onChest, up), onTop, k), off, hop);
            transform.position = ClampToArena(new Vector3(me.x, grabFrom.y, me.z));
            if (!leaving) climbKneel = Mathf.Max(0f, chestSkin.y - v.transform.position.y - climbHipsY * 0.62f + 0.04f * scale);
            IsDucking = k > 0.5f && !leaving; // knees bent, kneeling astride
            if (body != null)
            {
                // Thrown forward with them as they go over, then up on the knees, leaning in to punch; then a hop off.
                float pitch = (45f * Mathf.Sin(k * Mathf.PI) + 12f * k) * (1f - hop);
                body.rotation = Quaternion.LookRotation(myFwd) * Quaternion.Euler(pitch, 0f, 0f);
                float lift = Mathf.Lerp(climbLift * up + Mathf.Sin(up * Mathf.PI) * 0.3f * scale, climbKneel, k);
                body.localPosition = Vector3.up * (Mathf.Lerp(lift, 0f, hop) + Mathf.Sin(hop * Mathf.PI) * 0.25f * scale);
            }
            if (fall > 0f && grabStep < HangPunches.Length) grabStep = HangPunches.Length; // no more punches standing
            var myHips = Bone("Hips");
            grabNote = $"lift={(body != null ? body.localPosition.y : 0f):0.00} chestSkin={chestSkin.y:0.00} ok={climbChest.Ok} kneel={climbKneel:0.00} hips0={climbHipsY:0.00} myHipsNow={(myHips != null ? myHips.position.y : 0f):0.00} crouch={crouch:0.00} tip={tip:0} vLift={(v.body != null ? v.body.localPosition.y : 0f):0.00} back={climbBackDepth:0.00} meToChest={Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z), new Vector3(chestSkin.x, 0f, chestSkin.z)):0.00}";
            if (pose != null)
            {
                float on = Mathf.SmoothStep(0f, 1f, (t - 0.15f) / 0.22f);
                pose.swap = on;
                pose.holdLeft = pose.holdRight = on;
                pose.holdLegs = Mathf.SmoothStep(0f, 1f, (t - 0.2f) / 0.2f);
                if (leaving) pose.holdLeft = pose.holdRight = pose.holdLegs = Mathf.Clamp01(1f - exit * 4f);
                pose.weight = 0f;
                var head = v.Bone("Head");
                for (int n = 0; n < HangPunches.Length + MountPunches.Length && head != null && !leaving; n++)
                {
                    bool mounted = n >= HangPunches.Length;
                    float d = t - (mounted ? MountPunches[n - HangPunches.Length] : HangPunches[n]);
                    // wind up 0.08 s, hold 0.05 s, strike 0.05 s, stay 0.04 s, back 0.06 s
                    if (d < -0.18f || d > 0.1f) continue;
                    bool right = n % 2 == 0;
                    Vector3 out_ = Vector3.Cross(Vector3.up, myFwd) * (right ? 1f : -1f);
                    Vector3 hit = climbHit.Ok ? climbHit.At : head.position + Vector3.up * 0.1f * v.scale;
                    // Standing: pulled back past my shoulder, straight into the face. On top: raised high, driven down.
                    Vector3 cocked = mounted
                        ? hit + Vector3.up * 0.6f * scale - myFwd * 0.15f * scale + out_ * 0.35f * scale
                        : hit - myFwd * 0.5f * scale + Vector3.up * 0.3f * scale + out_ * 0.5f * scale;
                    float strike = Mathf.Clamp01((d + 0.05f) / 0.05f);
                    string s = right ? "Right" : "Left";
                    pose.upper = Bone(s + "Arm"); pose.lower = Bone(s + "ForeArm"); pose.tip = Bone(s + "Hand");
                    pose.target = Vector3.Lerp(cocked, hit, strike * strike);
                    pose.weight = d < -0.1f ? Mathf.SmoothStep(0f, 1f, (d + 0.18f) / 0.08f) : d > 0.04f ? 1f - Mathf.SmoothStep(0f, 1f, (d - 0.04f) / 0.06f) : 1f;
                    if (right) pose.holdRight = Mathf.Min(pose.holdRight, 1f - pose.weight);
                    else pose.holdLeft = Mathf.Min(pose.holdLeft, 1f - pose.weight);
                }
            }
            // They grab my arms, until I let go.
            if (v.pose != null) v.pose.holdLeft = v.pose.holdRight = 0.8f * Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.3f) * (1f - exit);
            if (down && grabStep < 100)
            {
                // Hit the mat.
                GrabHurt(v, 2f, "TAKEN DOWN!", spine != null ? spine.position : v.transform.position, true);
                grabStep += 100; // landed (the punch count carries on below 100)
            }
            int punch = grabStep % 100;
            bool punchDue = punch < HangPunches.Length ? t >= HangPunches[punch] && fall <= 0f
                          : punch - HangPunches.Length < MountPunches.Length && down && !leaving && t >= MountPunches[punch - HangPunches.Length];
            if (punchDue)
            {
                grabStep++;
                climbHitAt = t;
                var head = v.Bone("Head");
                Vector3 at = climbHit.Ok ? climbHit.At : head != null ? head.position : v.transform.position + Vector3.up * v.height;
                GrabHurt(v, groundPunchDamage * 0.75f, null, at, false);
                Hitstop(0.05f);
            }
            // Before they go over, mashing shakes me off. Once they're down, I stay on until I've finished.
            if (fall <= 0f && presses >= pressesToEscape)
            {
                Vector3 away = face;
                if (pose != null) { pose.free = false; pose.weight = 0f; }
                if (body != null) body.localPosition = Vector3.zero;
                v.LetGo();
                EndGrab();
                v.grabSafeUntil = GorillaClock.time + 1.2f;
                v.PlayIdle();
                transform.position = ClampToArena(v.transform.position + away * (v.Radius + Radius + 0.2f));
                Knockback(away, 4f);
                if (anim.Has(moves.knockdown.clip)) Begin(moves.knockdown, aim: false);
                else Begin(new GorillaMove("HitStomach", moves.flinchSpeed) { endAt = 0.6f }, aim: false);
                Grappled?.Invoke(v, "SHOOK HIM OFF!", v.transform.position + Vector3.up * v.height * 0.8f, false);
                return;
            }
            if (exit < 1f) return;
            // Off, and they're back up (or out cold).
            IsDucking = false;
            if (pose != null) { pose.free = false; pose.weight = 0f; }
            if (body != null) { body.localPosition = Vector3.zero; body.rotation = Quaternion.LookRotation(myFwd); }
            bool ko = v.IsKO;
            v.LetGo();
            EndGrab();
            v.grabSafeUntil = GorillaClock.time + 1.2f;
            if (ko) v.Collapse(); else v.PlayIdle();
        }
        /// What the last grab frame worked out (for the grab recorder's log).
        [System.NonSerialized] public string grabNote = "";
        private float climbExitAt = -1f, climbKneel, climbBackDepth, climbTurn;
        private Vector3 climbTop;

        // ----- Big fighter on a small one: up over the head and slammed into the floor -----

        private Vector3 slamFrom, slamLand;
        // scoop under them, press them up, hold them up there, bring them down, hit the floor, done
        private const float SlamScoop = 0.22f, SlamUp = 0.62f, SlamDown = 1.15f, SlamFall = 0.16f, SlamEnd = 2.05f;

        private void StartSlam()
        {
            var v = opponent;
            NextGrab(Grab.Slam, "Idle", 1f);
            anim.Play("Idle", true, 1f);
            if (pose == null || v.pose == null) return;
            // Both hands slide round under their back (once they're on their back, these are underneath them).
            pose.leftFrom = pose.leftAt; pose.rightFrom = pose.rightAt;
            pose.swap = 0f;
            Vector3 f = grabDir, right = Vector3.Cross(Vector3.up, f);
            float hand = 0.035f * scale;
            pose.leftAt = v.pose.Surface(f - right * 0.6f, hand, v.Bone("Spine1"), v.Bone("Spine"));
            pose.rightAt = v.pose.Surface(f + right * 0.6f, hand, v.Bone("Spine1"), v.Bone("Spine"));
            pose.elbowsOut = new Vector3(0.9f, 0f, 0f);
            pose.holding = v.pose;
            // Lands on their back out in front of me, head away from me.
            slamLand = ClampToArena(grabFrom + grabDir * (Radius + v.height * 0.6f));
            slamLand.y = grabFrom.y + 0.2f * v.scale;
        }

        private void Slamming(float t)
        {
            var v = opponent;
            float hit = SlamDown + SlamFall;
            // Bent knees to scoop them up and to drive them down; bent forward over them at the slam.
            IsDucking = t < SlamScoop + 0.06f || (t > SlamDown - 0.04f && t < hit + 0.3f);
            float bend = Mathf.SmoothStep(0f, 1f, (t - SlamDown) / SlamFall) * (1f - Mathf.SmoothStep(0f, 1f, (t - hit - 0.35f) / 0.3f));
            if (body != null) body.rotation = Quaternion.LookRotation(grabDir) * Quaternion.Euler(28f * bend, 0f, 0f);
            if (pose != null)
            {
                pose.swap = Mathf.Clamp01(t / 0.18f);
                pose.holdLeft = pose.holdRight = Mathf.Clamp01(1f - (t - hit) / 0.1f);
            }
            if (v.pose != null) v.pose.holdLeft = v.pose.holdRight = 0.9f * Mathf.Clamp01(1f - t / 0.15f);
            if (v.body != null) v.body.rotation = Quaternion.LookRotation(-grabDir);
            var spine = v.Bone("Spine1") != null ? v.Bone("Spine1") : v.Bone("Hips");
            if (grabStep == 0 && t >= SlamScoop)
            {
                grabStep = 1;
                v.ClearHands();
                v.LieOnBack(0.3f);
                if (v.pose != null) { v.pose.free = true; v.pose.airborne = true; }
                slamFrom = spine != null ? spine.position : v.transform.position + Vector3.up * v.height * 0.5f;
            }
            if (grabStep == 1 && spine != null && v.body != null)
            {
                // Pressed up to arm's length over my head, a shake up there, a last heave higher, then straight down.
                Vector3 top = transform.position + Vector3.up * height * 1.1f;
                Vector3 want;
                if (t < SlamDown)
                {
                    float k = Mathf.SmoothStep(0f, 1f, (t - SlamScoop) / (SlamUp - SlamScoop));
                    float heave = Mathf.SmoothStep(0f, 1f, (t - (SlamDown - 0.22f)) / 0.2f) * 0.22f * scale;
                    float shake = t > SlamUp ? Mathf.Sin(t * 40f) * 0.03f * scale : 0f;
                    want = Vector3.Lerp(slamFrom, top, k) + Vector3.up * (heave + shake);
                }
                else
                {
                    float k = Mathf.Clamp01((t - SlamDown) / SlamFall);
                    want = Vector3.Lerp(top + Vector3.up * 0.22f * scale, slamLand, k * k);
                }
                v.body.position += want - spine.position;
                if (t >= hit)
                {
                    // Floor.
                    grabStep = 2;
                    Vector3 at = new Vector3(v.body.position.x, grabFrom.y, v.body.position.z);
                    v.transform.position = at;
                    v.body.localPosition = Vector3.zero;
                    if (v.pose != null) { v.pose.free = false; v.pose.airborne = false; }
                    GrabHurt(v, throwDamage * 1.3f, fighterId == "gorilla" ? "GORILLA SLAM!" : "POWER SLAM!", slamLand, true);
                    Stomped?.Invoke(this, new Vector3(slamLand.x, grabFrom.y, slamLand.z), true);
                    Hitstop(0.14f);
                }
            }
            if (grabStep == 2 && v.body != null)
            {
                // One bounce off the floor.
                float b = Mathf.Clamp01((t - hit) / 0.32f);
                v.body.localPosition = Vector3.up * Mathf.Sin(b * Mathf.PI) * 0.22f * v.scale;
            }
            if (t < SlamEnd) return;
            IsDucking = false;
            if (v.body != null) v.body.localPosition = Vector3.zero;
            LeaveLying(v);
            EndGrab();
            Knockback(-grabDir, 2f);
        }
    }
}
