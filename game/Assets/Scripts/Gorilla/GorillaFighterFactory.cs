using UnityEngine;

namespace Bubba.Gorilla
{
    /// Megaton's SUPER!, filmed like a movie (its own shots, hard cuts). He grabs them and the arena gives way to his
    /// factory: he slings them onto a conveyor belt and punches the start button; the belt runs them under a giant
    /// hydraulic press that stamps them three times (leaving a glowing MEGATON stamp on their chest); they slide off
    /// the end at his feet; he grabs them by the ankles, whips them up over his head and slams them into the floor,
    /// which cracks and gives way, and they both drop through it and back into the arena, where the fight goes on.
    /// (It replaced Overclock Barrage, which is still here, unused.)
    public partial class GorillaFighter
    {
        /// The glowing MEGATON stamp the press leaves on their chest (it fades a few seconds into the fight). Off: no stamp.
        public static bool FactoryBrandOn = false; // Preston (12-27): the MEGATON brand doesn't look great, leave it out
        /// The press and its three stamps. Off (Preston 12-28: "take out the stamp, everything else looks good"): no press
        /// in the factory, and the belt runs them straight to the end (the movie skips the stamping beat).
        public static bool FactoryPressOn = false;

        // The movie's beats, in game seconds from the moment he gets hold of them.
        private const float FacThrow = 0.15f, FacLand = 0.6f, FacButton = 0.85f, FacBeltOn = 1.05f, FacUnder = 2.2f,
            FacStamp1 = 2.3f, FacStampGap = 0.42f, FacBrandShot = 3.42f, FacBeltOn2 = 4.1f, FacOffEnd = 4.8f, FacGrab = 5.25f, FacSwing = 5.5f,
            FacSlam = 6.0f, FacCrack = 6.15f, FacDrop = 6.8f, FacBack = 7.5f, FacLanded = 8.1f, FacEnd = 8.75f;

        private Vector3 facCentre, facFwd, facSide;
        private Vector3 facBodyScale = Vector3.one;
        private int facShot = -1, facStamps;
        private bool facIn, facThrown, facLandFx, facButtonHit, facButtonFx, facScaled, facSlammed, facDropped, facLandedFx, facBackFx;
        private float facFloorFix; // how far the slammed body is raised so no bone sits under the floor
        private GorillaBrandMark facBrand;

        /// The arena hides and Megaton's factory stands in its place while this is true.
        public bool InFactory => facIn;
        public Vector3 FactoryCentre => facCentre;
        public Vector3 FactoryForward => facFwd;

        private Vector3 Fac(float x, float y, float z) => GorillaFactory.At(facCentre, facFwd, new Vector3(x, y, z));
        private Vector3 FacDir(float x, float z) { var d = Fac(x, 0f, z) - Fac(0f, 0f, 0f); d.y = 0f; return d.normalized; }

