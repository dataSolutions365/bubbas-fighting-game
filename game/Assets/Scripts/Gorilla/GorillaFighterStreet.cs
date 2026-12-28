using UnityEngine;

namespace Bubba.Gorilla
{
    /// Jacke's SUPER! "Street Justice" (Preston 12-27: a super-strong mob boss, a 1920s movie street; first version),
    /// filmed like a movie (its own shots, hard cuts). One punch sends them flying out of the arena... and bursting
    /// through the brick wall of a shop onto a 1920s street at night. Jacke steps out through the hole after them,
    /// straightens his tie, tears a gas lamp out of the pavement and bats them across the street into a parked
    /// gangster car. He tosses the lamp, lifts the whole car over his head and brings it down on them; it bounces off
    /// and rolls over onto its side. Then he grabs them and hurls them back through the hole, and they come crashing
    /// back into the arena, where the fight goes on. (It replaced Canopy Crash, which is still here, unused.)
    public partial class GorillaFighter
    {
        private const float StPunch = 0.3f, StIn = 0.75f, StBurst = 0.8f, StLand = 1.35f, StOut = 1.45f, StTie = 2.0f,
            StAtLamp = 2.55f, StRip = 2.65f, StRipped = 3.2f, StSwingFrom = 3.25f, StAtSwing = 3.7f, StBat = 3.95f, StCar = 4.4f,
            StWalk = 4.6f, StAtCar = 5.25f, StLift = 5.3f, StLifted = 6.05f, StSlam = 6.35f, StSlammed = 6.6f, StFlip = 7.2f,
            StGrab = 7.45f, StHurl = 7.85f, StGone = 8.25f, StBack = 8.3f, StLanded = 8.75f, StEnd = 9.3f;

        private Vector3 stCentre, stFwd, stArenaSide;
        private int stShot = -1;
        private bool stIn, stPunched, stBurst, stLanded, stTie, stRipped, stBatted, stCarHit, stLampDropped, stLiftAnim, stSlammed, stHurled, stBackFx;
        private Vector3 stLampDrop, stVictimFrom;
        private Quaternion stLampRot;
        private float stCarRock;

        /// The arena hides and the 1920s street stands in its place while this is true.
        public bool InStreet => stIn;
        public Vector3 StreetCentre => stCentre;
        public Vector3 StreetForward => stFwd;

        private Vector3 St(float x, float y, float z) => GorillaStreet.At(stCentre, stFwd, new Vector3(x, y, z));
        private Vector3 StDir(float x, float z) { var d = St(x, 0f, z) - St(0f, 0f, 0f); d.y = 0f; return d.sqrMagnitude > 1e-6f ? d.normalized : Forward; }

        // Where everyone stands in the street (its own frame: X along the street, +Z toward the far row of shops).
        private static readonly Vector3 StVictimSpot = new Vector3(1.4f, 0f, 0.6f);
        private static readonly Vector3 StLampStand = new Vector3(GorillaStreet.LampX + 0.2f, 0f, GorillaStreet.LampZ - 1.05f);
        private static readonly Vector3 StSwingSpot = new Vector3(-0.6f, 0f, 1.05f);
        private static readonly Vector3 StCarSide = new Vector3(GorillaStreet.CarX - 0.4f, 0f, GorillaStreet.CarZ - 1.55f); // where they hit the car (1.15 put a big one half inside the real car)
        private static readonly Vector3 StLying = new Vector3(GorillaStreet.CarX - 0.9f, 0f, GorillaStreet.CarZ - 2.15f);  // where they end up lying
        private static readonly Vector3 StLiftSpot = new Vector3(GorillaStreet.CarX + 2.1f, 0f, GorillaStreet.CarZ - 1.3f);

