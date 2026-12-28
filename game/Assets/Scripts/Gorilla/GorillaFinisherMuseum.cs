using UnityEngine;

namespace Bubba.Gorilla
{
    /// Night at the Museum (Intaragias's LIGHTS OUT; Preston 12-27, first version): one tail whip sends them flying out
    /// of the arena... and crashing down through the glass roof of a natural history museum at night, landing in the
    /// dinosaur hall at the feet of the giant T-Rex display (Preston's T-Rex model). Its eyes light up. It wakes, roars,
    /// steps off its stand and chases them down the hall, and gulps them down in one bite. A big burp; then it climbs
    /// back on its stand and freezes, with a new sign at its feet. Back in the arena Intaragias roars. Kid-safe: a
    /// cartoon gulp, nothing more. Filmed like a movie: its own shots, hard cuts. The hall is built far below the arena.
    public partial class GorillaFinisher
    {
        private const float MusWhip = 0.45f, MusIn = 1.2f, MusCrash = 1.35f, MusLand = 2.0f, MusWake = 2.7f, MusRoar = 3.15f,
            MusRun = 3.7f, MusLunge = 5.4f, MusBite = 5.75f, MusGulp = 6.2f, MusBurp = 6.75f, MusBack = 7.2f, MusFrozen = 8.0f,
            MusArena = 8.9f, MusEnd = 10f;

        private static readonly Vector3 MuseumAt = new Vector3(0f, -600f, 0f);
        private const float HallLength = 46f, HallWidth = 16f, HallHeight = 13f;

        private Transform musHall;
        private Light musEyeL;
        private TextMesh musSign;
        private int musStep;
        private bool musMoved, musFogSaved, musFogWas;
        private Vector3 musMovedPos, musFrom, musFwd, musSide;
        private Quaternion musMovedRot;
        private float musH = 6f, musStepClock;
        private Vector3 musRexPos;

        // The hall's own frame: X across it, Z along it (the T-Rex stand at the far end, +Z), y up from its floor.
        private Vector3 MusAt(float x, float y, float z) => MuseumAt + new Vector3(x, y, z);
        private static readonly Vector3 MusStand = new Vector3(0f, 0.9f, 14f);   // the top of the T-Rex's stand
        private static readonly Vector3 MusLandSpot = new Vector3(1.5f, 0f, 7.5f); // where they land
        private static readonly Vector3 MusCaught = new Vector3(-1f, 0f, -5f);    // where it catches them (was -9: 8 m/s, faster than the run clip, feet sliding)

        private void BeginMuseum()
        {
            musStep = 0; musMoved = false; musFogSaved = false; musStepClock = 0f;
            var cam = Camera.main;
            Vector3 f = cam != null ? cam.transform.forward : Vector3.forward; f.y = 0f;
            musFwd = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            musSide = Vector3.Cross(Vector3.up, musFwd);
            musFrom = spot;
            BuildMuseum();
            if (MakeTRex())
            {
                musH = winner.height * BDSize;
                PoseRex(0f, MusStand, Vector3.back, 0f, 0f, 0f, false);
            }
            victim.HoldPose(false);
            winner?.FinisherMove(1.2f, "TailSmack", "Sweep", "SpinKick");
            winner?.Announce("TIME FOR A FIELD TRIP!");
        }

