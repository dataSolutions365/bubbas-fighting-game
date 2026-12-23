using UnityEngine;

namespace Bubba.Gorilla
{
    /// Metal Zinc's robot specials from the shop:
    ///   Saw Frenzy    (1 bar)  charges, leaps on them, pins them on the floor and saws away, then slams both saws down.
    ///   Frisbee Saws  (2 bars) both saw hands fly off, curve out round them, hit, and boomerang back.
    ///   Gatling Arms  (2 bars) guns fold out of his forearms and spray bullets. Duck or jump to dodge, or block.
    ///   Magnet Pull   (1 bar)  a magnet in his chest yanks them in, straight onto a saw.
    ///   Rocket Stomp  (1 bar)  boot jets blast him up and over, and he slams down on top of them.
    public partial class GorillaFighter
    {
        private static readonly Color ZincPurple = new Color(0.65f, 0.35f, 1f);
        private static readonly Color Sparks = new Color(1f, 0.75f, 0.3f);
        private static readonly Color JetFlame = new Color(1f, 0.55f, 0.15f);

        private static bool IsZincSig(Signature s) =>
            s == Signature.SawFrenzy || s == Signature.FrisbeeSaws || s == Signature.GatlingArms || s == Signature.MagnetPull || s == Signature.RocketStomp;

        private static string ZincName(Signature s) => s switch
        {
            Signature.SawFrenzy => "Saw Frenzy",
            Signature.FrisbeeSaws => "Frisbee Saws",
            Signature.GatlingArms => "Gatling Arms",
            Signature.MagnetPull => "Magnet Pull",
            Signature.RocketStomp => "Rocket Stomp",
            _ => OwnName(s),
        };

        private Transform gunLeft, gunRight;
        private int frisbeesOut;
        private float nextShot;
        private int shotsFired;

        private void StartZinc()
        {
            frisbeesOut = 0;
            shotsFired = 0;
            switch (activeSig)
            {
                case Signature.SawFrenzy:
                    Begin(new GorillaMove(Clip(moves.runClip, moves.walkClip), 1f) { passThrough = true, airFrom = -1f, airTo = 2f });
                    anim.Play(Current.clip, true, 2.8f);
                    break;
                case Signature.FrisbeeSaws:
                    Begin(new GorillaMove(Clip("Hook", "Cross", "Jab"), 0.8f));
                    break;
                case Signature.GatlingArms:
                    Begin(new GorillaMove(Clip("SawGuard", moves.guardClip, moves.block.clip, "Idle"), 1f));
                    anim.Play(Current.clip, true, 1f);
                    Said?.Invoke(this, "GATLING ARMS!");
                    break;
                case Signature.MagnetPull:
                    Begin(new GorillaMove(Clip("Flex", "Taunt", "SawGuard", "Idle"), 1f));
                    anim.Play(Current.clip, false, 1.4f);
                    Said?.Invoke(this, "MAGNET PULL!");
                    break;
                default: // Rocket Stomp
                    Begin(new GorillaMove(Clip("JumpAttack", "MegaDrop", moves.slam.clip), 1f) { passThrough = true, airFrom = -1f, airTo = 2f });
                    anim.Play(Current.clip, false, 0.8f);
                    sigTarget = opponent != null ? opponent.transform.position : transform.position + Forward * 3f;
                    Said?.Invoke(this, "ROCKET STOMP!");
                    break;
            }
            moveDuration = 30f; // each one ends when it says so
        }

        private void RunZinc()
        {
            switch (activeSig)
            {
                case Signature.SawFrenzy: RunSawFrenzy(); break;
                case Signature.FrisbeeSaws: RunFrisbeeSaws(); break;
                case Signature.GatlingArms: RunGatling(); break;
                case Signature.MagnetPull: RunMagnetPull(); break;
                default: RunRocketStomp(); break;
            }
        }

        private void ZincCleanup()
        {
            if (gunLeft != null) Destroy(gunLeft.gameObject);
            if (gunRight != null) Destroy(gunRight.gameObject);
            gunLeft = gunRight = null;
        }

        // ----- Saw Frenzy: charge, leap on them, pin them on the floor and saw away, then a two-saw slam -----

        private const float FrenzyLeap = 0.38f, FrenzyCut = 0.13f;
        private const int FrenzyCuts = 10;