        private void RunStreetSuper()
        {
            if (ShowingOff()) { KeepDown(); return; }
            float t = moveElapsed - wildAt;
            var o = opponent;
            if (Fresh2())
            {
                // The street lies the way the fight camera looks (its far row of shops faces the camera).
                stCentre = superBase;
                var cam = Camera.main;
                Vector3 cf = cam != null ? cam.transform.forward : Forward; cf.y = 0f;
                stFwd = cf.sqrMagnitude > 1e-4f ? cf.normalized : Forward;
                stArenaSide = Vector3.Cross(Vector3.up, stFwd);
                stIn = false; stShot = -1; stCarRock = 0f;
                stPunched = stBurst = stLanded = stTie = stRipped = stBatted = stCarHit = stLampDropped = stLiftAnim = stSlammed = stHurled = stBackFx = false;
                stVictimFrom = o.transform.position;
                Holster();
                Said?.Invoke(this, "YOU'RE GONNA SLEEP WITH THE FISHES!");
                anim.Play(Clip("PowerPunch", "Cross", "Hook"), false, 1f);
            }
            var street = GorillaStreet.Current;

            // ----- in the arena: one punch, out through the wall -----
            if (t < StIn)
            {
                Vector3 toThem = stVictimFrom - transform.position; toThem.y = 0f;
                toThem = toThem.sqrMagnitude > 1e-4f ? toThem.normalized : Forward;
                if (body != null) body.rotation = Quaternion.LookRotation(toThem);
                if (t >= StPunch && !stPunched)
                {
                    stPunched = true;
                    Vector3 at = o.transform.position + Vector3.up * o.height * 0.6f;
                    WildDamage(4f, at);
                    GorillaSuperFx.Flash(at, Color.white, 2.2f, 0.25f);
                    GorillaSlash.At(at, 1.6f * scale, 4, new Color(1f, 0.85f, 0.5f));
                    SuperImpact?.Invoke(this, at, 1.2f, new Color(1f, 0.85f, 0.5f));
                    Hitstop(0.08f);
                    o.anim.Play(o.anim.Has("Thrown") ? "Thrown" : "HitHead", false, 1.2f);
                }
                if (stPunched)
                {
                    // Off they go, fast and low, out of the arena.
                    float u = t - StPunch;
                    StPlace(stVictimFrom + stFwd * 26f * u + Vector3.up * (0.6f + 2f * u), Quaternion.LookRotation(-stFwd) * Quaternion.Euler(-30f - 400f * u, 0f, 0f));
                }
                StShot(1, transform.position - toThem * 3.2f * scale + stArenaSide * 1.4f * scale + Vector3.up * 1.9f * scale, transform.position + toThem * 2f * scale + Vector3.up * 1.4f * scale, 48f);
                return;
            }
            stIn = t < StBack;

            // ----- in the street -----
            if (t < StBack)
            {
                StJacke(t);
                StVictim(t, o, street);
                StProps(t, street);
                StShots(t);
                return;
            }

            // ----- back in the arena: they come crashing in, and he strolls back in after them -----
            Vector3 land = ClampToArena(stCentre + stFwd * 1.2f);
            Vector3 me = ClampToArena(stCentre - stFwd * 1.4f);
            transform.position = new Vector3(me.x, transform.position.y, me.z);
            Lift(0f);
            if (body != null) body.rotation = Quaternion.LookRotation((land - me).sqrMagnitude > 1e-4f ? (land - me).normalized : stFwd);
            if (t < StLanded)
            {
                float k = Mathf.Clamp01((t - StBack) / (StLanded - StBack));
                Vector3 from = land - stFwd * 9f;
                StPlace(Vector3.Lerp(from, land, k) + Vector3.up * (2.2f * (1f - k) + 2f * k * (1f - k)), Quaternion.LookRotation(stFwd) * Quaternion.Euler(-60f - 300f * k, 0f, 0f));
            }
            else
            {
                if (!stBackFx)
                {
                    stBackFx = true;
                    Impact(land, 2.2f);
                    LieFlat(o);
                    anim.Play(Clip("Taunt", "Flex", "Idle"), false, 1f);
                    Said?.Invoke(this, "NOTHIN' PERSONAL.");
                }
                StPlace(land, Quaternion.LookRotation(stFwd));
            }
            StShot(9, land - stArenaSide * 7.5f - stFwd * 2f + Vector3.up * 1.4f, Vector3.Lerp(land, me, 0.35f) + Vector3.up * 1.2f, 50f);
            if (t < StEnd) return;
            HasSuperShot = false;
            Finish(10f);
            KeepDown();
        }

        /// Them, with their feet at `feet` (its y is how high), turned by rot. No arena clamp: they may be in the street.
        private void StPlace(Vector3 feet, Quaternion rot)
        {
            opponent.transform.position = feet;
            if (opponent.body != null) { opponent.body.rotation = rot; opponent.body.localPosition = Vector3.zero; }
        }

