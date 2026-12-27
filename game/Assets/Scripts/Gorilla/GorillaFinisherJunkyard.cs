using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Scrapyard (Metal Zinc's LIGHTS OUT; Preston 12-27 "yeah, that works", first version): a giant crane magnet
    /// swings down into the arena, CLANG, they stick to it and it hauls them up and away... to a junkyard at night
    /// under floodlights, where it drops them among the wrecks. Metal Zinc spins in on his saws and slices through a
    /// tower of old cars; it topples down round them and buries them. The magnet lifts the whole heap into the
    /// crusher, which squashes it into one little cube; the cube drops onto a truck, and the truck drives off into
    /// the night. He waves it goodbye. Kid-safe: no one is hurt, they're just shipped away in a cube of scrap.
    /// Filmed like a movie: its own shots, hard cuts. Built far below the arena.
    public partial class GorillaFinisher
    {
        private const float JkMagnet = 0.2f, JkClang = 0.75f, JkAway = 1.45f, JkDrop = 1.95f, JkZinc = 2.2f, JkSaw = 2.6f,
            JkTopple = 3.0f, JkBuried = 3.6f, JkLift = 3.9f, JkIn = 4.7f, JkCrush = 4.9f, JkCube = 5.6f, JkTruck = 6.0f,
            JkOnTruck = 6.4f, JkDrive = 6.7f, JkWave = 7.2f, JkEnd = 9.2f;

        private static readonly Vector3 JunkAt = new Vector3(400f, -600f, 400f);
        private Transform jkSet, jkMagnet, jkChain, jkHeap, jkCrushL, jkCrushR, jkTruck, jkCube;
        private readonly List<Transform> jkTower = new List<Transform>();
        private readonly List<Vector3> jkTowerFrom = new List<Vector3>(), jkTowerTo = new List<Vector3>();
        private readonly List<Quaternion> jkTowerRotFrom = new List<Quaternion>(), jkTowerRotTo = new List<Quaternion>();
        private int jkStep;
        private bool jkMoved, jkWinnerMoved, jkFogSaved, jkFogWas;
        private Vector3 jkMovedPos, jkWinnerPos, jkFrom, jkFwd, jkSide;
        private Quaternion jkMovedRot, jkWinnerRot;

        private Vector3 JkAt(float x, float y, float z) => JunkAt + new Vector3(x, y, z);
        private static readonly Vector3 JkSpot = new Vector3(0f, 0f, 0f), JkCrusher = new Vector3(9f, 0f, 3f), JkTruckAt = new Vector3(9f, 0f, -4f);

        private void BeginJunkyard()
        {
            jkStep = 0; jkMoved = jkWinnerMoved = jkFogSaved = false;
            jkTower.Clear(); jkTowerFrom.Clear(); jkTowerTo.Clear(); jkTowerRotFrom.Clear(); jkTowerRotTo.Clear();
            var cam = Camera.main;
            Vector3 f = cam != null ? cam.transform.forward : Vector3.forward; f.y = 0f;
            jkFwd = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            jkSide = Vector3.Cross(Vector3.up, jkFwd);
            jkFrom = spot;
            BuildJunkyard();
            victim.HoldPose(false);
            winner?.FinisherMove(1f, "Taunt", "Flex", "Idle");
            winner?.Announce("TIME TO TAKE OUT THE TRASH!");
        }

        private void BuildJunkyard()
        {
            jkSet = new GameObject("Junkyard").transform;
            jkSet.position = JunkAt;
            made.Add(jkSet.gameObject);
            Transform P(PrimitiveType t, string n, Color c, Vector3 at, Vector3 size, Vector3 euler = default, Transform parent = null)
            {
                var s = Shape(t, n, c);
                LitSolid(s, c);
                s.SetParent(parent != null ? parent : jkSet, false);
                s.localPosition = at; s.localScale = size; s.localRotation = Quaternion.Euler(euler);
                return s;
            }
            var rnd = new System.Random(21);
            Color Rusty() { float k = (float)rnd.NextDouble(); return Color.Lerp(new Color(0.35f, 0.18f, 0.1f, 1f), new Color(0.25f, 0.3f, 0.36f, 1f), k); }
            P(PrimitiveType.Sphere, "Night sky", new Color(0.04f, 0.05f, 0.08f, 1f), Vector3.zero, Vector3.one * 240f);
            P(PrimitiveType.Sphere, "Moon", new Color(1f, 0.97f, 0.88f, 1f), new Vector3(-40f, 48f, 70f), Vector3.one * 14f);
            for (int i = 0; i < 70; i++)
            {
                float sa = (float)rnd.NextDouble() * Mathf.PI * 2f, el = 0.25f + (float)rnd.NextDouble() * 1.2f;
                P(PrimitiveType.Sphere, "Star", Color.white, new Vector3(Mathf.Cos(sa) * 110f * Mathf.Cos(el), 110f * Mathf.Sin(el), Mathf.Sin(sa) * 110f * Mathf.Cos(el)), Vector3.one * 0.5f);
            }
            var mlg = new GameObject("Moonlight wide"); mlg.transform.SetParent(jkSet, false);
            mlg.transform.localRotation = Quaternion.LookRotation(new Vector3(40f, -48f, -70f).normalized);
            var mll = mlg.AddComponent<Light>(); mll.type = LightType.Directional; mll.color = new Color(0.65f, 0.72f, 1f); mll.intensity = 0.8f; mll.shadows = LightShadows.None;
            P(PrimitiveType.Cube, "Dirt", new Color(0.2f, 0.17f, 0.13f, 1f), new Vector3(0f, -0.05f, 0f), new Vector3(120f, 0.1f, 120f));
            for (int i = 0; i < 25; i++)
                P(PrimitiveType.Cylinder, "Puddle", new Color(0.1f, 0.12f, 0.16f, 1f), new Vector3((float)rnd.NextDouble() * 40f - 20f, 0.01f, (float)rnd.NextDouble() * 40f - 20f), new Vector3(1f + (float)rnd.NextDouble() * 2f, 0.01f, 1f + (float)rnd.NextDouble() * 2f));
            // Heaps of wrecked cars round the yard, a chain fence, tyres, floodlights on poles.
            for (int i = 0; i < 60; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = 12f + (float)rnd.NextDouble() * 22f;
                int layer = rnd.Next(0, 3);
                P(PrimitiveType.Cube, "Wreck", Rusty(), new Vector3(Mathf.Cos(a) * d, 0.7f + layer * 1.3f, Mathf.Sin(a) * d), new Vector3(4f, 1.3f, 1.9f), new Vector3((float)rnd.NextDouble() * 14f - 7f, (float)rnd.NextDouble() * 180f, (float)rnd.NextDouble() * 14f - 7f));
            }
            for (int i = 0; i < 30; i++)
                P(PrimitiveType.Cylinder, "Tyre", new Color(0.06f, 0.06f, 0.06f, 1f), new Vector3((float)rnd.NextDouble() * 24f - 12f, 0.2f + rnd.Next(0, 4) * 0.35f, 8f + (float)rnd.NextDouble() * 6f), new Vector3(1f, 0.17f, 1f));
            for (int i = 0; i < 24; i++)
            {
                float a = i * 15f;
                P(PrimitiveType.Cube, "Fence", new Color(0.4f, 0.42f, 0.45f, 0.5f), Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 1.8f, 38f), new Vector3(10f, 3.6f, 0.05f), new Vector3(0f, a, 0f));
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = Quaternion.Euler(0f, 45f + i * 90f, 0f) * new Vector3(0f, 0f, 16f);
                P(PrimitiveType.Cylinder, "Light pole", new Color(0.2f, 0.2f, 0.22f, 1f), at + Vector3.up * 5f, new Vector3(0.25f, 5f, 0.25f));
                P(PrimitiveType.Cube, "Floodlight", new Color(1f, 0.95f, 0.75f, 1f), at + Vector3.up * 10.2f, new Vector3(1.4f, 0.6f, 0.4f), new Vector3(30f, 45f + i * 90f + 180f, 0f));
            }
            // The tower of cars he slices (stacked on the camera's left of where they land).
            for (int i = 0; i < 6; i++)
            {
                var car = P(PrimitiveType.Cube, "Tower car", Rusty(), new Vector3(-3.6f + (i % 2) * 0.3f, 0.7f + i * 1.35f, 1.5f), new Vector3(4f, 1.3f, 1.9f), new Vector3(0f, 80f + i * 7f, 0f));
                jkTower.Add(car);
                jkTowerFrom.Add(car.localPosition); jkTowerRotFrom.Add(car.localRotation);
                // Where each comes down: piled round where they stand.
                float a = i * 60f * Mathf.Deg2Rad;
                jkTowerTo.Add(new Vector3(Mathf.Cos(a) * 1.3f, 0.7f + (i / 3) * 1.1f, Mathf.Sin(a) * 1.1f));
                jkTowerRotTo.Add(Quaternion.Euler((float)rnd.NextDouble() * 30f - 15f, (float)rnd.NextDouble() * 180f, (float)rnd.NextDouble() * 40f - 20f));
            }
            jkHeap = new GameObject("Heap").transform; jkHeap.SetParent(jkSet, false); jkHeap.localPosition = JkSpot;
            // The crusher: a heavy frame, two great plates that close, a hopper.
            var steel = new Color(0.38f, 0.4f, 0.42f, 1f); var yellow = new Color(0.85f, 0.65f, 0.1f, 1f);
            P(PrimitiveType.Cube, "Crusher base", steel, JkCrusher + new Vector3(0f, 0.6f, 0f), new Vector3(6f, 1.2f, 4f));
            P(PrimitiveType.Cube, "Crusher frame", yellow, JkCrusher + new Vector3(0f, 4f, 2.1f), new Vector3(6.4f, 6f, 0.4f));
            P(PrimitiveType.Cube, "Crusher frame", yellow, JkCrusher + new Vector3(0f, 6.8f, 0f), new Vector3(6.4f, 0.5f, 4.4f));
            P(PrimitiveType.Cube, "Warning stripe", new Color(0.05f, 0.05f, 0.05f, 1f), JkCrusher + new Vector3(0f, 6.8f, -2.21f), new Vector3(6.4f, 0.2f, 0.02f));
            jkCrushL = P(PrimitiveType.Cube, "Crusher plate", steel, JkCrusher + new Vector3(-2.7f, 2.8f, 0f), new Vector3(0.5f, 3.2f, 3.6f));
            jkCrushR = P(PrimitiveType.Cube, "Crusher plate", steel, JkCrusher + new Vector3(2.7f, 2.8f, 0f), new Vector3(0.5f, 3.2f, 3.6f));
            // The truck: cab, flat bed, wheels.
            jkTruck = new GameObject("Truck").transform; jkTruck.SetParent(jkSet, false); jkTruck.localPosition = JkTruckAt;
            P(PrimitiveType.Cube, "Truck cab", new Color(0.12f, 0.3f, 0.55f, 1f), new Vector3(3.2f, 1.6f, 0f), new Vector3(2f, 2.2f, 2.4f), default, jkTruck);
            P(PrimitiveType.Cube, "Truck window", new Color(0.6f, 0.8f, 0.9f, 1f), new Vector3(4.21f, 2.1f, 0f), new Vector3(0.02f, 0.8f, 2f), default, jkTruck);
            P(PrimitiveType.Cube, "Truck bed", new Color(0.25f, 0.25f, 0.27f, 1f), new Vector3(-0.6f, 0.9f, 0f), new Vector3(5.2f, 0.3f, 2.4f), default, jkTruck);
            for (int i = 0; i < 6; i++)
                P(PrimitiveType.Cylinder, "Truck wheel", new Color(0.05f, 0.05f, 0.05f, 1f), new Vector3(i < 2 ? 3.2f : i < 4 ? -0.4f : -2.3f, 0.5f, i % 2 == 0 ? 1.25f : -1.25f), new Vector3(1f, 0.15f, 1f), new Vector3(90f, 0f, 0f), jkTruck);
            P(PrimitiveType.Sphere, "Headlight", new Color(1f, 1f, 0.8f, 1f), new Vector3(4.22f, 1f, 0.8f), Vector3.one * 0.3f, default, jkTruck);
            P(PrimitiveType.Sphere, "Headlight", new Color(1f, 1f, 0.8f, 1f), new Vector3(4.22f, 1f, -0.8f), Vector3.one * 0.3f, default, jkTruck);
            // The crane magnet on its chain (not part of the set: it flies in the arena first).
            jkMagnet = Shape(PrimitiveType.Cylinder, "Crane magnet", new Color(0.25f, 0.25f, 0.28f, 1f));
            jkMagnet.localScale = new Vector3(3.2f, 0.4f, 3.2f);
            jkMagnet.GetComponent<Renderer>().sharedMaterial = LitMat(new Color(0.22f, 0.22f, 0.25f, 1f), 0.6f); // heavy dark iron
            var stripe = Shape(PrimitiveType.Cylinder, "Magnet stripe", yellow);
            stripe.SetParent(jkMagnet, false); stripe.localScale = new Vector3(1.03f, 0.18f, 1.03f); // a thin hazard band round the rim
            stripe.GetComponent<Renderer>().sharedMaterial = LitMat(yellow, 0.3f);
            var boss = Shape(PrimitiveType.Cylinder, "Magnet boss", new Color(0.3f, 0.3f, 0.33f, 1f));
            boss.SetParent(jkMagnet, false); boss.localPosition = Vector3.up * 1.2f; boss.localScale = new Vector3(0.3f, 0.9f, 0.3f);
            boss.GetComponent<Renderer>().sharedMaterial = LitMat(new Color(0.3f, 0.3f, 0.33f, 1f), 0.5f);
            jkChain = Shape(PrimitiveType.Cylinder, "Crane chain", new Color(0.35f, 0.35f, 0.38f, 1f));
            jkChain.localScale = new Vector3(0.15f, 30f, 0.15f);
            jkCube = Shape(PrimitiveType.Cube, "Scrap cube", new Color(0.4f, 0.3f, 0.25f, 1f));
            jkCube.gameObject.SetActive(false);
            var lg = new GameObject("Floodlights"); lg.transform.SetParent(jkSet, false); lg.transform.localPosition = new Vector3(-6f, 12f, -8f);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.92f, 0.75f); l.range = 50f; l.intensity = 2.5f; l.shadows = LightShadows.None;
        }

        /// Where the magnet hangs: swinging down onto them in the arena, hauling them up and away, then in the yard
        /// dropping them, lifting the heap into the crusher.
        private Vector3 JkMagnetAt(float t)
        {
            float top = victim.height + 0.2f;
            if (t < JkClang) { float k = Ease(JkMagnet, JkClang, t); return Vector3.Lerp(jkFrom - jkFwd * 6f + Vector3.up * 14f, jkFrom + Vector3.up * top, k); }
            if (t < JkAway) { float u = t - JkClang; return jkFrom + Vector3.up * (top + 6f * u + 10f * u * u) + jkFwd * 10f * u * u; }
            if (t < JkDrop) { float k = Ease(JkAway, JkDrop, t); return Vector3.Lerp(JkAt(-12f, 14f, 6f), JkAt(JkSpot.x, top + 1.2f, JkSpot.z), k); }
            if (t < JkLift) return Vector3.Lerp(JkAt(JkSpot.x, top + 1.2f, JkSpot.z), JkAt(JkSpot.x, 4.6f, JkSpot.z), Ease(JkDrop, JkDrop + 0.4f, t));
            if (t < JkIn) { float k = Ease(JkLift, JkIn, t); Vector3 a = JkAt(JkSpot.x, 4.6f, JkSpot.z), b = JkAt(JkCrusher.x, 7.4f, JkCrusher.z); return Vector3.Lerp(a, b, k) + Vector3.up * 3f * Mathf.Sin(k * Mathf.PI); }
            return Vector3.Lerp(JkAt(JkCrusher.x, 7.4f, JkCrusher.z), JkAt(JkCrusher.x, 16f, JkCrusher.z), Ease(JkIn + 0.2f, JkCrush + 0.6f, t));
        }

        private void Junkyard(float t)
        {
            if (jkStep == 0 && t > JkClang)
            {
                jkStep = 1;
                Burst(jkFrom + Vector3.up * victim.height, 24, Color.white, new Color(0.6f, 0.8f, 1f), 5f, 0.18f * S, 0f, true, 0.4f);
                GorillaSuperFx.Flash(jkFrom + Vector3.up * victim.height, new Color(0.7f, 0.85f, 1f), 1.8f, 0.2f);
                victim.VictimMove(1.2f, "Thrown", "HitHead");
                winner?.Announce("CLANG!");
            }
            if (jkStep == 1 && t > JkDrop) { jkStep = 2; victim.VictimMove(1f, "Dizzy", "HitHead"); Burst(JkAt(JkSpot.x, 0.1f, JkSpot.z), 20, new Color(0.3f, 0.25f, 0.2f), new Color(0.2f, 0.17f, 0.13f), 3f, 0.3f, 2f, false, 0.8f); }
            if (jkStep == 2 && t > JkZinc) { jkStep = 3; winner?.FinisherMove(1.3f, "SpinKick", "Uppercut", "Taunt"); }
            if (jkStep == 3 && t > JkSaw)
            {
                jkStep = 4;
                Burst(JkAt(-3.6f, 1.2f, 1.5f), 50, new Color(1f, 0.85f, 0.3f), new Color(1f, 0.5f, 0.1f), 9f, 0.12f, 3f, true, 0.6f);
                winner?.Announce("TIMBERRR!");
            }
            if (jkStep == 4 && t > JkBuried)
            {
                jkStep = 5;
                Burst(JkAt(JkSpot.x, 1f, JkSpot.z), 50, new Color(0.35f, 0.3f, 0.25f), new Color(0.5f, 0.45f, 0.4f), 4f, 0.5f, 1f, false, 1.2f);
                Hide();
                // The fallen cars now belong to the heap the magnet lifts.
                foreach (var c in jkTower) c.SetParent(jkHeap, true);
            }
            if (jkStep == 5 && t > JkCrush) { jkStep = 6; Burst(JkAt(JkCrusher.x, 2.8f, JkCrusher.z), 40, new Color(1f, 0.85f, 0.3f), new Color(0.6f, 0.55f, 0.5f), 6f, 0.15f, 4f, true, 0.7f); }
            if (jkStep == 6 && t > JkCube) { jkStep = 7; if (jkHeap != null) jkHeap.gameObject.SetActive(false); jkCube.gameObject.SetActive(true); }
            if (jkStep == 7 && t > JkOnTruck) { jkStep = 8; Burst(jkCube.position, 16, new Color(0.35f, 0.3f, 0.25f), Color.gray, 2f, 0.3f, 2f, false, 0.6f); }
            if (jkStep == 8 && t > JkWave) { jkStep = 9; winner?.FinisherMove(1f, "Taunt", "Victory", "Idle"); winner?.Announce("RECYCLED!"); }
        }

        private void JunkyardLate(float t)
        {
            bool yard = t >= JkAway;
            if (yard && !jkFogSaved) { jkFogWas = RenderSettings.fog; jkFogSaved = true; RenderSettings.fog = false; }
            // Magnet and chain.
            Vector3 m = JkMagnetAt(t);
            if (jkMagnet != null) { jkMagnet.position = m; jkMagnet.rotation = Quaternion.Euler(4f * Mathf.Sin(t * 3f), 0f, 4f * Mathf.Cos(t * 2.5f)); }
            if (jkChain != null) jkChain.position = m + Vector3.up * 30f;
            // The tower topples onto them.
            for (int i = 0; i < jkTower.Count; i++)
            {
                if (jkTower[i].parent == jkHeap) continue;
                float k = Ease(JkTopple + i * 0.06f, JkBuried, t);
                jkTower[i].localPosition = Vector3.Lerp(jkTowerFrom[i], jkTowerTo[i], k) + Vector3.up * 2.5f * Mathf.Sin(k * Mathf.PI) * (i / 6f);
                jkTower[i].localRotation = Quaternion.Slerp(jkTowerRotFrom[i], jkTowerRotTo[i], k);
            }
            // The heap hangs under the magnet into the crusher; the plates close and squash it.
            if (jkHeap != null && t > JkLift)
            {
                float squash = Ease(JkCrush, JkCube, t);
                Vector3 at = t < JkIn ? m - Vector3.up * 3.8f : JkAt(JkCrusher.x, 1.2f + 1.6f * (1f - squash), JkCrusher.z);
                jkHeap.position = at;
                jkHeap.localScale = new Vector3(Mathf.Lerp(1f, 0.25f, squash), Mathf.Lerp(1f, 0.35f, squash), Mathf.Lerp(1f, 0.4f, squash));
            }
            if (jkCrushL != null)
            {
                float close = Ease(JkCrush, JkCube, t) * (1f - Ease(JkCube + 0.1f, JkTruck, t));
                jkCrushL.localPosition = JkCrusher + new Vector3(-2.7f + 1.9f * close, 2.8f, 0f);
                jkCrushR.localPosition = JkCrusher + new Vector3(2.7f - 1.9f * close, 2.8f, 0f);
            }
            // The cube: out of the crusher onto the truck, and away.
            float drive = Mathf.Max(0f, t - JkDrive);
            if (jkTruck != null) jkTruck.localPosition = JkTruckAt + Vector3.right * (1.5f * drive * drive + 2f * drive);
            if (jkCube != null && jkCube.gameObject.activeSelf)
            {
                Vector3 bed = jkTruck.position + new Vector3(-0.6f, 1.55f, 0f);
                Vector3 out0 = JkAt(JkCrusher.x, 1.6f, JkCrusher.z);
                float k = Ease(JkTruck, JkOnTruck, t);
                jkCube.position = t < JkOnTruck ? Vector3.Lerp(out0, bed, k) + Vector3.up * 2.5f * Mathf.Sin(k * Mathf.PI) : bed;
                jkCube.localScale = Vector3.one * 1.2f;
                jkCube.rotation = Quaternion.Euler(0f, 20f * k, 0f);
            }
            // Them: stuck to the magnet, dropped in the yard, buried.
            if (t > JkClang && !hidden)
            {
                jkMovedPos = victim.transform.position; jkMovedRot = victim.transform.rotation; jkMoved = true;
                Vector3 p; Quaternion r;
                if (t < JkDrop) { p = m - Vector3.up * (victim.height + 0.2f); r = Quaternion.Euler(8f * Mathf.Sin(t * 7f), t * 90f, 0f); }
                else { float k = Ease(JkDrop, JkDrop + 0.2f, t); p = Vector3.Lerp(m - Vector3.up * (victim.height + 0.2f), JkAt(JkSpot.x, 0f, JkSpot.z), k); r = Quaternion.LookRotation(Vector3.back); }
                victim.transform.SetPositionAndRotation(p, Quaternion.identity);
                if (victim.body != null) victim.body.rotation = r;
            }
            // Him: in the yard from his entrance, spinning in on his saws, by the tower, then waving the truck off.
            if (t > JkZinc - 0.1f && winner != null)
            {
                jkWinnerPos = winner.transform.position; jkWinnerRot = winner.transform.rotation; jkWinnerMoved = true;
                Vector3 p = t < JkSaw ? Vector3.Lerp(JkAt(-12f, 0f, -6f), JkAt(-1.8f, 0f, 0.2f), Ease(JkZinc, JkSaw, t)) : t < JkLift ? JkAt(-1.8f, 0f, 0.2f) : JkAt(4f, 0f, -6.5f);
                winner.transform.position = p;
                Vector3 look = t < JkSaw ? Vector3.right : t < JkLift ? new Vector3(-1f, 0f, 0.6f) : (t < JkWave ? new Vector3(1f, 0f, 0.6f) : Vector3.forward); // turns to us to wave
                if (winner.body != null) winner.body.rotation = Quaternion.LookRotation(look.normalized) * (t > JkZinc && t < JkSaw ? Quaternion.Euler(0f, (t - JkZinc) * 1440f, 0f) : Quaternion.identity);
            }
            JunkyardShot(t, m);
        }

        private void JunkyardShot(float t, Vector3 m)
        {
            ShotFov = 0f;
            if (t > JkEnd) { HasShot = false; return; }
            float h = winner != null ? winner.height : 1.89f;
            if (t < JkAway)
            {
                Vector3 me = winner != null ? winner.transform.position : spot - jkSide * 2f;
                Vector3 mid = Vector3.Lerp(me, spot, 0.6f);
                ShotPos = mid - jkFwd * 8f * S + Vector3.up * 1.6f * S; ShotLook = Vector3.Lerp(mid + Vector3.up * 1.4f * S, m, 0.15f); // keeps them in frame as it swings in
            }
            else if (t < JkZinc)
            {
                ShotPos = JkAt(-4f, 2.2f, -9f); ShotLook = Vector3.Lerp(m, JkAt(JkSpot.x, 1f, JkSpot.z), 0.5f);
                ShotFov = 55f;
            }
            else if (t < JkBuried + 0.2f)
            {
                // Low and wide: the saw through the tower, the cars coming down on them.
                ShotPos = JkAt(2.5f, 1f, -8.5f); ShotLook = JkAt(-1.8f, 3f, 1f);
                ShotFov = 58f;
            }
            else if (t < JkTruck)
            {
                // The heap into the crusher, squashed.
                ShotPos = JkAt(JkCrusher.x - 6f, 4f, JkCrusher.z - 9f); ShotLook = JkAt(JkCrusher.x, 3f, JkCrusher.z);
                ShotFov = 52f;
            }
            else if (t < JkWave)
            {
                // The cube onto the truck.
                ShotPos = JkAt(JkTruckAt.x - 3f, 2.5f, JkTruckAt.z - 7f); ShotLook = jkCube != null ? jkCube.position : JkAt(JkTruckAt.x, 1.5f, JkTruckAt.z);
                ShotFov = 50f;
            }
            else
            {
                // He waves as the truck drives off into the night behind him.
                Vector3 me = JkAt(4f, 0f, -6.5f);
                ShotPos = me + new Vector3(-1.4f, h * 0.75f, h * 2.4f); // from the open yard side: nothing between us and him
                ShotLook = Vector3.Lerp(me + Vector3.up * h * 0.6f, jkTruck != null ? jkTruck.position : me, 0.35f);
                ShotFov = 52f;
            }
            HasShot = true;
        }

        private void UnmoveJunkVictim()
        {
            if (jkWinnerMoved && winner != null) winner.transform.SetPositionAndRotation(jkWinnerPos, jkWinnerRot);
            jkWinnerMoved = false;
            if (!jkMoved || victim == null) return;
            jkMoved = false;
            victim.transform.SetPositionAndRotation(jkMovedPos, jkMovedRot);
        }

        private void ReleaseJunkyard()
        {
            if (jkFogSaved) { RenderSettings.fog = jkFogWas; jkFogSaved = false; }
        }
    }
}
