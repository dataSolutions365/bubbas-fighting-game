using UnityEngine;

namespace Bubba.Gorilla
{
    /// Metal Zinc's robot specials from the shop:
    ///   Saw Frenzy    (1 bar)  both saws spin up and he rips into them, ten slashes, then a rising cut.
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
            _ => "",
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
                    anim.Play(Current.clip, true, 2.6f);
                    Said?.Invoke(this, "SAW FRENZY!");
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

        // ----- Saw Frenzy: run in, hold them, ten saw slashes, a rising cut -----

        private void RunSawFrenzy()
        {
            const int hits = 10;
            const float gapTime = 0.1f;
            float t = moveElapsed;
            if (wildPhase == 0)
            {
                if (!RushIn(11f, 0.25f, 1.2f)) return;
                opponent.GetHeld(this, lifted: false);
                transform.position = ClampToArena(opponent.transform.position - ToOpponent * (Gap + 0.3f));
                wildPhase = 1;
                wildAt = t;
            }
            if (wildPhase == 1)
            {
                TurnToward(ToOpponent);
                if (t < wildAt + wildCount * gapTime) return;
                if (wildCount >= hits)
                {
                    wildPhase = 2;
                    wildAt = t;
                    anim.Play(Clip("Uppercut", "Cross"), false, 1.7f);
                    return;
                }
                anim.Play(Punches[wildCount % Punches.Length], false, 3.4f);
                anim.Skip(0.12f, keepBlend: true);
                opponent.anim.Play(wildCount % 3 == 0 ? "HitHead" : wildCount % 3 == 1 ? "HitStomach" : "HitRib", false, 2f);
                Vector3 at = ChestOf(opponent) - ToOpponent * opponent.Radius * 0.6f;
                GorillaSlash.At(at, 0.9f * scale, 2, Sparks);
                WildDamage(1.3f, at);
                return;
            }
            float p = (t - wildAt) / Mathf.Max(0.05f, anim.Duration(Clip("Uppercut", "Cross"), 1.7f));
            if (p >= 0.3f && opponent.heldBy == this)
            {
                opponent.LetGo();
                Vector3 at = ChestOf(opponent);
                SpecialHit(7f, true, 0.12f);
                if (!opponent.IsKO) opponent.Knockback(ToOpponent, 6f);
                GorillaSlash.At(at, 1.4f * scale, 4, Sparks);
                GorillaSuperFx.Flash(at, ZincPurple, 0.8f * scale);
            }
            if (p >= 0.9f) EndWild();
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
        // Partway through the burst he turns his head to the player (the camera) and laughs, then back to them.
        private const float LaughFrom = 0.6f, LaughFor = 0.95f;
        /// Metal Zinc laughs while he shoots (the arena plays his robot laugh).
        public event System.Action<GorillaFighter> Laughed;
        private bool laughed;
        private float headTurn; // 0 = looking at them, 1 = at the camera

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

        /// After the animation: during Gatling Arms his head stays on them, swings round to the camera to laugh
        /// (tipping back on each HA), and back to them. Called from LateUpdate.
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
            var c = Camera.main;
            Vector3 atCam = c != null ? c.transform.position - head.position : atThem;
            Vector3 look = Vector3.Slerp(atThem.normalized, atCam.normalized, headTurn);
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
                if (Time.frameCount % 3 == 0) GorillaSuperFx.Ring(chest, ZincPurple, 0.5f * scale, 0.25f, Forward);
                if (Time.frameCount % 2 == 0) GorillaSuperFx.Streak(chest, ChestOf(opponent), new Color(0.65f, 0.35f, 1f, 0.5f), 0.03f * scale, 0.08f);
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
                if (Time.frameCount % 2 == 0) GorillaSuperFx.Puff(transform.position + Vector3.up * 0.05f, new Color(0.6f, 0.58f, 0.55f, 0.6f), 0.5f * scale, 0.3f);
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