        private void StFace(Vector3 dir)
        {
            dir.y = 0f;
            if (body != null && dir.sqrMagnitude > 1e-4f) body.rotation = Quaternion.LookRotation(dir.normalized);
        }

        private void StAt(Vector3 local)
        {
            Vector3 p = St(local.x, 0f, local.z);
            transform.position = new Vector3(p.x, transform.position.y, p.z);
            Lift(0f);
        }

        private static Vector3 StLerp(Vector3 a, Vector3 b, float k) { k = Mathf.Clamp01(k); return Vector3.Lerp(a, b, k * k * (3f - 2f * k)); }

        /// Jacke: steps out through the hole, fixes his tie, the lamp, the swing, the car.
        private void StJacke(float t)
        {
            Vector3 holeFoot = new Vector3(GorillaStreet.HoleX, 0f, GorillaStreet.HoleZ - 0.3f);
            if (t < StOut) { StAt(holeFoot + new Vector3(0f, 0f, 3f)); return; } // still out of sight behind the wall
            if (t < StTie)
            {
                // Through the hole, out onto the pavement.
                StAt(StLerp(holeFoot, holeFoot + new Vector3(-0.3f, 0f, -1.2f), (t - StOut) / (StTie - StOut)));
                StFace(StDir(0f, -1f));
                if (anim.CurrentClip != Clip("Walk", "Idle")) anim.Play(Clip("Walk", "Idle"), true, 1f);
                return;
            }
            if (!stTie) { stTie = true; anim.Play(Clip("Taunt", "Flex", "Idle"), false, 1.3f); Said?.Invoke(this, "NOBODY MESSES WITH THE BOSS."); }
            if (t < StRip)
            {
                Vector3 a = holeFoot + new Vector3(-0.3f, 0f, -1.2f);
                float k = (t - StTie - 0.25f) / (StAtLamp - StTie - 0.25f);
                StAt(StLerp(a, StLampStand, k));
                StFace(k <= 0f ? StDir(0f, -1f) : (St(StLampStand.x, 0f, StLampStand.z) - St(a.x, 0f, a.z)));
                if (k > 0f && anim.CurrentClip != Clip("Walk", "Idle")) anim.Play(Clip("Walk", "Idle"), true, 1.2f);
                return;
            }
            if (t < StSwingFrom)
            {
                StAt(StLampStand);
                StFace(StDir(0f, 1f));
                if (!stRipped && anim.CurrentClip != Clip("HammerSmash", "PowerPunch")) anim.Play(Clip("HammerSmash", "PowerPunch"), false, 0.9f);
                return;
            }
            if (t < StCar)
            {
                // Lamp on his shoulder, up to them, and the swing.
                StAt(StLerp(StLampStand, StSwingSpot, (t - StSwingFrom) / (StAtSwing - StSwingFrom)));
                StFace(St(StVictimSpot.x, 0f, StVictimSpot.z) - transform.position);
                if (t < StAtSwing && anim.CurrentClip != Clip("Walk", "Idle")) anim.Play(Clip("Walk", "Idle"), true, 1.2f);
                if (t >= StAtSwing && anim.CurrentClip != Clip("HammerSmash", "SpinKick", "Hook")) anim.Play(Clip("HammerSmash", "SpinKick", "Hook"), false, 1.25f);
                return;
            }
            if (t < StLift)
            {
                // Over to the car's front end.
                StAt(StLerp(StSwingSpot, StLiftSpot, (t - StWalk) / (StAtCar - StWalk)));
                StFace(t < StAtCar ? St(StLiftSpot.x, 0f, StLiftSpot.z) - St(StSwingSpot.x, 0f, StSwingSpot.z) : StDir(0f, 1f));
                if (t > StWalk && anim.CurrentClip != Clip("Walk", "Idle")) anim.Play(Clip("Walk", "Idle"), true, 1.3f);
                return;
            }
            if (t < StGrab)
            {
                // Up goes the car, over his head; he turns to them, and down it comes.
                StAt(StLiftSpot);
                StFace(t < StLifted ? StDir(0f, 1f) : St(StLying.x, 0f, StLying.z) - transform.position);
                if (!stLiftAnim) { stLiftAnim = true; anim.Play(Clip("Victory", "Flex", "Taunt"), false, 0.9f); }
                if (t >= StLifted && t < StSlam && anim.Progress > 0.45f) anim.Speed = 0f; // arms up, holding it
                if (t >= StSlam && anim.CurrentClip != Clip("HammerSmash", "PowerPunch")) anim.Play(Clip("HammerSmash", "PowerPunch"), false, 1.6f);
                if (t >= StFlip && anim.CurrentClip != Clip("Taunt", "Flex", "Idle")) { anim.Play(Clip("Taunt", "Flex", "Idle"), false, 1.1f); Said?.Invoke(this, "FUGGEDABOUTIT."); }
                return;
            }
            // Picks them up and throws them back through the hole.
            Vector3 grab = StLying + new Vector3(-0.9f, 0f, -0.3f);
            StAt(StLerp(StLiftSpot, grab, (t - StGrab) / 0.25f));
            StFace(St(GorillaStreet.HoleX, 0f, GorillaStreet.HoleZ) - transform.position);
            if (t >= StHurl - 0.2f && anim.CurrentClip != Clip("PowerPunch", "Cross", "Hook")) anim.Play(Clip("PowerPunch", "Cross", "Hook"), false, 1.4f);
        }

