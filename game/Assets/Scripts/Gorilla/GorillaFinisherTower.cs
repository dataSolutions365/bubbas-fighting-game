using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Tower of the Moon (Phantom Warrior's LIGHTS OUT; Preston 12-27 "let's build that out and see", first version),
    /// a martial arts movie: one spinning kick sends them flying backwards out of the arena and through the paper wall
    /// of a tall Japanese tower at night. He leaps in after them and kicks them up through the ceiling, floor after
    /// floor, until they burst out through the roof tiles under a giant full moon. He appears above them, one bright
    /// sword flash, and a last kick sends them falling away into the clouds far below until they're gone. He lands on
    /// the roof and sheathes his sword as the top of the tower slides apart behind him. Kid-safe: no blood, a flash
    /// of light and a fall into the clouds. Filmed like a movie: its own shots, hard cuts. Built far below the arena.
    public partial class GorillaFinisher
    {
        private const float TwKick = 0.45f, TwIn = 1.0f, TwBurst = 1.05f, TwLand = 1.45f, TwUp1 = 1.75f, TwUp2 = 2.45f,
            TwUp3 = 3.15f, TwRoof = 3.55f, TwApex = 4.0f, TwAbove = 4.1f, TwFlash = 4.45f, TwFall = 4.65f, TwGone = 6.1f,
            TwLandRoof = 6.3f, TwSheathe = 6.6f, TwSplit = 6.9f, TwEnd = 9f;

        private static readonly Vector3 TowerAt = new Vector3(400f, -600f, 0f);
        private const float TwFloor = 4.5f; // one storey
        private const int TwFloors = 4;

        private Transform twSet, twTopL, twTopR, twFlashFx;
        private readonly List<Transform> twCeilings = new List<Transform>();
        private int twStep;
        private bool twMoved, twWinnerMoved, twFogSaved, twFogWas;
        private Vector3 twMovedPos, twWinnerPos, twFrom, twFwd, twSide;
        private Quaternion twMovedRot, twWinnerRot;

        private Vector3 TwAt(float x, float y, float z) => TowerAt + new Vector3(x, y, z);
        private float TwRoofY => TwFloors * TwFloor;

        private void BeginTower()
        {
            twStep = 0; twMoved = twWinnerMoved = twFogSaved = false; twCeilings.Clear();
            var cam = Camera.main;
            Vector3 f = cam != null ? cam.transform.forward : Vector3.forward; f.y = 0f;
            twFwd = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            twSide = Vector3.Cross(Vector3.up, twFwd);
            twFrom = spot;
            BuildTower();
            victim.HoldPose(false);
            winner?.FinisherMove(1.2f, "HurricaneKick", "SpinKick", "Roundhouse", "Kick");
            winner?.Announce("YOUR LESSON BEGINS.");
        }

        private void BuildTower()
        {
            twSet = new GameObject("Moon tower").transform;
            twSet.position = TowerAt;
            made.Add(twSet.gameObject);
            Transform P(PrimitiveType t, string n, Color c, Vector3 at, Vector3 size, Vector3 euler = default, Transform parent = null)
            {
                var s = Shape(t, n, c);
                LitSolid(s, c);
                s.SetParent(parent != null ? parent : twSet, false);
                s.localPosition = at; s.localScale = size; s.localRotation = Quaternion.Euler(euler);
                return s;
            }
            var wood = new Color(0.32f, 0.17f, 0.1f, 1f);
            var red = new Color(0.6f, 0.08f, 0.06f, 1f);
            var paper = new Color(0.95f, 0.86f, 0.62f, 1f);
            var tile = new Color(0.12f, 0.14f, 0.2f, 1f);
            const float R = 5f; // half the room's width
            // Night sky all round, a giant moon, clouds far below the top.
            P(PrimitiveType.Sphere, "Night sky", new Color(0.02f, 0.03f, 0.08f, 1f), new Vector3(0f, 10f, 0f), Vector3.one * 240f);
            P(PrimitiveType.Sphere, "Moon", new Color(1f, 0.96f, 0.82f, 1f), new Vector3(-25f, TwRoofY + 22f, 70f), Vector3.one * 34f);
            P(PrimitiveType.Sphere, "Moon glow", new Color(1f, 0.9f, 0.7f, 0.12f), new Vector3(-25f, TwRoofY + 22f, 69f), Vector3.one * 48f);
            var rnd = new System.Random(8);
            for (int i = 0; i < 70; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = 12f + (float)rnd.NextDouble() * 70f;
                float s = 6f + (float)rnd.NextDouble() * 12f;
                P(PrimitiveType.Sphere, "Cloud", new Color(0.55f, 0.58f, 0.7f, 0.9f), new Vector3(Mathf.Cos(a) * d, 4f + (float)rnd.NextDouble() * 4f, Mathf.Sin(a) * d), new Vector3(s, s * 0.3f, s * 0.8f));
            }
            for (int i = 0; i < 60; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, el = 0.2f + (float)rnd.NextDouble() * 1.2f;
                P(PrimitiveType.Sphere, "Star", Color.white, new Vector3(Mathf.Cos(a) * 110f * Mathf.Cos(el), 10f + 110f * Mathf.Sin(el), Mathf.Sin(a) * 110f * Mathf.Cos(el)), Vector3.one * 0.5f);
            }
            for (int k = 0; k < TwFloors; k++)
            {
                float y = k * TwFloor;
                var floor = P(PrimitiveType.Cube, "Floor", wood, new Vector3(0f, y - 0.1f, 0f), new Vector3(R * 2f, 0.2f, R * 2f));
                if (k > 0) twCeilings.Add(floor); // the floor above is the ceiling they're kicked through
                // Red pillars at the corners and mid-walls; paper screen walls between them, lit warm from inside.
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f * Mathf.Deg2Rad;
                    Vector3 c = new Vector3(Mathf.Round(Mathf.Cos(a) * 1.4f), 0f, Mathf.Round(Mathf.Sin(a) * 1.4f)) * R * 0.95f; // corners and mid-walls
                    P(PrimitiveType.Cube, "Pillar", red, new Vector3(c.x, y + TwFloor * 0.5f, c.z), new Vector3(0.35f, TwFloor, 0.35f));
                }
                for (int side = 0; side < 4; side++)
                {
                    Quaternion q = Quaternion.Euler(0f, side * 90f, 0f);
                    // The camera side of the bottom floor (-Z) is the paper wall they come in through: left out, it bursts.
                    bool entry = k == 0 && side == 2;
                    for (int j = -2; j <= 2; j++)
                    {
                        var pane = P(PrimitiveType.Cube, entry ? "Paper (burst)" : "Paper", paper, q * new Vector3(j * R * 0.38f, y + TwFloor * 0.45f, R), new Vector3(R * 0.36f, TwFloor * 0.8f, 0.04f), new Vector3(0f, side * 90f, 0f));
                        if (entry) pane.gameObject.SetActive(false);
                        P(PrimitiveType.Cube, "Lattice", wood, q * new Vector3(j * R * 0.38f, y + TwFloor * 0.45f, R - 0.03f), new Vector3(0.06f, TwFloor * 0.8f, 0.06f), new Vector3(0f, side * 90f, 0f));
                    }
                    P(PrimitiveType.Cube, "Rail", wood, q * new Vector3(0f, y + TwFloor * 0.45f, R - 0.03f), new Vector3(R * 2f, 0.06f, 0.06f), new Vector3(0f, side * 90f, 0f));
                    // The tier's roof, sweeping out past the walls (two slopes, upturned corners).
                    P(PrimitiveType.Cube, "Eave", tile, q * new Vector3(0f, y + TwFloor - 0.1f, R + 1.3f), new Vector3(R * 2f + 3.2f, 0.18f, 2.8f), new Vector3(-22f, side * 90f, 0f));
                    P(PrimitiveType.Cube, "Eave trim", red, q * new Vector3(0f, y + TwFloor - 0.62f, R + 2.55f), new Vector3(R * 2f + 3.4f, 0.1f, 0.1f), new Vector3(0f, side * 90f, 0f));
                }
                // Lanterns inside and out.
                P(PrimitiveType.Sphere, "Lantern", new Color(1f, 0.55f, 0.2f, 1f), new Vector3(-R * 0.6f, y + TwFloor - 1f, -R * 0.6f), new Vector3(0.5f, 0.7f, 0.5f));
                var lg = new GameObject("Lantern light"); lg.transform.SetParent(twSet, false); lg.transform.localPosition = new Vector3(0f, y + TwFloor - 1.2f, 0f);
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.62f, 0.3f); l.range = 11f; l.intensity = 2.2f; l.shadows = LightShadows.None;
            }
            // The top: a steep roof in two halves (they slide apart at the end), its ridge and a golden finial.
            float ry = TwRoofY;
            P(PrimitiveType.Cube, "Roof floor", wood, new Vector3(0f, ry - 0.1f, 0f), new Vector3(R * 2f, 0.2f, R * 2f));
            twTopL = new GameObject("Roof top L").transform; twTopL.SetParent(twSet, false); twTopL.localPosition = new Vector3(-0.01f, ry, 0f);
            twTopR = new GameObject("Roof top R").transform; twTopR.SetParent(twSet, false); twTopR.localPosition = new Vector3(0.01f, ry, 0f);
            P(PrimitiveType.Cube, "Roof slope", tile, new Vector3(-R * 0.5f, 1.4f, 0f), new Vector3(R * 1.25f, 0.25f, R * 2.4f), new Vector3(0f, 0f, 30f), twTopL);
            P(PrimitiveType.Cube, "Roof slope", tile, new Vector3(R * 0.5f, 1.4f, 0f), new Vector3(R * 1.25f, 0.25f, R * 2.4f), new Vector3(0f, 0f, -30f), twTopR);
            P(PrimitiveType.Cube, "Ridge", red, new Vector3(-0.15f, 2.85f, 0f), new Vector3(0.3f, 0.3f, R * 2.4f), default, twTopL);
            P(PrimitiveType.Cube, "Ridge", red, new Vector3(0.15f, 2.85f, 0f), new Vector3(0.3f, 0.3f, R * 2.4f), default, twTopR);
            P(PrimitiveType.Cylinder, "Finial", new Color(0.9f, 0.7f, 0.25f, 1f), new Vector3(-0.1f, 3.8f, 0f), new Vector3(0.18f, 1f, 0.18f), default, twTopL);
            // Moonlight.
            var mg = new GameObject("Moonlight"); mg.transform.SetParent(twSet, false); mg.transform.localPosition = new Vector3(-12f, ry + 14f, 18f);
            var ml = mg.AddComponent<Light>(); ml.type = LightType.Point; ml.color = new Color(0.65f, 0.75f, 1f); ml.range = 60f; ml.intensity = 2.4f; ml.shadows = LightShadows.None;
            // And the moon itself lighting the whole rooftop from the side, so he's never only a silhouette up there.
            var dl = new GameObject("Moonlight wide"); dl.transform.SetParent(twSet, false);
            dl.transform.localRotation = Quaternion.LookRotation(new Vector3(25f, -22f, -70f).normalized);
            var dml = dl.AddComponent<Light>(); dml.type = LightType.Directional; dml.color = new Color(0.7f, 0.78f, 1f); dml.intensity = 1.1f; dml.shadows = LightShadows.None;
            // The sword flash: a long thin white streak, shown for a moment.
            twFlashFx = Shape(PrimitiveType.Cube, "Sword flash", new Color(1f, 1f, 1f, 1f));
            twFlashFx.gameObject.SetActive(false);
        }

        /// Where they are: kicked out of the arena, in through the paper wall, up through each floor, out of the roof,
        /// hanging under the moon, then falling away into the clouds.
        private Vector3 TwVictimAt(float t, out Quaternion rot)
        {
            Quaternion spinBack(float d) => Quaternion.LookRotation(-twFwd) * Quaternion.Euler(-d, 0f, 0f);
            if (t < TwIn) { float u = t - TwKick; rot = spinBack(40f + 520f * u); return twFrom + twFwd * 24f * u + Vector3.up * (0.6f + 2.5f * u); }
            Vector3 outside = TwAt(0f, 0.5f, -9f), inFloor = TwAt(0f, 0f, 0.6f);
            if (t < TwBurst) { rot = Quaternion.identity; return outside; }
            if (t < TwLand) { float k = (t - TwBurst) / (TwLand - TwBurst); rot = Quaternion.Euler(-60f - 300f * k, 0f, 0f); return Vector3.Lerp(outside, inFloor, k) + Vector3.up * 1.2f * k * (1f - k); }
            float[] ups = { TwUp1, TwUp2, TwUp3 };
            for (int i = 0; i < 3; i++)
            {
                float a = ups[i], b = i < 2 ? ups[i + 1] : TwRoof;
                float yA = i * TwFloor, yB = (i + 1) * TwFloor;
                if (t < a) { rot = Quaternion.identity; return TwAt(0f, yA, 0.6f); } // dazed on this floor, waiting for the kick
                if (t < a + 0.32f) { float k = (t - a) / 0.32f; rot = Quaternion.Euler(-90f + 40f * Mathf.Sin(k * 6f), 0f, 0f); return TwAt(0f, Mathf.Lerp(yA, yB, k * (2f - k)) + 0.6f * Mathf.Sin(k * Mathf.PI), 0.6f); }
                if (t < b) { rot = Quaternion.identity; return TwAt(0f, yB, 0.6f); }
            }
            float ry = TwRoofY;
            if (t < TwApex) { float k = (t - TwRoof) / (TwApex - TwRoof); rot = Quaternion.Euler(-90f - 200f * k, 0f, 0f); return TwAt(0f, ry + 7f * k * (2f - k), 0.6f); }
            if (t < TwFall) { float k = (t - TwApex) / (TwFall - TwApex); rot = Quaternion.Euler(-290f - 30f * k, 0f, 0f); return TwAt(0f, ry + 7f + 0.4f * Mathf.Sin(k * Mathf.PI), 0.6f); } // hanging in the air, slow
            float u2 = (t - TwFall) / (TwGone - TwFall);
            rot = Quaternion.Euler(-320f - 600f * u2, 25f, 0f);
            return TwAt(0f, ry + 7f, 0.6f) + new Vector3(0f, -(3f * u2 + 26f * u2 * u2) * 1f, 0f) + Vector3.forward * 30f * u2 + Vector3.right * 6f * u2;
        }

        /// Where he is: still in the arena, then in through the hole after them, a leap up each floor (just below
        /// them as he kicks), above them in the moonlight, then landing on the roof.
        private Vector3 TwWinnerAt(float t)
        {
            float h = winner != null ? winner.height : 1.73f;
            if (t < TwBurst + 0.2f) return TwAt(0f, 0f, -12f); // out of sight
            if (t < TwUp1) return Vector3.Lerp(TwAt(0f, 0f, -6.5f), TwAt(0f, 0f, -1.4f), Mathf.SmoothStep(0f, 1f, (t - TwBurst - 0.2f) / (TwUp1 - TwBurst - 0.5f)));
            float[] ups = { TwUp1, TwUp2, TwUp3 };
            for (int i = 0; i < 3; i++)
            {
                float a = ups[i], b = i < 2 ? ups[i + 1] : TwRoof;
                if (t < b)
                {
                    // Leaps up through the hole after them and lands beside where they'll be.
                    float k = Mathf.Clamp01((t - a - 0.15f) / (b - a - 0.25f));
                    float y = Mathf.Lerp(i * TwFloor, (i + 1) * TwFloor, Mathf.SmoothStep(0f, 1f, k)) + 1.2f * Mathf.Sin(k * Mathf.PI);
                    return TwAt(0f, y, Mathf.Lerp(-1.4f, -1.4f, k));
                }
            }
            if (t < TwAbove) return TwAt(0f, -50f, 0f); // gone into the shadows
            if (t < TwLandRoof) return TwAt(0f, TwRoofY + 7f + h * 1.1f, -0.2f); // above them under the moon
            return TwAt(0f, TwRoofY + 2.95f, -2.2f); // on the roof ridge
        }

        private void Tower(float t)
        {
            if (twStep == 0 && t > TwKick)
            {
                twStep = 1;
                Vector3 at = spot + Vector3.up * victim.height * 0.55f;
                Burst(at, 24, Color.white, new Color(0.9f, 0.2f, 0.2f), 7f, 0.22f * S, 0f, true, 0.5f);
                GorillaSuperFx.Flash(at, Color.white, 2f, 0.25f);
                victim.VictimMove(1.2f, "Thrown", "HitHead");
            }
            if (twStep == 1 && t > TwBurst)
            {
                twStep = 2;
                Vector3 wall = TwAt(0f, TwFloor * 0.45f, -5f);
                Burst(wall, 50, new Color(0.95f, 0.86f, 0.62f), Color.white, 5f, 0.25f, 1.5f, false, 1.2f);
                Burst(wall, 16, new Color(0.32f, 0.17f, 0.1f), new Color(0.2f, 0.1f, 0.06f), 4f, 0.15f, 4f, false, 1f);
            }
            if (twStep == 2 && t > TwLand) { twStep = 3; victim.VictimMove(1f, "Dizzy", "HitHead"); winner?.FinisherMove(1f, "Walk", "Idle"); }
            float[] ups = { TwUp1, TwUp2, TwUp3 };
            for (int i = 0; i < 3; i++)
                if (twStep == 3 + i && t > ups[i])
                {
                    twStep = 4 + i;
                    winner?.FinisherMove(1.5f, i == 1 ? "Uppercut" : "Kick", "SpinKick", "Uppercut");
                    victim.VictimMove(1.2f, "Thrown", "HitHead");
                    Vector3 c = TwAt(0f, (i + 1) * TwFloor, 0.6f);
                    Burst(c, 30, new Color(0.35f, 0.2f, 0.12f), new Color(0.6f, 0.4f, 0.25f), 6f, 0.25f, 5f, false, 1f);
                    if (i < twCeilings.Count && twCeilings[i] != null) BreakCeiling(twCeilings[i]);
                    if (i == 0) winner?.Announce("UP!");
                    if (i == 1) winner?.Announce("UP!!");
                }
            if (twStep == 6 && t > TwRoof)
            {
                twStep = 7;
                Vector3 r = TwAt(0f, TwRoofY + 2f, 0.6f);
                Burst(r, 40, new Color(0.12f, 0.14f, 0.2f), new Color(0.3f, 0.32f, 0.4f), 8f, 0.3f, 6f, false, 1.4f);
                winner?.Announce("UP!!!");
            }
            if (twStep == 7 && t > TwAbove)
            {
                twStep = 8;
                Burst(TwWinnerAt(t) + Vector3.up * 0.9f, 30, new Color(0.15f, 0.12f, 0.2f), new Color(0.4f, 0.3f, 0.5f), 2f, 0.5f, -0.3f, false, 0.8f);
                winner?.FinisherMove(1.1f, "SwordHeavy", "SwordChop", "SpinKick");
                winner?.Announce("ONE CUT.");
            }
            if (twStep == 8 && t > TwFlash)
            {
                twStep = 9;
                Vector3 v = TwAt(0f, TwRoofY + 7.4f, 0.6f);
                GorillaSuperFx.Flash(v, Color.white, 4f, 0.3f);
                Burst(v, 40, Color.white, new Color(1f, 0.3f, 0.3f), 9f, 0.2f, 0f, true, 0.5f);
                twFlashFx.gameObject.SetActive(true);
                twFlashFx.position = v; twFlashFx.rotation = Quaternion.Euler(0f, 0f, 35f); twFlashFx.localScale = new Vector3(9f, 0.08f, 0.08f);
            }
            if (twStep == 9 && t > TwFall) { twStep = 10; twFlashFx.gameObject.SetActive(false); winner?.FinisherMove(1.3f, "Kick", "SpinKick"); }
            if (twStep == 10 && t > TwGone)
            {
                twStep = 11;
                Vector3 last = TwVictimAt(TwGone, out _);
                Hide();
                Burst(last, 30, new Color(0.7f, 0.72f, 0.85f), Color.white, 4f, 0.8f, -0.2f, false, 1.2f); // a puff of cloud where they vanish
            }
            if (twStep == 11 && t > TwSheathe) { twStep = 12; winner?.FinisherMove(1f, "SwordGuard", "Taunt", "Idle"); winner?.Announce("CLASS DISMISSED."); }
            if (twStep == 12 && t > TwSplit)
            {
                twStep = 13;
                Burst(TwAt(0f, TwRoofY + 1.5f, 0f), 30, new Color(0.12f, 0.14f, 0.2f), new Color(0.4f, 0.3f, 0.2f), 3f, 0.4f, 3f, false, 1.2f);
            }
        }

        /// Knocks a hole in a floor: the whole floor is swapped for four boards round a gap in the middle.
        private void BreakCeiling(Transform floor)
        {
            Vector3 c = floor.localPosition; float w = floor.localScale.x;
            var m = floor.GetComponent<Renderer>() != null ? floor.GetComponent<Renderer>().sharedMaterial : null;
            floor.gameObject.SetActive(false);
            const float gap = 2.2f;
            float side = (w - gap) * 0.5f;
            Vector3[] at = { new Vector3(-(gap + side) * 0.5f, 0f, 0f), new Vector3((gap + side) * 0.5f, 0f, 0f), new Vector3(0f, 0f, -(gap + side) * 0.5f), new Vector3(0f, 0f, (gap + side) * 0.5f) };
            Vector3[] size = { new Vector3(side, 0.2f, w), new Vector3(side, 0.2f, w), new Vector3(gap, 0.2f, side), new Vector3(gap, 0.2f, side) };
            for (int i = 0; i < 4; i++)
            {
                var b = Shape(PrimitiveType.Cube, "Broken floor", new Color(0.32f, 0.17f, 0.1f, 1f));
                b.SetParent(twSet, false); b.localPosition = c + at[i]; b.localScale = size[i];
                if (m != null) b.GetComponent<Renderer>().sharedMaterial = m;
            }
        }

        private void TowerLate(float t)
        {
            bool there = t >= TwIn;
            if (there && !twFogSaved) { twFogWas = RenderSettings.fog; twFogSaved = true; RenderSettings.fog = false; }
            if (t > TwKick && !hidden)
            {
                twMovedPos = victim.transform.position; twMovedRot = victim.transform.rotation; twMoved = true;
                Vector3 p = TwVictimAt(t, out var r);
                victim.transform.SetPositionAndRotation(p, Quaternion.identity);
                if (victim.body != null) victim.body.rotation = Quaternion.LookRotation(Vector3.back) * r;
            }
            if (there && winner != null)
            {
                twWinnerPos = winner.transform.position; twWinnerRot = winner.transform.rotation; twWinnerMoved = true;
                winner.transform.position = TwWinnerAt(t);
                Vector3 look = t < TwLandRoof ? Vector3.forward : Vector3.back;
                if (winner.body != null) winner.body.rotation = Quaternion.LookRotation(look);
            }
            // The tower's top slides apart behind him and tips away.
            if (t > TwSplit && twTopL != null)
            {
                float k = Ease(TwSplit, TwEnd - 0.4f, t);
                twTopL.localPosition = new Vector3(-0.01f - 3.2f * k, TwRoofY - 0.6f * k * k, 0f);
                twTopL.localRotation = Quaternion.Euler(0f, 0f, 14f * k);
                twTopR.localPosition = new Vector3(0.01f + 3.2f * k, TwRoofY - 0.6f * k * k, 0f);
                twTopR.localRotation = Quaternion.Euler(0f, 0f, -14f * k);
            }
            TowerShot(t);
        }

        private void TowerShot(float t)
        {
            ShotFov = 0f;
            if (t > TwEnd) { HasShot = false; return; }
            float h = winner != null ? winner.height : 1.73f;
            if (t < TwIn)
            {
                Vector3 me = winner != null ? winner.transform.position : spot - twSide * 2f;
                Vector3 mid = Vector3.Lerp(me, spot, 0.5f);
                ShotPos = mid - twSide * 5.5f * S + Vector3.up * 1.1f * S; ShotLook = mid + twFwd * 1.5f + Vector3.up * 1f * S;
            }
            else if (t < TwUp1)
            {
                // Inside the bottom floor: the paper wall bursts toward us... from behind them, then he strides in.
                ShotPos = TwAt(3.6f, 1.3f, 3.6f); ShotLook = TwAt(-0.4f, 1.2f, -2.5f);
                ShotFov = 58f;
            }
            else if (t < TwRoof)
            {
                // Up through the floors: low in a corner of the room above, looking down at the hole as they come up.
                int floor = t < TwUp2 ? 1 : t < TwUp3 ? 2 : 3;
                float y = floor * TwFloor;
                ShotPos = TwAt(3.8f, y + 0.6f, 3.8f); ShotLook = TwAt(0f, y + 1.6f, 0.2f);
                ShotFov = 60f;
            }
            else if (t < TwAbove)
            {
                // Outside, wide: the roof bursts open and they fly up under the moon.
                ShotPos = TwAt(10f, TwRoofY - 2f, -16f); ShotLook = TwAt(0f, TwRoofY + 4f, 0.6f);
                ShotFov = 50f;
            }
            else if (t < TwFall)
            {
                // Close, the moon behind: he's above them, the flash.
                ShotPos = TwAt(3.2f, TwRoofY + 6.2f, -6.5f); ShotLook = TwAt(0f, TwRoofY + 7.8f, 0.6f);
                ShotFov = 48f;
            }
            else if (t < TwLandRoof)
            {
                // From the roof's edge, looking down: they fall away into the clouds.
                ShotPos = TwAt(1.5f, TwRoofY + 9f, -3f);
                ShotLook = hidden ? TwAt(0f, 6f, 30f) : victim.transform.position;
                ShotFov = 55f;
            }
            else
            {
                // He stands on the ridge, the moon behind; the top of the tower slides apart.
                Vector3 me = TwWinnerAt(t);
                ShotPos = me + new Vector3(1.2f, h * 0.2f, -h * 3.4f); ShotLook = me + Vector3.up * h * 0.8f + Vector3.forward * 2f;
                ShotFov = 50f;
            }
            HasShot = true;
        }

        private void UnmoveTowerVictim()
        {
            if (twWinnerMoved && winner != null) winner.transform.SetPositionAndRotation(twWinnerPos, twWinnerRot);
            twWinnerMoved = false;
            if (!twMoved || victim == null) return;
            twMoved = false;
            victim.transform.SetPositionAndRotation(twMovedPos, twMovedRot);
        }

        private void ReleaseTower()
        {
            if (twFogSaved) { RenderSettings.fog = twFogWas; twFogSaved = false; }
        }
    }
}
