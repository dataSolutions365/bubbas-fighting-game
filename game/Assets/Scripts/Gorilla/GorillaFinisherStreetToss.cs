using UnityEngine;

namespace Bubba.Gorilla
{
    /// Take a Ride (Jacke's LIGHTS OUT; Preston 12-27, first version): one huge punch sends them out of the arena and
    /// bursting through a brick wall onto a 1920s street at night. Jacke steps out through the hole, stuffs them into a
    /// parked gangster car and slams the door, grabs the back bumper and spins the whole car round and round like a
    /// hammer thrower, then lets go: it sails over the skyline until it's a twinkle by the moon. He dusts off his suit.
    /// Kid-safe: nobody gets hurt, they just go for a very long ride. Filmed like a movie: its own shots, hard cuts.
    public partial class GorillaFinisher
    {
        private const float TossPunch = 0.45f, TossIn = 1.0f, TossBurst = 1.1f, TossLand = 1.6f, TossOut = 1.9f, TossGrab = 2.45f,
            TossStuff = 3.2f, TossDoor = 3.4f, TossBumper = 3.75f, TossSpin = 3.85f, TossLet = 5.5f, TossTwinkle = 6.9f, TossDust = 7.1f, TossEnd = 8.7f;

        /// The street the arena shows while Jacke's LIGHTS OUT plays (GorillaArenaSuper.CutAwayScene reads these).
        /// Where the car twinkles out: just in front of the street's moon (GorillaStreet puts it at -18, 42, 70).
        private const float TossMoonX = -16f, TossMoonY = 40f, TossMoonZ = 64f;

        public static bool StreetWanted { get; private set; }
        public static Vector3 StreetCentre { get; private set; }
        public static Vector3 StreetForward { get; private set; }

        private Vector3 tossFwd, tossSide, tossFrom, tossCarFrom, tossFlyFrom;
        private Quaternion tossCarRotFrom;
        private float tossCarYaw, tossCarSpeed;
        private int tossStep;
        private bool tossMoved, tossWinnerMoved, tossHid;
        private Vector3 tossMovedPos, tossWinnerPos;
        private Quaternion tossMovedRot, tossWinnerRot;

        private Vector3 TossAt(float x, float y, float z) => GorillaStreet.At(StreetCentre, StreetForward, new Vector3(x, y, z));

        private void BeginStreetToss()
        {
            tossStep = 0; tossMoved = tossWinnerMoved = tossHid = false; tossCarSpeed = 0f;
            var cam = Camera.main;
            Vector3 f = cam != null ? cam.transform.forward : Vector3.forward; f.y = 0f;
            tossFwd = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            tossSide = Vector3.Cross(Vector3.up, tossFwd);
            tossFrom = spot;
            StreetCentre = spot; StreetForward = tossFwd; StreetWanted = false;
            victim.HoldPose(false);
            winner?.FinisherMove(1.1f, "PowerPunch", "Cross", "Hook");
            winner?.Announce("YOU'RE TAKIN' A RIDE.");
        }

        private void StreetToss(float t)
        {
            if (tossStep == 0 && t > TossPunch)
            {
                tossStep = 1;
                Vector3 at = spot + Vector3.up * victim.height * 0.6f;
                Burst(at, 26, Color.white, new Color(1f, 0.85f, 0.5f), 7f, 0.25f * S, 0f, true, 0.5f);
                GorillaSuperFx.Flash(at, Color.white, 2.2f, 0.25f);
                victim.VictimMove(1.2f, "Thrown", "HitHead");
            }
            if (tossStep == 1 && t > TossIn) { tossStep = 2; StreetWanted = true; }
            if (tossStep == 2 && t > TossBurst)
            {
                tossStep = 3;
                GorillaStreet.Current?.BlowHole();
            }
            if (tossStep == 3 && t > TossLand)
            {
                tossStep = 4;
                Burst(TossAt(1.4f, 0.1f, 0.6f), 20, new Color(0.5f, 0.45f, 0.4f), new Color(0.3f, 0.28f, 0.26f), 3f, 0.3f * S, 2f, false, 0.8f);
                victim.VictimMove(1f, "KnockDown", "Dizzy");
                if (victim.anim != null) victim.anim.Skip(0.6f); // flat on the cobbles, dazed
            }
            if (tossStep == 4 && t > TossOut)
            {
                tossStep = 5;
                winner?.FinisherMove(1f, "Walk", "Idle");
                winner?.Announce("GET IN THE CAR.");
            }
            if (tossStep == 5 && t > TossGrab) { tossStep = 6; winner?.FinisherMove(1.2f, "Grab", "Throw", "PowerPunch"); victim.VictimMove(1.2f, "Dizzy", "HitHead"); }
            if (tossStep == 6 && t > TossDoor)
            {
                tossStep = 7;
                var car = GorillaStreet.Current != null ? GorillaStreet.Current.Car : null;
                if (car != null) Burst(car.position + Vector3.up * 1.2f, 14, new Color(0.7f, 0.7f, 0.75f), Color.white, 2.5f, 0.12f, 1f, false, 0.4f);
                winner?.Announce("WATCH YOUR FINGERS.");
            }
            if (tossStep == 7 && t > TossSpin) { tossStep = 8; winner?.FinisherMove(1.4f, "SpinKick", "Hook", "Taunt"); winner?.Announce("ROUND AND ROUND SHE GOES..."); }
            if (tossStep == 8 && t > TossLet) { tossStep = 9; winner?.Announce("...AND AWAY SHE GOES!"); winner?.FinisherMove(1.2f, "PowerPunch", "Cross"); }
            if (tossStep == 9 && t > TossTwinkle) { tossStep = 10; TrebSparkle(TossAt(TossMoonX, TossMoonY, TossMoonZ)); }
            if (tossStep == 10 && t > TossDust)
            {
                tossStep = 11;
                winner?.FinisherMove(1f, "Taunt", "Flex", "Idle");
                winner?.Announce("NOTHIN' PERSONAL. JUST BUSINESS.");
            }
        }