        /// Them: in through the wall, dazed, batted into the car, crushed under it, grabbed and thrown back out.
        private void StVictim(float t, GorillaFighter o, GorillaStreet street)
        {
            Vector3 holeAt = St(GorillaStreet.HoleX, GorillaStreet.HoleY, GorillaStreet.HoleZ);
            Vector3 spot = St(StVictimSpot.x, 0f, StVictimSpot.z);
            Vector3 toCam = -stFwd;
            if (t < StBurst) { StPlace(holeAt + stFwd * 2f, Quaternion.LookRotation(toCam)); return; }
            if (!stBurst)
            {
                stBurst = true;
                if (street != null) street.BlowHole();
                SuperImpact?.Invoke(this, holeAt, 1.4f, new Color(0.8f, 0.6f, 0.45f));
            }
            if (t < StLand)
            {
                // Out through the bricks, tumbling, onto the cobbles.
                float k = (t - StBurst) / (StLand - StBurst);
                Vector3 p = Vector3.Lerp(holeAt - Vector3.up * 0.8f, spot, k);
                p.y = Mathf.Lerp(holeAt.y - 0.8f, 0f, k) + 1.4f * k * (1f - k);
                StPlace(p, Quaternion.LookRotation(stFwd) * Quaternion.Euler(-80f - 280f * k, 0f, 0f));
                return;
            }
            if (!stLanded)
            {
                stLanded = true;
                JoustDust(spot, 1.0f);
                WildDamage(2f, spot + Vector3.up * 0.4f);
                if (o.anim.Has("Dizzy")) o.anim.Play("Dizzy", true, 1f);
            }
            if (t < StBat)
            {
                // Dazed on their feet, facing him.
                Vector3 him = transform.position - spot;
                StPlace(spot, Quaternion.LookRotation(him.sqrMagnitude > 1e-4f ? new Vector3(him.x, 0f, him.z).normalized : toCam));
                return;
            }
            Vector3 carSide = St(StCarSide.x, 1.0f, StCarSide.z);
            Vector3 lying = St(StLying.x, 0f, StLying.z);
            Vector3 across = (carSide - spot); across.y = 0f; across.Normalize();
            if (!stBatted)
            {
                stBatted = true;
                Vector3 at = spot + Vector3.up * o.height * 0.55f;
                WildDamage(6f, at);
                GorillaSuperFx.Flash(at, Color.white, 2.4f, 0.25f);
                GorillaSlash.At(at, 2f * scale, 5, new Color(1f, 0.85f, 0.5f));
                SuperImpact?.Invoke(this, at, 1.6f, new Color(1f, 0.85f, 0.5f));
                SuperSlowMo?.Invoke(0.2f, 0.4f);
                Hitstop(0.1f);
                Said?.Invoke(this, "BATTER UP!");
                o.anim.Play(o.anim.Has("Thrown") ? "Thrown" : "HitHead", false, 1.2f);
            }
            if (t < StCar)
            {
                // Across the street, spinning, into the car door.
                float k = (t - StBat) / (StCar - StBat);
                Vector3 p = Vector3.Lerp(spot, carSide, k); p.y = Mathf.Lerp(0.3f, carSide.y - 0.6f, k) + 1.3f * k * (1f - k);
                StPlace(p, Quaternion.LookRotation(-across) * Quaternion.Euler(-70f - 360f * k, 0f, 0f));
                return;
            }
            if (!stCarHit)
            {
                stCarHit = true;
                stCarRock = 1f;
                WildDamage(3f, carSide);
                GorillaSuperFx.Flash(carSide, new Color(0.8f, 0.9f, 1f), 1.6f, 0.2f);
                // Sparks off the steel (the brick-coloured rubble that flew here looked like tan dents in the car).
                GorillaSlash.At(carSide, 1.4f, 5, new Color(1f, 0.85f, 0.5f));
                SuperImpact?.Invoke(this, carSide, 1.2f, Color.white);
                Hitstop(0.08f);
            }
            if (t < StSlam + 0.3f)
            {
                // Slid down the door and onto the cobbles, lying by the car.
                float k = Mathf.Clamp01((t - StCar) / 0.35f);
                if (k >= 1f && o.anim.CurrentClip != "KnockDown") LieFlat(o);
                Vector3 p = Vector3.Lerp(new Vector3(carSide.x, 0f, carSide.z), lying, k);
                StPlace(p + Vector3.up * Mathf.Lerp(carSide.y - 0.6f, 0f, k), Quaternion.LookRotation(-across) * Quaternion.Euler(Mathf.Lerp(-70f, 0f, k), 0f, 0f));
                if (t >= StSlam && !stSlammed)
                {
                    stSlammed = true;
                    WildDamage(8f, lying + Vector3.up * 0.3f);
                    JoustDust(lying, 1.8f);
                    GorillaSuperFx.Crater(lying, 2.4f);
                    SuperImpact?.Invoke(this, lying, 2.6f, new Color(1f, 0.85f, 0.5f));
                    SuperSlowMo?.Invoke(0.3f, 0.4f);
                    Hitstop(0.12f);
                    Said?.Invoke(this, "PARKING VIOLATION!");
                }
                return;
            }
            if (t < StGrab + 0.25f)
            {
                // Flattened a little by the car (springing back), lying where it hit them.
                float r = t - StSlam;
                float squash = r < 0.35f ? 0.55f : Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((r - 0.35f) / 0.4f));
                if (o.body != null) o.body.localScale = new Vector3(1f, squash, 1f) * o.body.localScale.x;
                if (o.anim.CurrentClip != "KnockDown") LieFlat(o);
                StPlace(lying, Quaternion.LookRotation(-across));
                return;
            }
            if (o.body != null) o.body.localScale = Vector3.one * o.body.localScale.x;
            // Grabbed, lifted and hurled back through the hole.
            Vector3 hand = transform.position + Vector3.up * height * 0.9f + (holeAt - transform.position).normalized * 0.4f;
            if (t < StHurl)
            {
                float k = Mathf.Clamp01((t - StGrab - 0.25f) / (StHurl - StGrab - 0.25f));
                Vector3 p = Vector3.Lerp(lying, hand - Vector3.up * o.height * 0.5f, k);
                StPlace(p, Quaternion.LookRotation(-across) * Quaternion.Euler(-90f * (1f - k), 0f, 0f));
                if (o.anim.CurrentClip != (o.anim.Has("Thrown") ? "Thrown" : "HitHead")) o.anim.Play(o.anim.Has("Thrown") ? "Thrown" : "HitHead", false, 0.6f);
                return;
            }
            if (!stHurled) { stHurled = true; Said?.Invoke(this, "AND STAY OUT!"); }
            float u = Mathf.Clamp01((t - StHurl) / (StGone - StHurl));
            Vector3 from = hand - Vector3.up * o.height * 0.5f;
            Vector3 q = Vector3.Lerp(from, holeAt + stFwd * 1.5f, u);
            q.y += 1.2f * u * (1f - u);
            Vector3 dir = holeAt - from; dir.y = 0f;
            StPlace(q, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir.normalized : stFwd) * Quaternion.Euler(-80f - 400f * u, 0f, 0f));
        }

        /// The lamp (torn out, carried, swung, dropped) and the car (rocked, lifted, slammed, rolled over).
        private void StProps(float t, GorillaStreet street)
        {
            if (street == null) return;
            var lamp = street.Lamp; var car = street.Car;
            var hand = Bone("RightHand"); var fore = Bone("RightForeArm");
            if (lamp != null && t >= StRip)
            {
                if (t < StRipped)
                {
                    // Wrenched up out of the pavement: it jerks up and tilts, sparks and broken stone flying.
                    float k = Mathf.Clamp01((t - StRip) / (StRipped - StRip));
                    lamp.position = St(GorillaStreet.LampX, k * k * 0.9f, GorillaStreet.LampZ);
                    lamp.rotation = Quaternion.LookRotation(stFwd) * Quaternion.Euler(-k * 25f, 0f, Mathf.Sin(k * 40f) * 3f * (1f - k));
                    if (!stRipped && k > 0.3f)
                    {
                        stRipped = true;
                        Vector3 foot = St(GorillaStreet.LampX, 0.1f, GorillaStreet.LampZ);
                        for (int i = 0; i < 12; i++) GorillaSuperRubble.Throw(foot, 0.5f, Random.insideUnitSphere * 2.5f + Vector3.up * 3f);
                        GorillaSuperFx.Flash(foot + Vector3.up * 0.3f, new Color(1f, 0.7f, 0.3f), 1.4f, 0.25f);
                        GorillaSuperFx.Puff(foot, new Color(0.5f, 0.48f, 0.45f, 0.5f), 1.3f, 0.9f);
                        SuperImpact?.Invoke(this, foot, 0.6f, new Color(1f, 0.7f, 0.3f));
                    }
                }
                else if (t < StCar + 0.15f && hand != null)
                {
                    // In his fist, along his forearm: it swings with his arm like a bat.
                    Vector3 along = fore != null ? (hand.position - fore.position) : transform.forward;
                    if (along.sqrMagnitude < 1e-6f) along = Vector3.up;
                    along.Normalize();
                    // Held near the bottom, pointing up and out past his fist.
                    Vector3 up = Vector3.Slerp(along, Vector3.up, t < StAtSwing ? 0.55f : 0.1f).normalized;
                    lamp.rotation = Quaternion.FromToRotation(Vector3.up, up);
                    lamp.position = hand.position - up * 0.7f;
                }
                else
                {
                    // Tossed aside with a clang: lies in the street.
                    if (!stLampDropped)
                    {
                        stLampDropped = true;
                        stLampDrop = lamp.position; stLampRot = lamp.rotation;
                    }
                    float k = Mathf.Clamp01((t - StCar - 0.15f) / 0.4f);
                    Vector3 lampRest = St(StSwingSpot.x - 2.2f, 0.15f, StSwingSpot.z - 1.4f);
                    lamp.position = Vector3.Lerp(stLampDrop, lampRest, k) + Vector3.up * 1.2f * k * (1f - k);
                    lamp.rotation = Quaternion.Slerp(stLampRot, Quaternion.LookRotation(Vector3.up, StDir(1f, 0.3f)), k);
                }
            }
            if (car == null) return;
            Vector3 carHome = St(GorillaStreet.CarX, 0f, GorillaStreet.CarZ);
            // The car's own +X is its nose, along the street's +X: its resting rotation is the street's.
            Quaternion carRot = Quaternion.LookRotation(stFwd, Vector3.up);
            Vector3 head = transform.position + Vector3.up * (height * 1.05f + 0.35f);
            Vector3 lying = St(StLying.x, 0f, StLying.z);
            if (t < StLift)
            {
                // Rocked on its springs by the body hitting it.
                stCarRock = Mathf.Max(0f, stCarRock - Time.deltaTime * 1.3f);
                float rock = stCarRock * Mathf.Sin((t - StCar) * 26f) * 7f;
                car.position = carHome;
                car.rotation = carRot * Quaternion.Euler(rock, 0f, 0f);
                return;
            }
            if (t < StLifted)
            {
                // Up and over his head.
                float k = Mathf.Clamp01((t - StLift) / (StLifted - StLift));
                float e = k * k * (3f - 2f * k);
                car.position = Vector3.Lerp(carHome, head, e) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.5f;
                car.rotation = carRot * Quaternion.Euler(0f, 0f, -e * 12f);
                return;
            }
            if (t < StSlam)
            {
                car.position = head + Vector3.up * Mathf.Sin((t - StLifted) * 9f) * 0.05f;
                Vector3 to = lying - transform.position; to.y = 0f;
                car.rotation = Quaternion.Slerp(carRot, Quaternion.LookRotation(to.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, to.normalized) : stFwd), Mathf.Clamp01((t - StLifted) / 0.3f)) * Quaternion.Euler(0f, 0f, -12f);
                return;
            }
            Vector3 atLying = lying + Vector3.up * 0.55f;
            Vector3 dirTo = lying - transform.position; dirTo.y = 0f; dirTo = dirTo.sqrMagnitude > 1e-4f ? dirTo.normalized : stFwd;
            Quaternion slamRot = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dirTo));
            if (t < StSlammed)
            {
                // Down it comes on them, hard.
                float k = Mathf.Clamp01((t - StSlam) / (StSlammed - StSlam));
                car.position = Vector3.Lerp(head, atLying, k * k) + Vector3.up * 0.8f * k * (1f - k);
                car.rotation = slamRot * Quaternion.Euler(0f, 0f, -12f * (1f - k));
                return;
            }
            // It bounces off them and rolls over sideways onto its side beside them, wheels still spinning. (It turned
            // about its width before, so it stood up on its nose with its end in the street.) It rolls away from the
            // camera, across its width: the roof ends up pointing that way, a half-width up off the cobbles.
            float b = Mathf.Clamp01((t - StSlammed) / (StFlip - StSlammed));
            Vector3 side = Vector3.Cross(Vector3.up, dirTo); // the car's width
            if (Vector3.Dot(side, stFwd) < 0f) side = -side; // away from the camera (it looks down the street's +Z)
            Vector3 rest = lying + side * 2.3f + Vector3.up * 0.95f;
            car.position = Vector3.Lerp(atLying, rest, b) + Vector3.up * 1.4f * b * (1f - b);
            car.rotation = Quaternion.AngleAxis(92f * b * b, Vector3.Cross(Vector3.up, side)) * slamRot;
            foreach (var w in street.CarWheels) if (w != null) w.Rotate(0f, 0f, 900f * Time.deltaTime, Space.Self);
        }

        private void StShots(float t)
        {
            Vector3 up = Vector3.up;
            if (t < StLand)
                StShot(2, St(1.6f, 1.1f, -3.4f), St(GorillaStreet.HoleX, 1.6f, GorillaStreet.HoleZ - 1.5f), 52f); // the wall bursts, out they come at us
            else if (t < StRip)
                StShot(3, St(-1.8f, 1.7f, -2.4f), St(GorillaStreet.HoleX - 0.4f, 1.6f, GorillaStreet.HoleZ - 1.6f), 44f); // he steps out through the hole and fixes his tie
            else if (t < StSwingFrom)
                StShot(4, St(GorillaStreet.LampX - 2.6f, 0.5f, GorillaStreet.LampZ - 4.6f), St(GorillaStreet.LampX, 2.6f, GorillaStreet.LampZ), 46f); // low: the lamp comes up out of the ground
            else if (t < StCar + 0.4f)
                StShot(5, St(1.5f, 1.3f, -5.6f), St(2.6f, 1.2f, 1.6f), 50f); // side on: the swing, across the street into the car
            else if (t < StLifted)
                StShot(6, St(StLiftSpot.x - 2f, 0.4f, StLiftSpot.z - 4.6f), St(StLiftSpot.x, 3.2f, StLiftSpot.z + 0.3f), 50f); // low, looking up: the car goes over his head (the moon behind)
            else if (t < StFlip)
                StShot(7, St(StLying.x - 5.2f, 0.6f, StLying.z - 2.6f), St(StLying.x + 0.4f, 0.9f, StLying.z + 0.4f), 50f); // low on them: down comes the car
            else if (t < StGone)
                StShot(8, St(-3.2f, 1.6f, -4.8f), St(GorillaStreet.HoleX + 1.2f, 1.4f, 3.2f), 48f); // wide: grabbed and thrown back through the hole
        }

        private void StShot(int id, Vector3 pos, Vector3 look, float fov)
        {
            if (id != stShot) { stShot = id; MovieShotId++; }
            HasSuperShot = true;
            SuperShotPos = pos; SuperShotLook = look; SuperShotFov = fov;
            SuperFocus = look;
        }

        private void StreetCleanup()
        {
            stIn = false;
        }
    }
}