        /// The dinosaur hall: marble floor, columns, tall arched windows with moonlight, a glass roof, fossils in
        /// cases, banners, a rope barrier and the T-Rex's stand with its sign.
        private void BuildMuseum()
        {
            musHall = new GameObject("Museum hall").transform;
            musHall.position = MuseumAt;
            made.Add(musHall.gameObject);
            Transform P(PrimitiveType t, string n, Color c, Vector3 at, Vector3 size, Vector3 euler = default)
            {
                var s = Shape(t, n, c);
                LitSolid(s, c);
                s.SetParent(musHall, false);
                s.localPosition = at; s.localScale = size; s.localRotation = Quaternion.Euler(euler);
                return s;
            }
            float L = HallLength, W = HallWidth, Hh = HallHeight;
            var marble = new Color(0.32f, 0.31f, 0.34f, 1f);
            var wall = new Color(0.2f, 0.19f, 0.22f, 1f);
            var trim = new Color(0.42f, 0.36f, 0.26f, 1f);
            P(PrimitiveType.Cube, "Floor", marble, new Vector3(0f, -0.05f, 0f), new Vector3(W, 0.1f, L));
            for (int i = 0; i < 12; i++) // floor tiles, two shades
                P(PrimitiveType.Cube, "Tile stripe", new Color(0.26f, 0.25f, 0.28f, 1f), new Vector3(0f, 0.002f, -L * 0.5f + 2f + i * 3.8f), new Vector3(W, 0.01f, 1.2f));
            P(PrimitiveType.Cube, "Carpet", new Color(0.35f, 0.08f, 0.08f, 1f), new Vector3(0f, 0.01f, -4f), new Vector3(3.2f, 0.02f, L - 14f));
            P(PrimitiveType.Cube, "Wall L", wall, new Vector3(-W * 0.5f, Hh * 0.5f, 0f), new Vector3(0.4f, Hh, L));
            P(PrimitiveType.Cube, "Wall R", wall, new Vector3(W * 0.5f, Hh * 0.5f, 0f), new Vector3(0.4f, Hh, L));
            P(PrimitiveType.Cube, "Wall end", wall, new Vector3(0f, Hh * 0.5f, L * 0.5f), new Vector3(W, Hh, 0.4f));
            P(PrimitiveType.Cube, "Wall door end", wall, new Vector3(0f, Hh * 0.5f, -L * 0.5f), new Vector3(W, Hh, 0.4f));
            // Columns and tall moonlit windows down both sides.
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 6; i++)
                {
                    float z = -L * 0.5f + 4f + i * 7.6f;
                    P(PrimitiveType.Cylinder, "Column", new Color(0.5f, 0.48f, 0.46f, 1f), new Vector3(side * (W * 0.5f - 1.1f), Hh * 0.5f, z), new Vector3(0.9f, Hh * 0.5f, 0.9f));
                    P(PrimitiveType.Cube, "Column cap", trim, new Vector3(side * (W * 0.5f - 1.1f), Hh - 0.4f, z), new Vector3(1.3f, 0.35f, 1.3f));
                    P(PrimitiveType.Cube, "Window", new Color(0.25f, 0.38f, 0.65f, 1f), new Vector3(side * (W * 0.5f - 0.22f), Hh * 0.55f, z + 3.8f), new Vector3(0.05f, 6f, 2.4f));
                    P(PrimitiveType.Cube, "Window bar", new Color(0.08f, 0.08f, 0.1f, 1f), new Vector3(side * (W * 0.5f - 0.25f), Hh * 0.55f, z + 3.8f), new Vector3(0.06f, 6f, 0.12f));
                    P(PrimitiveType.Cube, "Window bar", new Color(0.08f, 0.08f, 0.1f, 1f), new Vector3(side * (W * 0.5f - 0.25f), Hh * 0.55f, z + 3.8f), new Vector3(0.06f, 0.12f, 2.4f));
                    P(PrimitiveType.Cube, "Moonbeam", new Color(0.55f, 0.7f, 1f, 0.07f), new Vector3(side * (W * 0.5f - 3.2f), Hh * 0.35f, z + 3.8f), new Vector3(0.1f, Hh * 0.9f, 2.4f), new Vector3(0f, 0f, side * 35f));
                    // A display case between the columns: a little skeleton under glass.
                    if (i > 0 && i < 5)
                    {
                        P(PrimitiveType.Cube, "Case base", new Color(0.25f, 0.17f, 0.1f, 1f), new Vector3(side * (W * 0.5f - 2.6f), 0.45f, z + 3.8f), new Vector3(1.4f, 0.9f, 2.4f));
                        P(PrimitiveType.Cube, "Case glass", new Color(0.6f, 0.8f, 0.9f, 0.18f), new Vector3(side * (W * 0.5f - 2.6f), 1.35f, z + 3.8f), new Vector3(1.4f, 0.9f, 2.4f));
                        for (int b = 0; b < 4; b++)
                            P(PrimitiveType.Capsule, "Fossil", new Color(0.85f, 0.8f, 0.68f, 1f), new Vector3(side * (W * 0.5f - 2.6f), 1.1f + b * 0.12f, z + 3f + b * 0.5f), new Vector3(0.12f, 0.3f, 0.12f), new Vector3(70f, 0f, 20f * b));
                    }
                }
            // Banners hanging from the roof beams.
            var bannerCol = new[] { new Color(0.55f, 0.12f, 0.1f, 1f), new Color(0.12f, 0.3f, 0.2f, 1f), new Color(0.5f, 0.38f, 0.1f, 1f) };
            for (int i = 0; i < 6; i++)
                P(PrimitiveType.Cube, "Banner", bannerCol[i % 3], new Vector3((i % 2 == 0 ? -1f : 1f) * (W * 0.5f - 2.4f), Hh - 3.2f, -L * 0.5f + 6f + i * 6.5f), new Vector3(0.04f, 4f, 1.4f));
            // The glass roof: a grid of panes on iron ribs, the night sky beyond.
            P(PrimitiveType.Cube, "Night sky", new Color(0.03f, 0.04f, 0.1f, 1f), new Vector3(0f, Hh + 6f, 0f), new Vector3(W * 3f, 0.2f, L * 2f));
            P(PrimitiveType.Sphere, "Moon", new Color(1f, 0.97f, 0.85f, 1f), new Vector3(-6f, Hh + 5.5f, 10f), Vector3.one * 3f);
            for (int i = 0; i < 12; i++)
                P(PrimitiveType.Cube, "Roof rib", new Color(0.1f, 0.1f, 0.12f, 1f), new Vector3(0f, Hh, -L * 0.5f + i * (L / 11f)), new Vector3(W, 0.25f, 0.2f));
            for (int i = -3; i <= 3; i++)
                P(PrimitiveType.Cube, "Roof rib", new Color(0.1f, 0.1f, 0.12f, 1f), new Vector3(i * (W / 7f), Hh, 0f), new Vector3(0.2f, 0.25f, L));
            P(PrimitiveType.Cube, "Roof glass", new Color(0.4f, 0.55f, 0.8f, 0.12f), new Vector3(0f, Hh, 0f), new Vector3(W, 0.04f, L));
            // The stand, its rope barrier and the sign.
            P(PrimitiveType.Cube, "Stand", new Color(0.36f, 0.3f, 0.24f, 1f), new Vector3(0f, MusStand.y * 0.5f, MusStand.z), new Vector3(8f, MusStand.y, 9f));
            P(PrimitiveType.Cube, "Stand trim", trim, new Vector3(0f, MusStand.y + 0.03f, MusStand.z), new Vector3(8.2f, 0.06f, 9.2f));
            for (int i = 0; i < 6; i++)
            {
                float x = -4.5f + i * 1.8f;
                P(PrimitiveType.Cylinder, "Rope post", new Color(0.75f, 0.62f, 0.25f, 1f), new Vector3(x, 0.5f, MusStand.z - 5.4f), new Vector3(0.12f, 0.5f, 0.12f));
                if (i < 5) P(PrimitiveType.Cube, "Rope", new Color(0.55f, 0.08f, 0.1f, 1f), new Vector3(x + 0.9f, 0.82f, MusStand.z - 5.4f), new Vector3(1.8f, 0.07f, 0.07f));
            }
            P(PrimitiveType.Cube, "Sign post", new Color(0.2f, 0.15f, 0.1f, 1f), new Vector3(-6.8f, 0.45f, MusStand.z - 4.8f), new Vector3(0.12f, 0.9f, 0.12f));
            P(PrimitiveType.Cube, "Sign", new Color(0.12f, 0.1f, 0.08f, 1f), new Vector3(-6.8f, 1.25f, MusStand.z - 4.95f), new Vector3(2.1f, 0.8f, 0.05f), new Vector3(-15f, 0f, 0f));
            var txt = new GameObject("Sign words");
            txt.transform.SetParent(musHall, false);
            txt.transform.localPosition = new Vector3(-6.8f, 1.27f, MusStand.z - 4.99f);
            txt.transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);
            musSign = txt.AddComponent<TextMesh>();
            musSign.text = "TYRANNOSAURUS REX\nLate Cretaceous";
            musSign.anchor = TextAnchor.MiddleCenter; musSign.alignment = TextAlignment.Center;
            musSign.characterSize = 0.055f; // (fills about half the 2.1 m board; 0.022 was a tiny line in v22) musSign.fontSize = 64; musSign.color = new Color(0.95f, 0.85f, 0.55f);
            GorillaCutSet.DepthTested(musSign);
            // Light: cold moonlight from above, warm lamps by the stand, a dim fill. Its eyes light up when it wakes.
            void Lamp(Vector3 at, Color c, float range, float inten)
            {
                var g = new GameObject("Museum light"); g.transform.SetParent(musHall, false); g.transform.localPosition = at;
                var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.range = range; l.intensity = inten; l.shadows = LightShadows.None;
            }
            Lamp(new Vector3(0f, Hh - 1f, 6f), new Color(0.55f, 0.68f, 1f), 30f, 2.2f);
            Lamp(new Vector3(0f, Hh - 1f, -10f), new Color(0.55f, 0.68f, 1f), 30f, 1.8f);
            Lamp(new Vector3(-3.5f, 1.2f, MusStand.z - 5.6f), new Color(1f, 0.75f, 0.45f), 12f, 1.5f); // (2.4 washed out the sign close-up)
            Lamp(new Vector3(3.5f, 1.2f, MusStand.z - 5.6f), new Color(1f, 0.75f, 0.45f), 12f, 2.4f);
            Lamp(new Vector3(0f, 3f, -18f), new Color(0.6f, 0.6f, 0.7f), 20f, 1f);
            var eye = new GameObject("Rex eyes"); made.Add(eye);
            musEyeL = eye.AddComponent<Light>(); musEyeL.type = LightType.Point; musEyeL.color = new Color(1f, 0.85f, 0.2f); musEyeL.range = 4f; musEyeL.intensity = 0f;
        }

        /// Poses the T-Rex: standing at `at` (hall frame) facing `face`, walking (step clock), roaring (0..1),
        /// lunging (0..1), jaw open (0..1).
        private void PoseRex(float clock, Vector3 at, Vector3 face, float roar, float lunge, float open, bool walking)
        {
            if (trex == null) return;
            foreach (var kv in trexRest) kv.Key.localRotation = kv.Value;
            face.y = 0f; face = face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.back;
            Vector3 right = Vector3.Cross(Vector3.up, face);
            float bob = -0.05f * musH - (walking ? 0.025f * musH * Mathf.Abs(Mathf.Cos(clock * Mathf.PI)) : 0f);
            Quaternion baseRot = Quaternion.LookRotation(face) * trexFix;
            Vector3 world = MusAt(at.x, at.y, at.z);
            trex.SetPositionAndRotation(world + Vector3.up * bob, baseRot);
            float sway = walking ? Mathf.Sin(clock * Mathf.PI) : 0f;
            Turn(TB("Hips"), Quaternion.AngleAxis(4f * sway, face));
            for (int i = 0; i < 6; i++)
                Turn(TB("Tail" + (i + 1)), Quaternion.AngleAxis((walking ? 6f + 2f * i : 0f) * Mathf.Sin(clock * Mathf.PI - i * 0.7f), Vector3.up));
            Turn(TB("Spine2"), Quaternion.AngleAxis(-5f * roar, right));
            Turn(TB("Neck"), Quaternion.AngleAxis(-16f * roar + 3f * roar * Mathf.Sin(musStepClock * 40f), right));
            if (lunge > 0f)
            {
                var hips = TB("Hips");
                Vector3 pivot = hips != null ? hips.position : trex.position;
                Quaternion tip = Quaternion.AngleAxis(28f * lunge, right);
                trex.SetPositionAndRotation(pivot + tip * (trex.position - pivot), tip * trex.rotation);
                Turn(TB("Neck"), Quaternion.AngleAxis(16f * lunge, right));
            }
            var jaw = TB("Jaw"); var head = TB("Head");
            if (jaw != null && head != null) Swing(jaw, jaw.rotation * trexJawDir, head.rotation * trexHeadDir, (1f - open) * 30f);
            // Legs: each foot swings forward and back under the hip, lifting on the way forward.
            for (int i = 0; i < 2; i++)
            {
                string s = i == 0 ? "L" : "R";
                var thigh = TB("Thigh" + s); var shin = TB("Shin" + s); var foot = TB("Foot" + s);
                if (thigh == null || shin == null || foot == null) continue;
                // trexNeutral was learnt facing +Z at the origin: turn it to this facing, at this spot.
                Vector3 local = trexNeutral[i];
                Vector3 target = world + Quaternion.LookRotation(face) * new Vector3(local.x, 0f, local.z);
                target.y = world.y + local.y;
                if (walking)
                {
                    float p = clock * Mathf.PI + i * Mathf.PI;
                    target += face * Mathf.Sin(p) * trexLeg * 0.42f;
                    target.y += Mathf.Max(0f, Mathf.Cos(p)) * trexLeg * 0.2f;
                }
                TwoBoneIK(thigh, shin, foot, target);
                foot.rotation = baseRot * trexFootRest[i];
            }
            Turn(TB("ArmL"), Quaternion.AngleAxis(10f * Mathf.Sin(musStepClock * 5f), right));
            Turn(TB("ArmR"), Quaternion.AngleAxis(10f * Mathf.Sin(musStepClock * 5f + 1.3f), right));
            if (musEyeL != null && head != null) musEyeL.transform.position = head.position + face * 0.3f * trexUnit + Vector3.up * 0.1f * trexUnit;
        }

        private void Museum(float t)
        {
            musStepClock = t;
            if (musStep == 0 && t > MusWhip)
            {
                musStep = 1;
                Vector3 at = spot + Vector3.up * victim.height * 0.5f;
                Burst(at, 24, Color.white, new Color(0.6f, 1f, 0.5f), 7f, 0.25f * S, 0f, true, 0.5f);
                GorillaSuperFx.Flash(at, Color.white, 2f, 0.25f);
                victim.VictimMove(1.2f, "Thrown", "HitHead");
            }
            if (musStep == 1 && t > MusCrash)
            {
                musStep = 2;
                // Glass everywhere (falling with them).
                Vector3 hole = MusAt(MusLandSpot.x, HallHeight, MusLandSpot.z);
                Burst(hole, 40, new Color(0.7f, 0.85f, 1f), Color.white, 4f, 0.18f, 6f, true, 1.4f);
            }
            if (musStep == 2 && t > MusLand)
            {
                musStep = 3;
                Burst(MusAt(MusLandSpot.x, 0.1f, MusLandSpot.z), 22, new Color(0.6f, 0.58f, 0.55f), new Color(0.4f, 0.38f, 0.36f), 3f, 0.35f, 2f, false, 0.9f);
                victim.VictimMove(1f, "Dizzy", "HitHead");
            }
            if (musStep == 3 && t > MusWake) { musStep = 4; }
            if (musStep == 4 && t > MusRoar) { musStep = 5; winner?.Announce("ROOOAAARRR!"); victim.VictimMove(1.1f, "HitHead", "Dizzy"); }
            if (musStep == 5 && t > MusRun) { musStep = 6; victim.VictimMove(1.6f, "Run", "Walk"); }
            if (musStep == 6 && t > MusBite) { musStep = 7; Hide(); Burst(MusAt(MusCaught.x, 1f, MusCaught.z), 16, Color.white, new Color(1f, 0.95f, 0.6f), 3f, 0.2f, 0f, true, 0.5f); }
            if (musStep == 7 && t > MusBurp)
            {
                musStep = 8;
                var head = TB("Head");
                Vector3 m = head != null ? TRexMouth() : MusAt(0f, 5f, 0f);
                Burst(m, 30, new Color(0.75f, 0.9f, 0.55f), new Color(1f, 1f, 0.8f), 2.5f, 0.5f, -0.5f, false, 1.2f);
                winner?.Announce("*BUUURP!*");
            }
            if (musStep == 8 && t > MusFrozen - 0.3f)
            {
                musStep = 9;
                if (musSign != null) musSign.text = "TYRANNOSAURUS REX\nNow with " + (victim.displayName ?? "a snack").ToUpperInvariant() + " inside";
            }
            if (musStep == 9 && t > MusArena) { musStep = 10; winner?.FinisherMove(1f, "Taunt", "Roar", "Idle"); winner?.Announce("EXTINCT!"); }
        }

        private void MuseumLate(float t)
        {
            // Fog off while we're in the hall (it's far from the arena), back on in the arena.
            bool inHall = t >= MusIn && t < MusArena;
            if (inHall && !musFogSaved) { musFogWas = RenderSettings.fog; musFogSaved = true; RenderSettings.fog = false; }
            if (!inHall && musFogSaved) { RenderSettings.fog = musFogWas; musFogSaved = false; }

            // The T-Rex.
            Vector3 standFace = Vector3.back;
            Vector3 caught = MusCaught + new Vector3(0f, 0f, 3.6f);
            if (t < MusRun)
            {
                float roar = Ease(MusRoar - 0.1f, MusRoar + 0.15f, t) * (1f - Ease(MusRun - 0.15f, MusRun, t));
                float wake = Ease(MusWake, MusWake + 0.3f, t);
                Vector3 look = Vector3.Slerp(standFace, (MusLandSpot - MusStand).normalized, wake);
                PoseRex(0f, MusStand, look, roar, 0f, Mathf.Max(roar, 0.05f), false);
                if (musEyeL != null) musEyeL.intensity = wake * 3f;
            }
            else if (t < MusBack)
            {
                // Off the stand and down the hall after them; the lunge, the bite, the gulp, the burp.
                float k = Mathf.Clamp01((t - MusRun) / (MusLunge - MusRun));
                Vector3 pos = Vector3.Lerp(MusStand, caught, k);
                pos.y = Mathf.Lerp(MusStand.y, 0f, Mathf.Clamp01(k * 5f));
                musRexPos = pos;
                float lunge = Ease(MusLunge, MusBite, t) * (1f - Ease(MusGulp, MusBurp, t));
                float open = t < MusLunge ? 0.25f : t < MusBite ? 0.95f : t < MusGulp ? 0f : t < MusBurp + 0.3f ? Mathf.Max(0f, Mathf.Sin((t - MusBurp + 0.05f) * 8f)) * 0.8f : 0.1f;
                PoseRex((t - MusRun) * 3.2f, pos, Vector3.back, 0f, lunge, open, t < MusLunge);
            }
            else
            {
                // Back onto its stand (rough: it glides back) and frozen still, as if nothing happened.
                float k = Ease(MusBack, MusFrozen, t);
                Vector3 pos = Vector3.Lerp(musRexPos, MusStand, k);
                PoseRex(t < MusFrozen ? (t - MusBack) * 2.5f : 0f, pos, Vector3.Slerp(Vector3.forward, standFace, Ease(MusFrozen - 0.3f, MusFrozen, t)), 0f, 0f, 0.05f, t < MusFrozen);
                if (musEyeL != null) musEyeL.intensity = 3f * (1f - Ease(MusFrozen - 0.2f, MusFrozen + 0.2f, t));
            }

            // Them.
            if (t > MusWhip && !hidden)
            {
                musMovedPos = victim.transform.position; musMovedRot = victim.transform.rotation; musMoved = true;
                Vector3 p; Quaternion r;
                Vector3 land = MusAt(MusLandSpot.x, 0f, MusLandSpot.z);
                if (t < MusIn)
                {
                    float u = t - MusWhip;
                    p = musFrom + musFwd * 14f * u + Vector3.up * (0.4f + 22f * u);
                    r = Quaternion.LookRotation(-musFwd) * Quaternion.Euler(-40f - 500f * u, 0f, 0f);
                }
                else if (t < MusLand)
                {
                    // Down through the glass roof.
                    float k = Mathf.Clamp01((t - MusIn) / (MusLand - MusIn));
                    p = Vector3.Lerp(land + Vector3.up * (HallHeight + 3f), land, k * k);
                    r = Quaternion.Euler(-120f - 520f * k, 30f, 0f);
                }
                else if (t < MusRun)
                {
                    p = land;
                    Vector3 toRex = MusAt(MusStand.x, 0f, MusStand.z) - land; toRex.y = 0f;
                    r = Quaternion.LookRotation(t < MusRoar ? -toRex : toRex);
                }
                else
                {
                    // Running for it, down the hall (it gains on them).
                    // A quick start, then a steady pace that matches the run clip's stride (the easing-out had their feet
                    // sliding as they slowed), facing the way they run (it faced the world's -Z, not down the hall).
                    float k = Mathf.Clamp01((t - MusRun) / (MusBite - MusRun));
                    float go = k < 0.12f ? k * k / 0.24f : k - 0.06f;
                    Vector3 runTo = MusAt(MusCaught.x, 0f, MusCaught.z);
                    p = Vector3.Lerp(land, runTo, go / 0.94f);
                    Vector3 runDir = runTo - land; runDir.y = 0f;
                    r = Quaternion.LookRotation(runDir.sqrMagnitude > 1e-4f ? runDir.normalized : Vector3.back);
                }
                victim.transform.SetPositionAndRotation(p, Quaternion.identity);
                if (victim.body != null) victim.body.rotation = r;
            }
            MuseumShot(t);
        }

        private void MuseumShot(float t)
        {
            ShotFov = 0f;
            if (t > MusEnd) { HasShot = false; return; }
            if (t < MusIn)
            {
                Vector3 me = winner != null ? winner.transform.position : spot - musSide * 2f;
                ShotPos = Vector3.Lerp(me, spot, 0.5f) - musFwd * 6.5f * S + Vector3.up * 1.2f * S;
                ShotLook = Vector3.Lerp(me, spot, 0.5f) + Vector3.up * (1.2f + Mathf.Max(0f, t - MusWhip) * 8f) * S;
            }
            else if (t < MusLand + 0.25f)
            {
                // From the floor looking up: the roof bursts and they come down at us.
                ShotPos = MusAt(MusLandSpot.x - 4f, 1.6f, MusLandSpot.z - 10f); ShotLook = MusAt(MusLandSpot.x, 5f, MusLandSpot.z);
                ShotFov = 60f;
            }
            else if (t < MusWake + 0.35f)
            {
                // Dazed at its feet: the T-Rex towers behind them, still as stone.
                ShotPos = MusAt(-2.5f, 1.3f, MusLandSpot.z - 7.5f); ShotLook = MusAt(0.5f, 3.2f, MusStand.z);
                ShotFov = 50f;
            }
            else if (t < MusRun)
            {
                // Low, on its head: the eyes light, the roar.
                var head = TB("Head");
                Vector3 h = head != null ? head.position : MusAt(0f, 6f, MusStand.z);
                ShotPos = MusAt(3.5f, 1f, MusStand.z - 9f); ShotLook = h;
                ShotFov = 45f;
            }
            else if (t < MusBite + 0.2f)
            {
                // Side on, down the hall: running for it, the T-Rex thundering after.
                Vector3 c = victim != null && !hidden ? victim.transform.position : MusAt(MusCaught.x, 0f, MusCaught.z);
                // Both in frame: the look sits between them, a bit toward the runner, at chest height.
                Vector3 rx = trex != null ? trex.position : c + Vector3.forward * 6f;
                Vector3 mid = Vector3.Lerp(c, rx, 0.35f); mid.y = MuseumAt.y + 2.2f;
                ShotPos = new Vector3(MuseumAt.x + HallWidth * 0.5f - 4.2f, MuseumAt.y + 2.6f, mid.z - 5f); // inside the row of glass cases
                ShotLook = mid;
                ShotFov = 62f;
            }
            else if (t < MusFrozen)
            {
                // The gulp and the burp, then back to its stand.
                Vector3 r = trex != null ? trex.position : MusAt(0f, 0f, 0f);
                ShotPos = MusAt(-3f, 2f, r.z - MuseumAt.z - 12f); ShotLook = r + Vector3.up * musH * 0.6f;
                ShotFov = 55f;
            }
            else if (t < MusArena)
            {
                // The new sign, the T-Rex frozen behind it.
                ShotPos = MusAt(-6.8f, 1.4f, MusStand.z - 7.7f); ShotLook = MusAt(-6.8f, 1.3f, MusStand.z - 4.9f); // square on, the whole board in frame
                ShotFov = 40f;
                // (sign moved 1.2 m out past the rope: in v19 the end rope post, lit from a metre away, was a white blob over the words)
            }
            else
            {
                // Back in the arena: Intaragias roars.
                Vector3 me = winner != null ? winner.transform.position : spot;
                float h = winner != null ? winner.height : 2.74f;
                ShotPos = me - musFwd * h * 1.9f + musSide * h * 0.5f + Vector3.up * h * 0.55f; ShotLook = me + Vector3.up * h * 0.6f;
            }
            HasShot = true;
        }

        private void UnmoveMuseumVictim()
        {
            if (!musMoved || victim == null) return;
            musMoved = false;
            victim.transform.SetPositionAndRotation(musMovedPos, musMovedRot);
        }

        private void ReleaseMuseum()
        {
            if (musFogSaved) { RenderSettings.fog = musFogWas; musFogSaved = false; }
        }
    }
}