        private void StreetTossLate(float t)
        {
            var street = GorillaStreet.Current;
            var car = street != null ? street.Car : null;
            // Them.
            if (t > TossPunch && !tossHid)
            {
                tossMovedPos = victim.transform.position; tossMovedRot = victim.transform.rotation; tossMoved = true;
                Vector3 p; Quaternion r;
                Vector3 hole = TossAt(GorillaStreet.HoleX, GorillaStreet.HoleY - 0.8f, GorillaStreet.HoleZ);
                Vector3 land = TossAt(1.4f, 0f, 0.6f);
                Quaternion face = Quaternion.LookRotation(-StreetForward);
                if (t < TossIn)
                {
                    float u = t - TossPunch;
                    p = tossFrom + tossFwd * 26f * u + Vector3.up * (0.6f + 2f * u);
                    r = Quaternion.LookRotation(-tossFwd) * Quaternion.Euler(-30f - 400f * u, 0f, 0f);
                }
                else if (t < TossBurst) { p = hole + StreetForward * 2f; r = face; }
                else if (t < TossLand)
                {
                    float k = (t - TossBurst) / (TossLand - TossBurst);
                    p = Vector3.Lerp(hole, land, k); p.y = Mathf.Lerp(hole.y, 0f, k) + 1.4f * k * (1f - k);
                    r = Quaternion.LookRotation(StreetForward) * Quaternion.Euler(-80f - 280f * k, 0f, 0f);
                }
                else if (t < TossGrab + 0.1f) { p = land; r = Quaternion.LookRotation(-StreetForward); }
                else
                {
                    // Picked up by the collar, carried to the car in front of him, and shoved in through the door.
                    Vector3 door = car != null ? car.position + Vector3.up * 0.7f : TossAt(GorillaStreet.CarX, 0.7f, GorillaStreet.CarZ);
                    Vector3 me = winner != null ? winner.transform.position : land;
                    Vector3 fwd = winner != null && winner.body != null ? winner.body.forward : StreetForward; fwd.y = 0f; fwd.Normalize();
                    Vector3 held = me + fwd * 0.9f * S + Vector3.up * 0.35f;
                    float lift = Mathf.SmoothStep(0f, 1f, (t - TossGrab - 0.1f) / 0.3f);
                    float shove = Mathf.Clamp01((t - (TossStuff - 0.22f)) / 0.22f);
                    p = Vector3.Lerp(Vector3.Lerp(land, held, lift), door, shove * shove);
                    r = Quaternion.LookRotation(-fwd) * Quaternion.Euler(-10f - 70f * shove, 0f, 0f);
                    if (t >= TossStuff) { Hide(); tossHid = true; }
                }
                victim.transform.SetPositionAndRotation(p, Quaternion.identity);
                if (victim.body != null) victim.body.rotation = r;
            }
            // Jacke: in the street from the cut on, out through the hole, to them, to the bumper, spinning.
            if (t > TossIn && winner != null)
            {
                tossWinnerPos = winner.transform.position; tossWinnerRot = winner.transform.rotation; tossWinnerMoved = true;
                Vector3 hole = new Vector3(GorillaStreet.HoleX, 0f, GorillaStreet.HoleZ - 0.3f);
                Vector3 me;
                Vector3 look;
                Vector3 nearThem = new Vector3(2.4f, 0f, 1.6f);
                Vector3 bumper = new Vector3(GorillaStreet.CarX - GorillaStreet.CarLength * 0.5f - 0.7f, 0f, GorillaStreet.CarZ);
                Vector3 byDoor = new Vector3(GorillaStreet.CarX - 0.6f, 0f, GorillaStreet.CarZ - 2.1f);
                if (t < TossOut) { me = hole + new Vector3(0f, 0f, 3f); look = new Vector3(0f, 0f, -1f); }
                else if (t < TossGrab) { me = Vector3.Lerp(hole, nearThem, Mathf.SmoothStep(0f, 1f, (t - TossOut) / (TossGrab - TossOut))); look = new Vector3(1.4f, 0f, 0.6f) - me; }
                else if (t < TossStuff) { me = Vector3.Lerp(nearThem, byDoor, Mathf.SmoothStep(0f, 1f, (t - TossGrab - 0.3f) / (TossStuff - TossGrab - 0.5f))); look = new Vector3(GorillaStreet.CarX - 0.6f, 0f, GorillaStreet.CarZ) - me; }
                else if (t < TossBumper) { me = Vector3.Lerp(byDoor, bumper, Mathf.SmoothStep(0f, 1f, (t - TossDoor) / (TossBumper - TossDoor))); look = new Vector3(1f, 0f, 0f); }
                else { me = bumper; look = new Vector3(1f, 0f, 0f); }
                Vector3 w = TossAt(me.x, 0f, me.z);
                winner.transform.position = new Vector3(w.x, winner.transform.position.y, w.z);
                Vector3 lw = TossAt(look.x, 0f, look.z) - TossAt(0f, 0f, 0f);
                if (t >= TossSpin && t < TossLet + 0.2f) lw = Quaternion.AngleAxis(tossCarYaw, Vector3.up) * lw;
                if (t >= TossLet + 0.2f) lw = TossAt(TossMoonX, 0f, TossMoonZ) - w;
                if (t >= TossDust) lw = -StreetForward; // turns round to us to dust off
                lw.y = 0f;
                if (winner.body != null && lw.sqrMagnitude > 1e-4f) winner.body.rotation = Quaternion.LookRotation(lw.normalized);
            }
            // The car: rocks with the door slam, then spun round him by its back bumper, then let go over the skyline.
            if (car != null && t > TossDoor)
            {
                Vector3 pivot = winner != null ? winner.transform.position : TossAt(GorillaStreet.CarX - 3f, 0f, GorillaStreet.CarZ);
                pivot.y = 0f;
                if (t < TossSpin)
                {
                    float rock = Mathf.Sin((t - TossDoor) * 30f) * 4f * Mathf.Clamp01(1f - (t - TossDoor) * 2f);
                    car.rotation = Quaternion.LookRotation(StreetForward) * Quaternion.Euler(rock, 0f, 0f);
                    tossCarFrom = car.position; tossCarRotFrom = car.rotation; tossCarYaw = 0f;
                }
                else if (t < TossLet)
                {
                    // Faster and faster, the car rising off the ground as it swings.
                    float k = (t - TossSpin) / (TossLet - TossSpin);
                    tossCarSpeed = Mathf.Lerp(120f, 900f, k * k);
                    tossCarYaw += tossCarSpeed * Time.deltaTime;
                    Quaternion yaw = Quaternion.AngleAxis(tossCarYaw, Vector3.up);
                    Vector3 arm = tossCarFrom - pivot; arm.y = 0f;
                    car.position = pivot + yaw * arm + Vector3.up * (0.95f * k + 0.25f * Mathf.Sin(k * 20f) * k);
                    car.rotation = yaw * tossCarRotFrom * Quaternion.Euler(0f, 0f, 14f * k);
                    tossFlyFrom = car.position;
                    foreach (var wh in street.CarWheels) if (wh != null) wh.Rotate(0f, 0f, 1200f * Time.deltaTime, Space.Self);
                }
                else
                {
                    // Up, up and away, tumbling end over end toward the moon.
                    float u = Mathf.Clamp01((t - TossLet) / (TossTwinkle - TossLet));
                    Vector3 to = TossAt(TossMoonX, TossMoonY, TossMoonZ);
                    Vector3 p = Vector3.Lerp(tossFlyFrom, to, 1f - (1f - u) * (1f - u));
                    p.y += 18f * u * (1f - u);
                    car.position = p;
                    car.rotation = Quaternion.AngleAxis(-500f * u, Vector3.Cross(Vector3.up, (to - tossFlyFrom).normalized)) * Quaternion.AngleAxis(tossCarYaw, Vector3.up) * tossCarRotFrom;
                    car.localScale = Vector3.one * Mathf.Lerp(1f, 0.45f, u);
                    // A bright streak behind it so you can follow it across the night sky to the moon.
                    if (GorillaClock.frame % 2 == 0 && t < TossTwinkle) GorillaSuperFx.Puff(car.position, new Color(1f, 0.92f, 0.7f, 0.8f), 1.1f, 0.6f);
                    if (GorillaClock.frame % 3 == 0 && t < TossTwinkle) GorillaSuperFx.Flash(car.position, new Color(1f, 0.85f, 0.5f), 1.4f, 0.12f);
                    if (t > TossTwinkle) car.gameObject.SetActive(false);
                }
            }
            StreetTossShot(t, car);
        }