        private void RunFactorySuper()
        {
            if (ShowingOff()) { KeepDown(); return; }
            float t = moveElapsed - wildAt;
            if (!FactoryPressOn && t >= FacUnder) t += FacBeltOn2 - FacUnder; // no press: straight on from the ride to the end of the belt
            float S = Mathf.Max(0.8f, opponent.height / 1.95f); // their size: where they lie on the belt
            if (Fresh2())
            {
                facCentre = superBase; facFwd = wildDir; facFwd.y = 0f;
                if (facFwd.sqrMagnitude < 1e-4f) facFwd = Forward;
                facFwd.Normalize();
                facIn = true; facShot = -1; facStamps = 0;
                // The arena's backdrop (the castle...) is the way the fight camera looks: the landing shot looks that way.
                facSide = Vector3.Cross(Vector3.up, facFwd);
                var fightCam = Camera.main;
                if (fightCam != null && Vector3.Dot(fightCam.transform.forward, facSide) < 0f) facSide = -facSide;
                facThrown = facLandFx = facButtonHit = facButtonFx = facSlammed = facDropped = facLandedFx = facBackFx = false;
                facFloorFix = 0f;
                facBodyScale = opponent.body != null ? opponent.body.localScale : Vector3.one;
                facScaled = true;
                Said?.Invoke(this, "WELCOME TO MY FACTORY!");
                anim.Play(Clip("PowerHook", "PowerJabCross", "Idle"), false, 1.1f);
                Arms.Steam(2f, 1.6f);
            }
            var f = GorillaFactory.Current;
            Vector3 px = FacDir(1f, 0f), pz = FacDir(0f, 1f);
            float beltY = GorillaFactory.BeltTop;

            // ----- Megaton -----
            if (t < FacOffEnd)
            {
                // By the start of the belt: slings them on, then punches the big red button.
                Vector3 me = Fac(-6.2f, 0f, 0.7f);
                transform.position = new Vector3(me.x, transform.position.y, me.z);
                Lift(0f);
                if (body != null) body.rotation = Quaternion.LookRotation(t < FacButton - 0.15f ? pz : -px);
                if (t >= FacButton - 0.15f && !facButtonHit)
                {
                    facButtonHit = true;
                    anim.Play(Clip("PowerJabCross", "JabCross", "PowerHook"), false, 1.6f);
                }
                if (t >= FacButton && !facButtonFx)
                {
                    facButtonFx = true;
                    GorillaSuperFx.Flash(Fac(-7.3f, 1.15f, 0.7f), new Color(1f, 0.2f, 0.1f), 0.6f, 0.2f);
                    SuperImpact?.Invoke(this, Fac(-7.3f, 0f, 0.7f), 0.3f, GorillaMegatonArms.Molten);
                }
            }
            else if (t < FacDrop)
            {
                // Waiting where the belt ends, then the ankle grab, the whip up and over, and the slam.
                Vector3 me = Fac(7.5f, 0f, 2.5f);
                transform.position = new Vector3(me.x, transform.position.y, me.z);
                Lift(0f);
                float turn = Mathf.Clamp01((t - FacSwing) / (FacSlam - FacSwing));
                Quaternion from = Quaternion.LookRotation(-px), to = Quaternion.LookRotation(px);
                if (body != null) body.rotation = t < FacSwing ? from : Quaternion.Slerp(from, to, turn * turn * (3f - 2f * turn));
                if (t >= FacGrab && anim.CurrentClip != Clip("SurpriseUppercut", "PowerHook") && t < FacSwing) anim.Play(Clip("SurpriseUppercut", "PowerHook"), false, 1f);
                if (t >= FacSwing + 0.2f && t < FacSlam && anim.CurrentClip != Clip("JumpAttack", "PowerHook")) anim.Play(Clip("JumpAttack", "PowerHook"), false, 1.8f);
            }
            else
            {
                // Down through the floor with them, and out of the sky into the arena.
                Vector3 me = t < FacBack ? Fac(7.5f, 0f, 2.5f) : ClampToArena(facCentre - facFwd * 1.3f);
                transform.position = new Vector3(me.x, transform.position.y, me.z);
                float y = t < FacBack ? -FallDist(t - FacDrop) : 9f * (1f - Smooth01((t - FacBack) / (FacLanded - FacBack), 2f));
                Lift(Mathf.Max(t < FacBack ? -20f : 0f, y));
                if (body != null && t >= FacBack) body.rotation = Quaternion.LookRotation(facFwd);
                if (t >= FacLanded && !facLandedFx)
                {
                    facLandedFx = true;
                    anim.Play(Clip("RoarMutant", "Flex", "Taunt", "Idle"), false, 1f);
                    Arms.Steam(2.5f, 1.8f);
                }
            }

            // ----- the factory -----
            if (f != null)
            {
                // The belt: on after the button; stops under the press; on again to the end; off.
                f.beltSpeed = t < FacBeltOn ? 0f : t < FacUnder ? 4.6f : t < FacBeltOn2 ? 0f : t < FacOffEnd ? 5.5f : 0f;
                // The press: three quick stamps.
                f.pressY = GorillaFactory.PressUp;
                for (int i = 0; i < 3; i++)
                {
                    float s0 = FacStamp1 + i * FacStampGap, r = t - s0;
                    if (r < -0.12f || r > 0.35f) continue;
                    float low = beltY + 0.34f * S;
                    float y = r < 0f ? Mathf.Lerp(GorillaFactory.PressUp, GorillaFactory.PressUp + 0.25f, Mathf.Clamp01((r + 0.12f) / 0.12f)) // a little lift first
                            : r < 0.07f ? Mathf.Lerp(GorillaFactory.PressUp + 0.25f, low, (r / 0.07f) * (r / 0.07f))
                            : r < 0.13f ? low
                            : Mathf.Lerp(low, GorillaFactory.PressUp, Smooth01((r - 0.13f) / 0.22f, 1f));
                    f.pressY = y;
                }
                f.crack = Mathf.Clamp01((t - FacCrack) / (FacDrop - FacCrack));
                f.drop = Mathf.Clamp01((t - FacDrop) / 0.8f);
            }
            if (t >= FacDrop && !facDropped)
            {
                facDropped = true;
                JoustDust(Fac(GorillaFactory.HoleX, 0f, GorillaFactory.HoleZ), 1.7f);
                GorillaSuperFx.Crater(Fac(GorillaFactory.HoleX, 0f, GorillaFactory.HoleZ), 2.4f);
                SuperImpact?.Invoke(this, Fac(GorillaFactory.HoleX, 0f, GorillaFactory.HoleZ), 1.6f, GorillaMegatonArms.Molten);
            }
            // The stamps landing.
            int stamp = Mathf.Clamp(Mathf.FloorToInt((t - FacStamp1 - 0.07f) / FacStampGap) + 1, 0, 3);
            if (t >= FacStamp1 + 0.07f && stamp > facStamps)
            {
                facStamps = stamp;
                Vector3 chest = Fac(0f, beltY + 0.3f * S, GorillaFactory.BeltZ);
                WildDamage(3f, chest);
                GorillaSuperFx.Flash(chest, new Color(1f, 0.75f, 0.3f), 1.4f, 0.22f);
                GorillaSlash.At(chest, 1.3f * scale, 4, new Color(1f, 0.8f, 0.35f));
                for (int i = 0; i < 4; i++)
                    GorillaSuperFx.Puff(Fac(Random.Range(-1f, 1f), beltY + 0.3f, GorillaFactory.BeltZ + (i % 2 == 0 ? -1.2f : 1.2f)), new Color(0.9f, 0.9f, 0.92f, 0.5f), 0.8f, 0.9f);
                SuperImpact?.Invoke(this, chest, 0.9f, GorillaMegatonArms.Molten);
                Hitstop(0.06f);
                if (FactoryBrandOn && facBrand == null) facBrand = GorillaBrandMark.On(opponent);
                if (facBrand != null) facBrand.Heat();
            }

            // ----- them -----
            FactoryVictim(t, S, px, pz, beltY);

            // ----- the shots -----
            FactoryShots(t, S);

            // Back to the arena once they've dropped through.
            if (t >= FacBack && facIn)
            {
                facIn = false;
                Said?.Invoke(this, "MEGATON!");
            }
            if (t < FacEnd) return;
            if (opponent.body != null) opponent.body.localScale = facBodyScale;
            facScaled = false;
            if (facBrand != null) facBrand.Cool(3f);
            facBrand = null;
            HasSuperShot = false;
            Finish(15f);
            KeepDown();
        }