        private void RunSawFrenzy()
        {
            float t = moveElapsed - wildAt;
            if (wildPhase == 0)
            {
                frenzyLaid = false;
                // The charge: flat out at them, saws spinning, and from a couple of steps away he jumps.
                if (GorillaClock.frame % 3 == 0) GorillaSlash.At(Bone("RightHand") != null ? Bone("RightHand").position : ChestOf(this), 0.4f * scale, 1, Sparks);
                if (!RushIn(12f, 1.3f * scale, 1.5f)) return;
                opponent.GetHeld(this, lifted: true);
                wildDir = flat ? Vector3.right * (opponent.transform.position.x < transform.position.x ? -1f : 1f) : ToOpponent;
                superBase = ClampToArena(opponent.transform.position);
                sigStart = transform.position;
                anim.Play(Clip("JumpAttack", "MegaDrop", "Uppercut"), false, 1.2f, true, 0.08f);
                Said?.Invoke(this, "SAW FRENZY!");
                wildPhase = 1;
                wildAt = moveElapsed;
                return;
            }
            Vector3 under = superBase;
            Quaternion facingHim = Quaternion.LookRotation(-wildDir);
            if (wildPhase == 1)
            {
                // The leap: up and onto them, and they go over backwards under him.
                float k = Mathf.Clamp01(t / FrenzyLeap);
                transform.position = ClampToArena(Vector3.Lerp(sigStart, Seat(under), k));
                Lift(Mathf.Sin(k * Mathf.PI) * 0.9f * scale);
                TurnToward(wildDir);
                HoldAt(under, 0f, facingHim);
                if (k >= 0.55f && !frenzyLaid)
                {
                    frenzyLaid = true;
                    if (opponent.pose != null) opponent.pose.free = true;
                    opponent.LieOnBack(0.2f); // the same lying-on-the-back pose the takedown and throws end in
                }
                if (k < 1f) return;
                GorillaSuperFx.Ring(under + Vector3.up * 0.04f, new Color(0.7f, 0.64f, 0.56f), 1.3f * scale, 0.5f);
                WildDamage(2f, ChestOf(opponent));
                Hitstop(0.08f);
                wildPhase = 2;
                wildAt = moveElapsed;
                wildCount = 1;
                return;
            }
            if (wildPhase < 5) HoldAt(under, 0f, facingHim);
            if (wildPhase == 2)
            {
                // Sitting on them, leaning down, the saws going left, right, left, right into them.
                transform.position = ClampToArena(Seat(under));
                Lift(0.08f * scale);
                if (body != null) body.rotation = Quaternion.LookRotation(wildDir) * Quaternion.Euler(18f, 0f, 0f);
                int cut = Mathf.FloorToInt(t / FrenzyCut);
                if (cut >= wildCount && wildCount <= FrenzyCuts)
                {
                    bool right = wildCount % 2 == 0;
                    anim.Play(right ? Clip("HammerSmash", "Cross", "Hook") : Clip("Hook", "Cross", "Jab"), false, 3.2f);
                    anim.Skip(0.2f, keepBlend: true);
                    Vector3 at = ChestOf(opponent) + Vector3.up * 0.05f;
                    GorillaSlash.At(at, 0.9f * scale, 3, Sparks);
                    if (wildCount % 3 == 0) GorillaSuperFx.Flash(at, ZincPurple, 0.5f * scale, 0.1f);
                    WildDamage(1.3f, at);
                }
                if (wildCount <= FrenzyCuts) return;
                // Both saws up over his head...
                anim.Play(Clip("HammerSmash", "PowerPunch", "Cross"), false, 1.1f, true, 0.08f);
                wildPhase = 3;
                wildAt = moveElapsed;
                return;
            }
            if (wildPhase == 3)
            {
                // ...he rises up on them, saws high...
                transform.position = ClampToArena(Seat(under));
                float up = Mathf.Clamp01(t / 0.3f);
                Lift(Mathf.Lerp(0.08f, 0.35f, Mathf.Sin(up * Mathf.PI * 0.5f)) * scale);
                if (body != null) body.rotation = Quaternion.LookRotation(wildDir) * Quaternion.Euler(Mathf.Lerp(18f, -8f, up), 0f, 0f);
                if (t < 0.3f) return;
                // ...and drives both down into them: a big shower of sparks and a shake, and he stays down on them a beat.
                Vector3 slam = ChestOf(opponent);
                GorillaSlash.At(slam, 1.8f * scale, 6, Sparks);
                GorillaSuperFx.Flash(slam, ZincPurple, 1.1f * scale, 0.25f);
                GorillaSuperFx.Ring(under + Vector3.up * 0.04f, new Color(0.7f, 0.64f, 0.56f), 1.8f * scale, 0.5f);
                WildHit?.Invoke(slam, wildCount);
                Hitstop(0.14f);
                opponent.Hitstop(0.14f);
                Lift(0.05f * scale);
                if (body != null) body.rotation = Quaternion.LookRotation(wildDir) * Quaternion.Euler(30f, 0f, 0f);
                wildPhase = 4;
                wildAt = moveElapsed;
                return;
            }
            if (wildPhase == 4)
            {
                if (t < 0.3f) return;
                // Off them with a hop back, and they're left to get up from where they lie (no jump up into a new
                // knockdown, which popped them half up for a moment).
                sigHit = true;
                float dmg = 8f * Strength * power * opponent.damageTakenMul;
                if (opponent.Health - dmg <= 0f) { Finish(8f); wildSpot = Vector3.zero; wildPhase = 5; wildAt = moveElapsed; return; }
                opponent.Health -= dmg;
                GainForHit(opponent, dmg, 0.5f);
                LeaveLying(opponent);
                wildSpot = transform.position;
                wildPhase = 5;
                wildAt = moveElapsed;
                anim.Play(Clip("SawIdle", "Idle"), true, 1f, true, 0.15f);
                return;
            }
            // The hop off: up a little and back to arm's length.
            float off = Mathf.Clamp01(t / 0.25f);
            Vector3 back = under - wildDir * (Gap + 0.15f * scale);
            if (wildSpot != Vector3.zero) transform.position = ClampToArena(Vector3.Lerp(wildSpot, back, off));
            Lift(Mathf.Sin(off * Mathf.PI) * 0.35f * scale);
            if (body != null) body.rotation = Quaternion.LookRotation(wildDir);
            if (t > 0.3f) { Lift(0f); EndWild(); }
        }