        private void StreetTossShot(float t, Transform car)
        {
            ShotFov = 0f;
            if (t > TossEnd) { HasShot = false; return; }
            float h = winner != null ? winner.height : 2.74f;
            if (t < TossIn)
            {
                // In the arena: over his shoulder, the punch, they shoot off away from us.
                Vector3 me = winner != null ? winner.transform.position : spot - tossSide * 2f;
                ShotPos = me - tossFwd * 3.4f * S + tossSide * 1.6f * S + Vector3.up * 1.9f * S;
                ShotLook = Vector3.Lerp(me, spot, 0.7f) + tossFwd * 2f + Vector3.up * 1.4f * S;
            }
            else if (t < TossOut)
            {
                // The wall bursts and out they come at us.
                ShotPos = TossAt(1.6f, 1.1f, -3.4f); ShotLook = TossAt(GorillaStreet.HoleX, 1.6f, GorillaStreet.HoleZ - 1.5f);
            }
            else if (t < TossGrab)
            {
                // Wide: he steps out through the hole and walks over to them.
                ShotPos = TossAt(-2.6f, 1.7f, -4.6f); ShotLook = TossAt(3.2f, 1.2f, 2.6f);
            }
            else if (t < TossDoor + 0.2f)
            {
                // Closer, from the street: he hauls them up by the collar and shoves them in through the car door.
                ShotPos = TossAt(3.2f, 1.6f, -3.4f); ShotLook = TossAt(5.4f, 1.1f, 1.8f);
                ShotFov = 50f;
            }
            else if (t < TossLet)
            {
                // Low and side on: the car swinging round him.
                Vector3 me = winner != null ? winner.transform.position : TossAt(3f, 0f, 3f);
                ShotPos = me - StreetForward * 9.5f + Vector3.up * 0.7f; ShotLook = me + Vector3.up * 1.6f;
                ShotFov = 55f;
            }
            else if (t < TossDust)
            {
                // Low from across the street, looking up over the rooftops: the car sails off to the moon and twinkles out.
                Vector3 me = winner != null ? winner.transform.position : TossAt(3f, 0f, 3f);
                ShotPos = TossAt(-1.5f, 9f, -7f); // up high on the far side: over the rooftops to the moon (from the street the buildings hid it)
                Vector3 moon = TossAt(TossMoonX, TossMoonY, TossMoonZ);
                Vector3 carAt = car != null && car.gameObject.activeSelf ? car.position : moon;
                float u = Mathf.Clamp01((t - TossLet) / 0.6f);
                ShotLook = Vector3.Lerp(Vector3.Lerp(me + Vector3.up * 2f, carAt, 0.5f), Vector3.Lerp(carAt, moon, 0.35f), u);
                ShotFov = 58f;
            }
            else
            {
                // Dusting off his suit, the street behind him.
                Vector3 me = winner != null ? winner.transform.position : TossAt(3f, 0f, 3f);
                ShotPos = me - StreetForward * h * 1.6f + Vector3.up * h * 0.6f; ShotLook = me + Vector3.up * h * 0.55f;
            }
            HasShot = true;
        }

        private void UnmoveTossVictim()
        {
            if (tossWinnerMoved && winner != null) winner.transform.SetPositionAndRotation(tossWinnerPos, tossWinnerRot);
            tossWinnerMoved = false;
            if (!tossMoved || victim == null) return;
            tossMoved = false;
            victim.transform.SetPositionAndRotation(tossMovedPos, tossMovedRot);
        }

        private void ReleaseStreetToss() { StreetWanted = false; }
    }
}