        private static float Smooth01(float k, float power)
        {
            k = Mathf.Clamp01(k);
            return power >= 2f ? k * k : k * k * (3f - 2f * k);
        }

        private static float FallDist(float r) => r <= 0f ? 0f : Mathf.Max(0f, r - 0.05f) * Mathf.Max(0f, r - 0.05f) * 14f;

        /// Where they are: flung onto the belt, carried along on their back, stamped flat, off the end, swung by the
        /// ankles, slammed, dropped through the floor and out of the arena's sky.
        private void FactoryVictim(float t, float S, Vector3 px, Vector3 pz, float beltY)
        {
            var o = opponent;
            Vector3 feet; float y; Quaternion rot;
            // Lying on their back with their feet toward +X (the belt's way): the knock-down clip lays them down.
            Quaternion lying = Quaternion.LookRotation(px);
            float footOnBelt(float tt)
            {
                // Where their feet are along the belt.
                float x0 = -5.2f, xu = 0.85f * S, xe = GorillaFactory.BeltTo + 0.2f;
                if (tt < FacBeltOn) return x0;
                if (tt < FacUnder) return Mathf.Lerp(x0, xu, Smooth01((tt - FacBeltOn) / (FacUnder - FacBeltOn), 1f));
                if (tt < FacBeltOn2) return xu;
                return Mathf.Lerp(xu, xe, Mathf.Clamp01((tt - FacBeltOn2) / (FacOffEnd - FacBeltOn2)));
            }
            if (t < FacLand)
            {
                // Slung through the air onto the start of the belt.
                float k = Mathf.Clamp01((t - FacThrow) / (FacLand - FacThrow));
                Vector3 a = Fac(-6.2f, 1.1f, 1.5f), b = Fac(-5.2f, beltY, GorillaFactory.BeltZ);
                feet = Vector3.Lerp(a, b, k); y = Mathf.Lerp(a.y, b.y, k) + 4f * 1.1f * k * (1f - k);
                rot = Quaternion.LookRotation(-pz) * Quaternion.Euler(-k * 200f, 0f, 0f);
                if (!facThrown && t >= FacThrow) { facThrown = true; o.anim.Play(o.anim.Has("Thrown") ? "Thrown" : "HitHead", false, 1f); }
                Place(feet, y, rot);
                return;
            }
            if (!facLandFx)
            {
                facLandFx = true;
                LieFlat(o);
                Vector3 at = Fac(-4.6f, beltY, GorillaFactory.BeltZ);
                GorillaSuperFx.Puff(at, new Color(0.6f, 0.6f, 0.62f, 0.45f), 0.9f, 0.7f);
                SuperImpact?.Invoke(this, at, 0.6f, GorillaMegatonArms.Molten);
                WildDamage(2f, at);
            }
            if (t < FacOffEnd)
            {
                float x = footOnBelt(t);
                feet = Fac(x, 0f, GorillaFactory.BeltZ);
                // Squashed flat by each stamp, springing back up after.
                float squash = 1f;
                for (int i = 0; i < 3; i++)
                {
                    float r = t - (FacStamp1 + i * FacStampGap + 0.07f);
                    if (r >= 0f && r < 0.45f) squash = Mathf.Min(squash, r < 0.06f ? 0.42f : Mathf.Lerp(0.42f, 1f, 1f - Mathf.Exp(-(r - 0.06f) * 9f)) + Mathf.Sin((r - 0.06f) * 30f) * 0.06f * Mathf.Exp(-(r - 0.06f) * 6f));
                }
                if (o.body != null) o.body.localScale = new Vector3(facBodyScale.x, facBodyScale.y * Mathf.Max(0.35f, squash), facBodyScale.z);
                Place(feet, beltY, lying);
                return;
            }
            if (o.body != null) o.body.localScale = facBodyScale;
            if (t < FacGrab)
            {
                // Off the end of the belt, down the chute and onto the floor at his feet.
                float k = Mathf.Clamp01((t - FacOffEnd) / (FacGrab - FacOffEnd - 0.1f));
                float x = Mathf.Lerp(GorillaFactory.BeltTo + 0.2f, 6.55f, k);
                feet = Fac(x, 0f, GorillaFactory.BeltZ);
                Place(feet, Mathf.Lerp(beltY, 0f, Mathf.Clamp01(k * 1.4f)), lying);
                return;
            }
            // Held by the ankles: pivot at his hands, their body pointing away from it. phi = the body's angle from the
            // floor in the X-up plane (180 = lying back along the floor toward the belt; 90 = straight up; 0 = forward).
            if (o.anim.CurrentClip != (o.anim.Has("Thrown") ? "Thrown" : "HitHead") && t < FacSlam) o.anim.Play(o.anim.Has("Thrown") ? "Thrown" : "HitHead", true, 0.7f);
            Vector3 pivot; float phi;
            if (t < FacSwing)
            {
                float k = Smooth01((t - FacGrab) / (FacSwing - FacGrab), 1f);
                pivot = new Vector3(Mathf.Lerp(6.55f, 6.85f, k), Mathf.Lerp(0.15f, 1.15f, k), 0f);
                phi = Mathf.Lerp(180f, 205f, k);
            }
            else if (t < FacSlam)
            {
                // The whip: slow off the floor, fastest at the end.
                float k = Mathf.Clamp01((t - FacSwing) / (FacSlam - FacSwing));
                float e = k * k;
                float arc = Mathf.Lerp(Mathf.PI, 0f, k); // the hands go up over his head and down the far side
                pivot = new Vector3(7.5f + Mathf.Cos(arc) * 0.65f, 1.15f + Mathf.Sin(arc) * 1.5f, 0f);
                phi = Mathf.Lerp(205f, -18f, e);
            }
            else
            {
                // On the floor, face down, where he slammed them.
                float k = Mathf.Clamp01((t - FacSlam) / 0.25f);
                // Raised as far as the pose needs (v19: the swing clip's bent body put head and chest under the floor),
                // from where the bones were last frame, until the floor falls away.
                if (t < FacDrop)
                {
                    float low = float.MaxValue;
                    foreach (var b in new[] { "Head", "Neck", "Spine2", "Spine1", "Spine", "Hips", "LeftHand", "RightHand" })
                    {
                        var bone = o.Bone(b);
                        if (bone != null) low = Mathf.Min(low, bone.position.y);
                    }
                    if (low < 0.1f && low > -2f) facFloorFix = Mathf.Min(0.8f, facFloorFix + (0.1f - low));
                }
                pivot = new Vector3(8.15f, Mathf.Lerp(1.15f, 0.2f, k) + facFloorFix, 0f);
                phi = Mathf.Lerp(-18f, 0f, k);
            }
            if (t >= FacSlam && !facSlammed)
            {
                facSlammed = true;
                Vector3 at = Fac(8.15f + 0.9f * S, 0f, GorillaFactory.BeltZ);
                WildDamage(6f, at + Vector3.up * 0.3f);
                GorillaSuperFx.Crater(at, 2.2f);
                GorillaSuperFx.Flash(at + Vector3.up * 0.4f, GorillaMegatonArms.Molten, 2f, 0.3f);
                for (int i = 0; i < 10; i++)
                    GorillaSuperFx.Puff(at + Quaternion.Euler(0f, i * 36f, 0f) * pz * Random.Range(0.5f, 1.4f) + Vector3.up * 0.3f, new Color(0.55f, 0.53f, 0.5f, 0.55f), Random.Range(0.9f, 1.4f), Random.Range(0.9f, 1.3f));
                SuperImpact?.Invoke(this, at, 2.6f, GorillaMegatonArms.Molten);
                SuperSlowMo?.Invoke(0.3f, 0.4f);
                Hitstop(0.12f);
                Said?.Invoke(this, "FLOOR'S OUT!");
            }
            float ang = phi * Mathf.Deg2Rad;
            Vector3 along = px * Mathf.Cos(ang) + Vector3.up * Mathf.Sin(ang);   // feet -> head
            Vector3 face = px * Mathf.Sin(ang) - Vector3.up * Mathf.Cos(ang);    // (lying back along the floor: face up)
            Vector3 p = Fac(pivot.x, 0f, GorillaFactory.BeltZ);
            y = pivot.y;
            if (t >= FacDrop)
            {
                // Down through the broken floor... and out of the arena's sky.
                if (t < FacBack) y -= FallDist(t - FacDrop);
                else
                {
                    p = ClampToArena(facCentre + facFwd * 0.6f);
                    y = 9.5f * (1f - Smooth01((t - FacBack) / (FacLanded - FacBack), 2f));
                    along = Vector3.Slerp(along, -facFwd, Mathf.Clamp01((t - FacBack) / 0.4f));
                    face = Vector3.up;
                    if (t >= FacLanded && !facBackFx)
                    {
                        facBackFx = true;
                        Impact(p, 2.4f);
                        LieFlat(o);
                    }
                    if (t >= FacLanded) { Place(p, 0f, Quaternion.LookRotation(facFwd)); return; }
                }
            }
            Place(p, y, Quaternion.LookRotation(face, along));
        }