        private bool frenzyLaid;

        /// Where he sits on someone lying on their back: over their hips (their feet at 'under', head away from him).
        private Vector3 Seat(Vector3 under)
        {
            var hips = opponent.Bone("Hips");
            Vector3 p = hips != null ? hips.position : under + wildDir * opponent.height * 0.35f;
            p.y = 0f;
            if (flat) p.z = 0f;
            return p - wildDir * 0.05f * scale;
        }

        // ----- Frisbee Saws: both saws fly off, curve round them and come back -----

        private void RunFrisbeeSaws()
        {
            TurnToward(ToOpponent);
            if (wildPhase == 0 && (StrikeLands("RightHand", false) || moveElapsed > 0.35f))
            {
                wildPhase = 1;
                Vector3 target = ChestOf(opponent);
                for (int side = -1; side <= 1; side += 2)
                {
                    var hand = Bone(side < 0 ? "LeftHand" : "RightHand");
                    Vector3 from = hand != null ? hand.position : transform.position + Vector3.up * height * 0.6f;
                    GorillaFrisbeeSaw.Throw(this, hand, from, target, side, scale, () => frisbeesOut--);
                    frisbeesOut++;
                }
                Said?.Invoke(this, "FRISBEE SAWS!");
                wildAt = moveElapsed;
            }
            // Arms out, waiting to catch them.
            if (wildPhase == 1 && frisbeesOut <= 0 && moveElapsed - wildAt > 0.3f) EndWild();
            if (moveElapsed > 3f) EndWild();
        }

        // ----- Gatling Arms: guns fold out of the forearms and spray -----

        private const float GunsOut = 0.3f, Firing = 1.9f, ShotGap = 0.065f;
        // Partway through the burst he laughs at them, eyes on them the whole time.
        private const float LaughFrom = 0.6f, LaughFor = 0.95f;
        /// Metal Zinc laughs while he shoots (the arena plays his robot laugh).
        public event System.Action<GorillaFighter> Laughed;
        private bool laughed;
        private float headTurn; // 0 = not laughing, 1 = laughing

        /// A three-barrel gun that folds out of a forearm. It lives in the world and follows the arm (see AimGun).
        private static Transform MakeGun()
        {
            var root = new GameObject("Gatling gun").transform;
            var steel = new Color(0.35f, 0.36f, 0.42f);
            var dark = new Color(0.12f, 0.12f, 0.15f);
            GorillaThrownProp.MakePart(root, PrimitiveType.Cube, steel, new Vector3(0f, 0f, 0.1f), new Vector3(0.11f, 0.08f, 0.26f), Vector3.zero, 0.8f);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f * Mathf.Deg2Rad;
                Vector3 off = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.025f + new Vector3(0f, 0f, 0.3f);
                GorillaThrownProp.MakePart(root, PrimitiveType.Cylinder, dark, off, new Vector3(0.022f, 0.12f, 0.022f), new Vector3(90f, 0f, 0f), 0.9f);
            }
            GorillaThrownProp.MakePart(root, PrimitiveType.Cylinder, ZincPurple, new Vector3(0f, 0f, 0.2f), new Vector3(0.09f, 0.01f, 0.09f), new Vector3(90f, 0f, 0f), 0.5f);
            root.localScale = Vector3.one * 0.001f;
            return root;
        }

        /// Keep a gun on its forearm, pointing at them, grown to its size (0 = folded away).
        private void AimGun(Transform gun, Transform arm, float grow)
        {
            if (gun == null) return;
            Vector3 at = arm != null ? arm.position : ChestOf(this) + Forward * 0.2f * scale;
            gun.position = at + Vector3.up * 0.04f * scale;
            Vector3 to = ChestOf(opponent) - gun.position;
            if (to.sqrMagnitude > 1e-4f) gun.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
            gun.localScale = Vector3.one * Mathf.Max(0.001f, scale * Mathf.SmoothStep(0f, 1f, grow));
        }

        private void RunGatling()
        {
            float t = moveElapsed;
            TurnToward(ToOpponent);
            var leftArm = Bone("LeftForeArm");
            var rightArm = Bone("RightForeArm");
            if (wildPhase == 0)
            {
                gunLeft = MakeGun();
                gunRight = MakeGun();
                GorillaSuperFx.Flash(ChestOf(this), ZincPurple, 0.5f * scale, 0.2f);
                wildPhase = 1;
                nextShot = GunsOut;
                laughed = false;
            }
            float grow = Mathf.Clamp01(t / GunsOut) * Mathf.Clamp01((GunsOut + Firing + 0.3f - t) / 0.25f);
            AimGun(gunLeft, leftArm, grow);
            AimGun(gunRight, rightArm, grow);
            while (t >= nextShot && t < GunsOut + Firing)
            {
                var gun = shotsFired % 2 == 0 ? gunRight : gunLeft;
                nextShot += ShotGap;
                shotsFired++;
                Fire(gun);
            }
            float laughAt = GunsOut + LaughFrom;
            if (!laughed && t >= laughAt)
            {
                laughed = true;
                Laughed?.Invoke(this);
                Said?.Invoke(this, "HA-HA-HA-HA!");
            }
            if (t > GunsOut + Firing + 0.3f) EndWild();
        }