        /// Them, with their feet at `feet` (ground point), lifted y metres, turned by rot. No arena clamp: they're in the factory.
        private void Place(Vector3 feet, float y, Quaternion rot)
        {
            feet.y = y;
            opponent.transform.position = feet;
            if (opponent.body != null) { opponent.body.rotation = rot; opponent.body.localPosition = Vector3.zero; }
        }

        private void FactoryShots(float t, float S)
        {
            float bz = GorillaFactory.BeltZ, by = GorillaFactory.BeltTop;
            if (t < FacBeltOn)
                FacShot(1, Fac(-1.6f, 3.0f, -5.2f), Fac(-5.4f, 1.1f, 1.8f), 50f); // the hall: him, the belt, the press beyond
            else if (t < FacUnder)
            {
                // Riding the belt toward the press, from beside it.
                float x = Mathf.Lerp(-5.2f, 0.85f * S, Smooth01((t - FacBeltOn) / (FacUnder - FacBeltOn), 1f));
                FacShot(2, Fac(x - 3.2f, 2.0f, bz - 2.9f), Fac(x + 0.6f, by + 0.5f, bz), 46f);
            }
            else if (t < (FactoryBrandOn ? FacBrandShot : FacBeltOn2))
                FacShot(3, Fac(-2.2f, 2.4f, bz - 4.8f), Fac(0f, 1.7f, bz), 44f); // the press, clear of its columns: stamp, stamp, stamp
            else if (t < FacBeltOn2)
                BrandShot(); // close on the chest: MEGATON
            else if (t < FacGrab)
                FacShot(5, Fac(2.8f, 1.7f, bz - 4.6f), Fac(6.6f, 0.9f, bz), 46f); // off the end, at his feet
            else if (t < FacSlam)
                FacShot(6, Fac(7.6f, 2.4f, bz - 7.4f), Fac(7.6f, 1.9f, bz), 52f); // side on: the grab, the whip over his head
            else if (t < FacDrop)
                FacShot(7, Fac(4.9f, 0.55f, bz - 2.2f), Fac(8.6f, 0.4f, bz), 50f); // low: the slam, the cracks
            else if (t < FacBack)
                FacShot(8, Fac(7.4f, 7.5f, bz - 1.6f), Fac(7.4f, -4f, bz), 55f); // from above: down they go
            else
            {
                // The arena, from low: out of the sky they come.
                Vector3 mid = ClampToArena(facCentre);
                FacShot(9, mid - facSide * 7.5f + Vector3.up * 1.3f, mid + facSide * 2f + Vector3.up * 2.6f, 54f);
            }
        }