        /// After the animation: during Gatling Arms his head stays on the one he's shooting, and while he laughs
        /// it tips back on each HA. Called from LateUpdate.
        private void ZincLate()
        {
            bool firing = sigActive && activeSig == Signature.GatlingArms && wildPhase == 1 && opponent != null;
            float t = moveElapsed - GunsOut - LaughFrom;
            bool laughing = firing && t >= 0f && t < LaughFor;
            headTurn = Mathf.MoveTowards(headTurn, laughing ? 1f : 0f, Time.deltaTime * 5f);
            if (!firing && headTurn <= 0f) return;
            var head = Bone("Head");
            if (head == null) return;
            if (pose != null) pose.Settle(); // the body's own touches first (once a frame), then the head on top
            Vector3 face = Forward; face.y = 0f;
            Vector3 atThem = ChestOf(opponent) + Vector3.up * 0.3f * opponent.scale - head.position;
            // He keeps his eyes on the one he's shooting, and tips his head up a little to laugh at them.
            Vector3 look = (atThem.normalized + Vector3.up * 0.25f * headTurn).normalized;
            // Turn the head from where the body faces to where it looks, no more than a neck can.
            var turn = Quaternion.FromToRotation(face.sqrMagnitude > 1e-4f ? face.normalized : look, look);
            turn.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            float weight = firing ? 1f : headTurn;
            head.rotation = Quaternion.AngleAxis(Mathf.Clamp(angle, -75f, 75f) * weight, axis) * head.rotation;
            if (laughing)
            {
                // HA-HA-HA: the head tips back and shakes with each one (about five a second, like the sound).
                float ha = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 5.3f));
                Vector3 side = Vector3.Cross(Vector3.up, look);
                head.rotation = Quaternion.AngleAxis(-14f * ha * headTurn, side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right) * head.rotation;
                var chest = Bone("Spine2");
                if (chest != null) chest.rotation = Quaternion.AngleAxis(-4f * ha * headTurn, side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right) * chest.rotation;
            }
        }

        /// One bullet: a muzzle flash, a tracer and, if it's in line with them, a hit.
        private void Fire(Transform gun)
        {
            if (opponent == null) return;
            Vector3 muzzle = gun != null ? gun.position + gun.forward * 0.36f * scale : ChestOf(this) + Forward * 0.4f * scale;
            Vector3 aim = ChestOf(opponent) + Random.insideUnitSphere * 0.12f * opponent.scale;
            bool dodged = opponent.IsKO || opponent.IsDown || opponent.IsDucking || (opponent.IsAirborne && !opponent.LowJump)
                || (opponent.jumping && !opponent.LowJump) || Distance > 14f * Mathf.Max(1f, scale);
            Vector3 end = dodged ? muzzle + (aim - muzzle).normalized * 14f : aim;
            GorillaSuperFx.Flash(muzzle, new Color(1f, 0.85f, 0.4f), 0.18f * scale, 0.05f);
            GorillaSuperFx.Streak(muzzle, end, new Color(1f, 0.9f, 0.55f, 0.85f), 0.018f * scale, 0.06f);
            if (dodged) return;
            float dealt = opponent.TakeHit(0.8f * Strength * power, false, 0f, transform.position, special: true, force: 2f);
            GainForHit(opponent, dealt, 0.3f);
            if (shotsFired % 3 == 0) GorillaSlash.At(aim, 0.5f * scale, 1, Sparks);
            if (!opponent.lastBlocked && !opponent.IsKO && shotsFired % 4 == 0) opponent.Knockback(ToOpponent, 1.5f);
            sigHit = true;
        }

        // ----- Magnet Pull: the chest magnet yanks them in, onto a saw -----

        private void RunMagnetPull()
        {
            float t = moveElapsed;
            TurnToward(ToOpponent);
            Vector3 chest = ChestOf(this) + Forward * 0.2f * scale;
            if (wildPhase == 0)
            {
                GorillaSuperFx.Flash(chest, ZincPurple, 0.9f * scale, 0.35f);
                if (t < 0.25f) return;
                bool reach = Distance < 7.5f * Mathf.Max(1f, scale) && !opponent.IsKO && !opponent.IsDown && opponent.Seizable
                    && !(opponent.IsAirborne && !opponent.LowJump) && !(opponent.jumping && !opponent.LowJump);
                if (!reach) { Missed(); return; }
                opponent.Daze(0.9f);
                opponent.StopJump();
                wildPhase = 1;
                wildAt = t;
            }
            if (wildPhase == 1)
            {
                float k = t - wildAt;
                // Purple pulses running from him to them, and they slide in, feet dragging.
                if (GorillaClock.frame % 3 == 0) GorillaSuperFx.Ring(chest, ZincPurple, 0.5f * scale, 0.25f, Forward);
                if (GorillaClock.frame % 2 == 0) GorillaSuperFx.Streak(chest, ChestOf(opponent), new Color(0.65f, 0.35f, 1f, 0.5f), 0.03f * scale, 0.08f);
                float want = Gap + 0.25f * scale;
                Vector3 o = opponent.transform.position;
                float d = Distance;
                if (d > want)
                {
                    Vector3 step = -ToOpponent * Mathf.Min(14f * Dt, d - want);
                    o += step; o.y = 0f;
                    opponent.transform.position = ClampToArena(o);
                }
                if (Distance <= want + 0.05f || k > 0.6f)
                {
                    wildPhase = 2;
                    wildAt = t;
                    anim.Play(Clip("Uppercut", "Hook", "Cross"), false, 1.6f);
                }
                return;
            }
            float since = t - wildAt;
            if (!sigHit && since >= 0.15f)
            {
                sigHit = true;
                if (Distance <= Gap + 0.9f * scale && !opponent.IsKO)
                {
                    Vector3 at = ChestOf(opponent);
                    SpecialHit(9f, true, 0.12f);
                    if (!opponent.lastBlocked && !opponent.IsKO) opponent.Knockback(ToOpponent, 7f);
                    GorillaSlash.At(at, 1.3f * scale, 3, Sparks);
                    WildHit?.Invoke(at, 1);
                }
            }
            if (since >= 0.55f) EndWild();
        }

        // ----- Rocket Stomp: boot jets up and over, and down on top of them -----

        private const float StompCrouch = 0.18f, StompRise = 0.45f, StompHang = 0.08f, StompFall = 0.2f, StompHigh = 3f;

        private void RunRocketStomp()
        {
            float t = moveElapsed;
            if (opponent != null && t < StompCrouch + StompRise) sigTarget = opponent.transform.position; // follows them until the top
            Vector3 aim = sigTarget - ToOpponent * Gap * 0.4f; aim.y = 0f;
            if (flat) aim.z = 0f;
            var feet = transform.position + Vector3.up * superLift;
            if (t < StompCrouch)
            {
                TurnToward(ToOpponent);
                if (GorillaClock.frame % 2 == 0) GorillaSuperFx.Puff(transform.position + Vector3.up * 0.05f, new Color(0.6f, 0.58f, 0.55f, 0.6f), 0.5f * scale, 0.3f);
                return;
            }
            if (t < StompCrouch + StompRise + StompHang)
            {
                float k = Mathf.Clamp01((t - StompCrouch) / StompRise);
                if (wildPhase == 0) { wildPhase = 1; sigStart = transform.position; GorillaSuperFx.Flash(feet, JetFlame, 0.9f * scale, 0.2f); }
                Lift(StompHigh * Mathf.Max(1f, scale * 0.8f) * (1f - (1f - k) * (1f - k)));
                transform.position = ClampToArena(Vector3.Lerp(sigStart, aim, Mathf.SmoothStep(0f, 1f, k)));
                Jets(feet);
                return;
            }
            float f = Mathf.Clamp01((t - StompCrouch - StompRise - StompHang) / StompFall);
            if (wildPhase == 1) { wildPhase = 2; anim.Play(Clip("HammerSmash", "JumpSlam", "PowerPunch", Current.clip), false, 1.6f); }
            Lift(StompHigh * Mathf.Max(1f, scale * 0.8f) * (1f - f * f));
            Jets(feet);
            if (f < 1f) return;
            if (wildPhase == 2)
            {
                wildPhase = 3;
                wildAt = t;
                Lift(0f);
                Vector3 at = transform.position; at.y = 0f;
                GorillaSuperFx.Crater(at, 1.3f * scale);
                GorillaSuperFx.Ring(at + Vector3.up * 0.04f, new Color(0.7f, 0.64f, 0.56f), 1.6f * scale, 0.5f);
                GorillaSuperFx.Flash(at + Vector3.up * 0.4f, JetFlame, 0.9f * scale, 0.2f);
                Hitstop(0.1f);
                bool under = Distance <= Gap + 1.1f * scale && !opponent.IsKO && !(opponent.IsAirborne && !opponent.LowJump) && !(opponent.jumping && !opponent.LowJump);
                if (under)
                {
                    sigHit = true;
                    SpecialHit(11f, true, 0.12f);
                    if (!opponent.lastBlocked && !opponent.IsKO) opponent.Knockback(ToOpponent, 6f);
                    WildHit?.Invoke(ChestOf(opponent), 1);
                }
                else Refund();
            }
            if (t - wildAt > 0.35f) EndWild();
        }

        /// Flame out of both boots.
        private void Jets(Vector3 feet)
        {
            for (int i = -1; i <= 1; i += 2)
            {
                var foot = Bone(i < 0 ? "LeftFoot" : "RightFoot");
                Vector3 p = foot != null ? foot.position : feet + Vector3.Cross(Vector3.up, Forward) * 0.15f * i * scale;
                GorillaSuperFx.Streak(p, p + Vector3.down * (0.5f + Random.value * 0.3f) * scale + Random.insideUnitSphere * 0.05f, JetFlame, 0.07f * scale, 0.07f);
            }
        }
    }
}