        /// Close over their chest, from the feet end, so the stamp reads the right way up.
        private void BrandShot()
        {
            var chest = opponent.Bone("Spine2") ?? opponent.Bone("Spine1");
            var neck = opponent.Bone("Neck"); var hips = opponent.Bone("Hips");
            if (chest == null || neck == null || hips == null) { FacShot(4, Fac(2.3f, 2.5f, GorillaFactory.BeltZ), Fac(0f, GorillaFactory.BeltTop + 0.25f, GorillaFactory.BeltZ), 38f); return; }
            Vector3 up = (neck.position - hips.position).normalized;
            Vector3 la = (opponent.Bone("LeftArm") ?? chest).position, ra = (opponent.Bone("RightArm") ?? chest).position;
            Vector3 front = Vector3.Cross(ra - la, up);
            if (front.sqrMagnitude < 1e-6f || front.y < 0f) front = Vector3.up; else front.Normalize();
            float S = opponent.height / 1.95f;
            Vector3 at = chest.position + front * 0.1f * S;
            FacShot(4, at + front * 1.45f * S - up * 0.12f * S, at, 30f); // (nearly straight down on it: from the feet end a shoulder plate got in front)
        }

        private void FacShot(int id, Vector3 pos, Vector3 look, float fov)
        {
            if (id != facShot) { facShot = id; MovieShotId++; }
            HasSuperShot = true;
            SuperShotPos = pos; SuperShotLook = look; SuperShotFov = fov;
            SuperFocus = look;
        }

        private void FactoryCleanup()
        {
            facIn = false;
            if (facScaled && opponent != null && opponent.body != null) opponent.body.localScale = facBodyScale;
            facScaled = false;
            if (facBrand != null) facBrand.Cool(3f);
            facBrand = null;
        }
    }
}
