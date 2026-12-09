using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    public enum ArenaKind { BoxingRing, Street, Cliff, Fire, Ice }

    /// Builds the arena you picked and runs its dangers: a cliff to be knocked
    /// off, fire that burns near the edge, slippery ice, and things to throw.
    /// Everything is made in code, so no art files are needed.
    public class GorillaStage : MonoBehaviour
    {
        public static readonly string[] Names = { "Boxing Ring", "Street Fight", "Cliff", "Ring of Fire", "Ice Lake" };
        public static readonly string[] Blurbs =
        {
            "The classic. Ropes on every side.",
            "Throw trash cans and bricks. Smash them into dumpsters and onto cars!",
            "Big hits near the edge knock you off. Throw rocks.",
            "Stay away from the flames at the edge. They burn!",
            "Slippery ice. Grab snowballs and throw them.",
        };

        public ArenaKind kind;
        /// Seen from the side, with the fight on one line.
        public bool flat;
        public float Half { get; private set; } = 6.3f;
        public Color sky = Color.black;
        /// Ropes and walls, hidden when the camera looks through them.
        public readonly List<Renderer> edges = new List<Renderer>();
        public readonly List<GorillaThrowable> items = new List<GorillaThrowable>();
        public readonly List<GorillaProp> props = new List<GorillaProp>();
        private int spawned;
        private float nextItem;
        private readonly List<Light> flicker = new List<Light>();

        public string ItemName => kind == ArenaKind.Street ? "brick" : kind == ArenaKind.Cliff ? "rock" : kind == ArenaKind.Ice ? "snowball" : null;

        public void Build(ArenaKind k)
        {
            kind = k;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            switch (k)
            {
                case ArenaKind.Street: Street(); break;
                case ArenaKind.Cliff: Cliff(); break;
                case ArenaKind.Fire: Fire(); break;
                case ArenaKind.Ice: Ice(); break;
                default: Ring(); break;
            }
            for (int i = 0; i < 3; i++) SpawnItem();
        }

        // ---------------------------------------------------------------- arenas

        private void Ring()
        {
            Half = 6.3f; sky = new Color(0.02f, 0.022f, 0.03f);
            Ambient(0.3f, 0.31f, 0.35f);
            Sun(58f, -35f, 0.85f, new Color(1f, 0.95f, 0.86f), true);
            Sun(28f, 150f, 0.35f, new Color(0.65f, 0.78f, 1f), false);
            Sun(28f, 215f, 0.25f, new Color(0.65f, 0.78f, 1f), false);
            float edge = Half + 0.4f;
            Box("Ground", new Vector3(0f, -0.6f, 0f), new Vector3(60f, 0.2f, 60f), new Color(0.03f, 0.03f, 0.035f));
            Box("Ring floor", new Vector3(0f, -0.26f, 0f), new Vector3(edge * 2f + 1f, 0.5f, edge * 2f + 1f), new Color(0.1f, 0.1f, 0.12f));
            Box("Ring mat", new Vector3(0f, -0.005f, 0f), new Vector3(Half * 2f, 0.01f, Half * 2f), new Color(0.3f, 0.31f, 0.34f), Noise(0.92f, 1f, 40f), 6f);
            for (int i = -1; i <= 1; i += 2)
            {
                for (int j = -1; j <= 1; j += 2) edges.Add(Box("Post", new Vector3(edge * i, 0.8f, edge * j), new Vector3(0.3f, 2.1f, 0.3f), new Color(0.75f, 0.75f, 0.78f)));
                for (int h = 0; h < 3; h++)
                {
                    float y = 0.6f + h * 0.5f;
                    edges.Add(Box("Rope", new Vector3(0f, y, edge * i), new Vector3(edge * 2f, 0.06f, 0.06f), new Color(0.85f, 0.1f, 0.1f)));
                    edges.Add(Box("Rope", new Vector3(edge * i, y, 0f), new Vector3(0.06f, 0.06f, edge * 2f), new Color(0.85f, 0.1f, 0.1f)));
                }
            }
        }

        private void Street()
        {
            Half = 6f; sky = new Color(0.03f, 0.04f, 0.08f);
            Ambient(0.24f, 0.26f, 0.36f);
            Sun(50f, 30f, 0.45f, new Color(0.6f, 0.7f, 1f), true);
            Fog(sky, 18f, 48f);
            var asphalt = Noise(0.55f, 1f, 90f);
            Box("Road", new Vector3(0f, -0.1f, 0f), new Vector3(70f, 0.2f, 14f), new Color(0.24f, 0.24f, 0.26f), asphalt, 5f);
            for (int i = -6; i <= 6; i++) Box("Road line", new Vector3(i * 4f, 0.001f, 0f), new Vector3(1.8f, 0.008f, 0.14f), new Color(0.6f, 0.5f, 0.15f));
            var brick = Bricks();
            var windows = new[] { new Color(1f, 0.78f, 0.4f), new Color(0.06f, 0.07f, 0.1f), new Color(0.06f, 0.07f, 0.1f) };
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Sidewalk", new Vector3(0f, -0.02f, 8.5f * side), new Vector3(70f, 0.3f, 3.2f), new Color(0.36f, 0.36f, 0.37f), asphalt, 8f);
                for (int b = -4; b <= 4; b++)
                {
                    float height = 8f + Mathf.Abs(b * 7 % 5) * 1.6f;
                    var shade = Color.Lerp(new Color(0.45f, 0.22f, 0.17f), new Color(0.36f, 0.33f, 0.3f), Mathf.Abs(b * 3 % 4) / 3f);
                    edges.Add(Box("Building", new Vector3(b * 7.4f, height / 2f, 13f * side), new Vector3(7.2f, height, 6f), shade, brick, 3f));
                    for (int wx = -1; wx <= 1; wx++)
                    for (int wy = 0; wy < 3; wy++)
                    {
                        var c = windows[Mathf.Abs(b * 5 + wx * 3 + wy * 7 + side) % 3];
                        var r = Box("Window", new Vector3(b * 7.4f + wx * 2.1f, 2.6f + wy * 2.4f, 9.98f * side), new Vector3(1.1f, 1.4f, 0.06f), c);
                        if (c.r > 0.5f) Glow(r, c * 0.9f);
                        edges.Add(r);
                    }
                }
                for (int l = -1; l <= 1; l++)
                {
                    var at = new Vector3(l * 9f + side * 2.5f, 0f, 7.4f * side);
                    edges.Add(Box("Lamp post", at + Vector3.up * 2.2f, new Vector3(0.12f, 4.4f, 0.12f), new Color(0.1f, 0.1f, 0.11f)));
                    var bulb = Box("Lamp", at + new Vector3(0f, 4.4f, -0.5f * side), new Vector3(0.35f, 0.12f, 1f), Color.white);
                    Glow(bulb, new Color(1f, 0.85f, 0.55f) * 1.4f);
                    edges.Add(bulb);
                    Lamp(at + new Vector3(0f, 4f, -1.6f * side), new Color(1f, 0.82f, 0.55f), 11f, 1.5f);
                }
                // Two dumpsters on each side, right where a hard hit will send you.
                if (!flat || side > 0)
                {
                    Dumpster(new Vector3(3.6f, 0f, (Half + 0.75f) * side), asphalt);
                    Dumpster(new Vector3(-3.2f, 0f, (Half + 0.75f) * side), asphalt);
                }
                edges.Add(Box("Crate", new Vector3(-4f * side, 0.55f, 8.6f * side), new Vector3(0.9f, 0.9f, 0.9f), new Color(0.45f, 0.32f, 0.18f), asphalt, 1f));
                // A parked car closes off each end of the street. In the flat fight the left end has a dumpster.
                if (flat && side < 0)
                {
                    var d = Dumpster(new Vector3(-Half - 0.75f, 0f, 0f), asphalt);
                    d.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                    d.half = new Vector2(d.half.y, d.half.x);
                    d.atEnd = true;
                }
                else Car(new Vector3((Half + 1.1f) * side, 0f, 0.4f * side), side > 0 ? new Color(0.5f, 0.08f, 0.07f) : new Color(0.1f, 0.2f, 0.42f));
            }
        }

        private GorillaProp Prop(string name, Vector3 at, Vector2 half, float top, bool car)
        {
            var p = new GameObject(name).AddComponent<GorillaProp>();
            p.transform.SetParent(transform);
            p.transform.position = at;
            p.half = half; p.top = top; p.car = p.atEnd = car;
            props.Add(p);
            return p;
        }

        private Renderer Part(GorillaProp p, Renderer r)
        {
            r.transform.SetParent(p.transform, true);
            return r;
        }

        private GorillaProp Dumpster(Vector3 at, Texture2D tex)
        {
            var p = Prop("Dumpster", at, new Vector2(1.15f, 0.6f), 1.35f, false);
            var green = new Color(0.12f, 0.32f, 0.2f);
            Part(p, Box("Dumpster", at + Vector3.up * 0.68f, new Vector3(2.2f, 1.15f, 1.1f), green, tex, 1f, 0.35f));
            for (int i = -2; i <= 2; i++) Part(p, Box("Dumpster rib", at + new Vector3(i * 0.5f, 0.68f, 0f), new Vector3(0.07f, 1.1f, 1.18f), green * 0.75f));
            p.soft = Part(p, Box("Dumpster lid", at + Vector3.up * 1.3f, new Vector3(2.3f, 0.12f, 1.2f), new Color(0.05f, 0.05f, 0.055f), null, 1f, 0.3f)).transform;
            return p;
        }

        private void Car(Vector3 at, Color paint)
        {
            var car = Prop("Car", at, new Vector2(0.95f, 2.2f), 1.42f, true);
            Part(car, Box("Car", at + new Vector3(0f, 0.62f, 0f), new Vector3(1.8f, 0.6f, 4.3f), paint, null, 1f, 0.75f));
            Part(car, Box("Car windows", at + new Vector3(0f, 1.1f, -0.1f), new Vector3(1.5f, 0.45f, 2.1f), new Color(0.05f, 0.06f, 0.08f), null, 1f, 0.9f));
            car.soft = Part(car, Box("Car roof", at + new Vector3(0f, 1.33f, -0.1f), new Vector3(1.6f, 0.18f, 2.2f), paint, null, 1f, 0.75f)).transform;
            for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
            {
                var lamp = Part(car, Box("Car light", at + new Vector3(0.65f * i, 0.68f, 2.16f * j), new Vector3(0.35f, 0.16f, 0.05f), j > 0 ? new Color(0.9f, 0.9f, 0.8f) : new Color(0.6f, 0.06f, 0.05f)));
                Glow(lamp, Color.black);
                car.lights.Add(lamp);
                var w = Shape(PrimitiveType.Cylinder, "Car", at + new Vector3(0.85f * i, 0.34f, 1.35f * j), new Vector3(0.68f, 0.12f, 0.68f), new Color(0.04f, 0.04f, 0.04f));
                w.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                Part(car, w);
            }
        }

        private void Cliff()
        {
            Half = 4.6f; sky = new Color(0.62f, 0.5f, 0.46f);
            Ambient(0.46f, 0.42f, 0.44f);
            Sun(24f, -50f, 1.05f, new Color(1f, 0.78f, 0.56f), true);
            Sun(30f, 130f, 0.25f, new Color(0.6f, 0.7f, 1f), false);
            Fog(sky, 25f, 110f);
            var rock = Noise(0.5f, 1f, 14f);
            Box("Cliff top", new Vector3(0f, -0.4f, 0f), new Vector3(Half * 2f + 0.5f, 0.8f, Half * 2f + 0.5f), new Color(0.52f, 0.42f, 0.33f), rock, 2f);
            var rng = new System.Random(4);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            // The rock pillar under your feet.
            for (int i = 0; i < 46; i++)
            {
                float y = -R(0.9f, 24f), spread = Half - 0.2f + y * 0.03f;
                var b = Box("Rock", new Vector3(R(-spread, spread) * 0.8f, y, R(-spread, spread) * 0.8f), new Vector3(R(3f, 5f), R(2f, 5f), R(3f, 5f)), Color.Lerp(new Color(0.42f, 0.32f, 0.26f), new Color(0.3f, 0.24f, 0.22f), R(0f, 1f)), rock, 1f);
                b.transform.rotation = Quaternion.Euler(R(-8f, 8f), R(0f, 90f), R(-8f, 8f));
                float top = b.bounds.max.y;
                if (top > -0.15f) b.transform.position += Vector3.down * (top + 0.15f);
            }
            // Far-off mountains and the valley floor.
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f, d = R(45f, 75f), h = R(22f, 48f);
                var m = Box("Mountain", new Vector3(Mathf.Cos(a) * d, -32f + h * 0.3f, Mathf.Sin(a) * d), new Vector3(R(16f, 26f), h, R(16f, 26f)), new Color(0.36f, 0.28f, 0.28f), rock, 2f);
                m.transform.rotation = Quaternion.Euler(R(-14f, 14f), R(0f, 90f), R(30f, 55f));
            }
            Box("Valley", new Vector3(0f, -42f, 0f), new Vector3(300f, 1f, 300f), new Color(0.35f, 0.3f, 0.27f), rock, 20f);
            for (int i = -1; i <= 1; i += 2)
            {
                // A worn edge, so you can see where it ends.
                Box("Edge", new Vector3(0f, 0.001f, (Half + 0.05f) * i), new Vector3(Half * 2f + 0.5f, 0.006f, 0.35f), new Color(0.75f, 0.62f, 0.48f), rock, 1f);
                Box("Edge", new Vector3((Half + 0.05f) * i, 0.001f, 0f), new Vector3(0.35f, 0.006f, Half * 2f + 0.5f), new Color(0.75f, 0.62f, 0.48f), rock, 1f);
            }
        }

        private void Fire()
        {
            Half = 5.2f; sky = new Color(0.05f, 0.015f, 0.01f);
            Ambient(0.32f, 0.23f, 0.2f);
            Sun(60f, 20f, 0.5f, new Color(1f, 0.7f, 0.5f), true);
            Fog(sky, 16f, 45f);
            var rock = Noise(0.35f, 1f, 18f);
            Box("Scorched ground", new Vector3(0f, -0.1f, 0f), new Vector3(60f, 0.2f, 60f), new Color(0.24f, 0.19f, 0.17f), rock, 14f);
            float e = Half + 0.35f;
            for (int i = -1; i <= 1; i += 2)
            {
                Glow(Box("Embers", new Vector3(0f, 0.004f, e * i), new Vector3(e * 2f + 0.8f, 0.01f, 0.8f), new Color(0.2f, 0.05f, 0.02f), rock, 3f), new Color(0.26f, 0.045f, 0.005f));
                Glow(Box("Embers", new Vector3(e * i, 0.004f, 0f), new Vector3(0.8f, 0.01f, e * 2f + 0.8f), new Color(0.2f, 0.05f, 0.02f), rock, 3f), new Color(0.26f, 0.045f, 0.005f));
                // No flames between the camera and a flat fight.
                if (!flat || i > 0) Flames(transform, new Vector3(0f, 0.05f, e * i), new Vector3(e * 2f, 0.05f, 0.5f), 520f, 1.15f);
                Flames(transform, new Vector3(e * i, 0.05f, 0f), new Vector3(0.5f, 0.05f, e * 2f), 520f, 1.15f);
                flicker.Add(Lamp(new Vector3(0f, 1.3f, e * i), new Color(1f, 0.45f, 0.13f), 9f, 1.7f));
                flicker.Add(Lamp(new Vector3(e * i, 1.3f, 0f), new Color(1f, 0.45f, 0.13f), 9f, 1.7f));
            }
        }

        private void Ice()
        {
            Half = 6.3f; sky = new Color(0.6f, 0.71f, 0.82f);
            Ambient(0.36f, 0.41f, 0.48f);
            Sun(38f, -40f, 0.6f, new Color(1f, 0.94f, 0.86f), true);
            Sun(25f, 140f, 0.15f, new Color(0.6f, 0.75f, 1f), false);
            Fog(sky, 18f, 70f);
            var snow = Noise(0.86f, 1f, 24f);
            Box("Snow", new Vector3(0f, -0.16f, 0f), new Vector3(140f, 0.2f, 140f), new Color(0.66f, 0.7f, 0.77f), snow, 20f);
            Box("Ice", new Vector3(0f, -0.05f, 0f), new Vector3(Half * 2f + 0.6f, 0.1f, Half * 2f + 0.6f), new Color(0.3f, 0.42f, 0.5f), Cracks(), 1f, 0.8f);
            var rng = new System.Random(9);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int i = 0; i < 56; i++)
            {
                float t = i / 56f * 4f; int s = (int)t; float u = (t - s) * 2f - 1f; float d = Half + R(0.8f, 1.3f);
                var at = s == 0 ? new Vector3(u * d, 0f, d) : s == 1 ? new Vector3(d, 0f, -u * d) : s == 2 ? new Vector3(-u * d, 0f, -d) : new Vector3(-d, 0f, u * d);
                edges.Add(Shape(PrimitiveType.Sphere, "Snow bank", at, new Vector3(R(1f, 2f), R(0.5f, 1f), R(1f, 2f)), new Color(0.7f, 0.74f, 0.81f), snow));
            }
            for (int i = 0; i < 34; i++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(15f, 34f), h = R(3f, 7f);
                var at = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                Shape(PrimitiveType.Cylinder, "Trunk", at + Vector3.up * 0.5f, new Vector3(0.3f, 0.7f, 0.3f), new Color(0.22f, 0.15f, 0.1f));
                for (int k = 0; k < 4; k++) Cone(at + Vector3.up * (0.7f + k * h * 0.2f), h * (0.24f - k * 0.045f), h * 0.34f, Color.Lerp(new Color(0.12f, 0.25f, 0.18f), new Color(0.85f, 0.9f, 0.95f), 0.25f + k * 0.15f));
            }
            var ps = Particles(transform, new Vector3(0f, 8f, 0f), Soft(), false);
            var m = ps.main; m.startLifetime = 7f; m.startSpeed = 0f; m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f); m.startColor = new Color(1f, 1f, 1f, 0.8f); m.maxParticles = 1500;
            var v = ps.velocityOverLifetime; v.enabled = true; v.x = 0.4f; v.y = -1.3f; v.z = 0.2f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26f, 1f, 26f);
            var em = ps.emission; em.rateOverTime = 180f;
            ps.Play();
        }

        // ---------------------------------------------------------------- every frame

        public void Tick(GorillaFighter player, GorillaFighter rival, bool playerPressed, System.Action<string> say)
        {
            for (int i = 0; i < flicker.Count; i++) flicker[i].intensity = 1.5f + 0.6f * Mathf.PerlinNoise(Time.time * 6f, i * 7f);
            items.RemoveAll(i => i == null);
            if (ItemName != null && Time.time > nextItem && items.Count < 4) SpawnItem();

            foreach (var f in new[] { player, rival })
            {
                if (kind == ArenaKind.Fire && !f.IsKO && !f.InSpecial && f.heldBy == null)
                {
                    float off = Mathf.Max(Mathf.Abs(f.transform.position.x), Mathf.Abs(f.transform.position.z));
                    if (off > Half - 0.55f && f.Burn(8f * Time.deltaTime)) say(f == player ? "YOU'RE BURNING! Get away from the fire!" : "The rival is on fire!");
                }
                if (ItemName == null || f.IsKO) continue;

                // E picks up, E again throws. The computer does both on its own.
                bool press = f == player ? playerPressed : Random.value < Time.deltaTime * 1.5f;
                if (!press || f.Busy) continue;
                if (f.held != null)
                {
                    if (f == player || f.Distance > 2f) Throw(f);
                    continue;
                }
                var near = Nearest(f);
                if (near == null) continue;
                f.held = near;
                near.Hold(f);
                if (f == player) say($"Got a {(near.heavy ? "trash can" : ItemName)}! {(Application.isMobilePlatform ? "Tap ITEM" : "Press E")} to throw it.");
            }
        }

        public GorillaProp PropAt(Vector3 p, float radius)
        {
            foreach (var x in props) if (x != null && x.Touches(p, radius + 0.35f)) return x;
            return null;
        }

        public GorillaProp NearestCar(Vector3 from)
        {
            GorillaProp best = null;
            foreach (var x in props)
                if (x != null && x.car && (best == null || (x.transform.position - from).sqrMagnitude < (best.transform.position - from).sqrMagnitude)) best = x;
            return best;
        }

        /// A dented metal trash can with a lid.
        private GorillaThrowable TrashCan()
        {
            var steel = new Color(0.42f, 0.44f, 0.46f);
            var root = new GameObject("Trash can");
            root.transform.SetParent(transform);
            void Ring(float y, float w, float h, Color c) => Shape(PrimitiveType.Cylinder, "Can", new Vector3(0f, y, 0f), new Vector3(w, h, w), c, Noise(0.6f, 1f, 18f), 1f, 0.5f).transform.SetParent(root.transform, true);
            Ring(0f, 0.5f, 0.36f, steel);
            for (int i = -1; i <= 1; i++) Ring(i * 0.2f, 0.53f, 0.015f, steel * 0.8f);
            Ring(0.38f, 0.56f, 0.025f, steel * 1.1f);
            Ring(0.42f, 0.16f, 0.03f, steel * 0.7f);
            var t = root.AddComponent<GorillaThrowable>();
            t.heavy = true;
            t.restHeight = 0.36f;
            return t;
        }

        public GorillaThrowable Nearest(GorillaFighter f)
        {
            foreach (var i in items)
            {
                if (i == null || !i.Free) continue;
                var d = i.transform.position - f.transform.position; d.y = 0f;
                if (d.magnitude < 1.3f * Mathf.Max(1f, f.scale)) return i;
            }
            return null;
        }

        private void Throw(GorillaFighter f)
        {
            var i = f.held;
            f.held = null;
            f.Gesture("Cross", 1.2f);
            items.Remove(i);
            i.Throw(f, i.heavy ? 13f : kind == ArenaKind.Ice ? 5f : 8f);
        }

        private void SpawnItem()
        {
            nextItem = Time.time + 6f;
            if (ItemName == null) return;
            float s = Half * 0.8f, deep = flat ? 0.35f : s;
            if (kind == ArenaKind.Street && spawned++ % 2 == 0)
            {
                var can = TrashCan();
                can.transform.position = new Vector3(Random.Range(-s, s), can.restHeight, Random.Range(-deep, deep));
                items.Add(can);
                return;
            }
            Renderer r;
            if (kind == ArenaKind.Street) r = Box("Brick", Vector3.zero, new Vector3(0.3f, 0.12f, 0.15f), new Color(0.6f, 0.25f, 0.17f), Noise(0.6f, 1f, 20f), 1f);
            else r = Shape(PrimitiveType.Sphere, ItemName, Vector3.zero, Vector3.one * 0.28f, kind == ArenaKind.Ice ? new Color(0.92f, 0.95f, 1f) : new Color(0.4f, 0.34f, 0.3f), Noise(0.6f, 1f, 8f));
            if (kind == ArenaKind.Cliff) r.transform.localScale = new Vector3(0.32f, 0.23f, 0.27f);
            r.transform.position = new Vector3(Random.Range(-s, s), 0.1f, Random.Range(-deep, deep));
            items.Add(r.gameObject.AddComponent<GorillaThrowable>());
        }

        // ---------------------------------------------------------------- building blocks

        private static void Ambient(float r, float g, float b)
        {
            RenderSettings.ambientSkyColor = new Color(r, g, b);
            RenderSettings.ambientEquatorColor = new Color(r, g, b) * 0.7f;
            RenderSettings.ambientGroundColor = new Color(r, g, b) * 0.45f;
        }

        private static void Fog(Color c, float from, float to)
        {
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = c;
            RenderSettings.fogStartDistance = from; RenderSettings.fogEndDistance = to;
        }

        private void Sun(float pitch, float yaw, float power, Color c, bool shadows)
        {
            var l = new GameObject("Sun").AddComponent<Light>();
            l.transform.SetParent(transform);
            l.type = LightType.Directional; l.intensity = power; l.color = c;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        private Light Lamp(Vector3 at, Color c, float range, float power)
        {
            var l = new GameObject("Lamp light").AddComponent<Light>();
            l.transform.SetParent(transform);
            l.transform.position = at;
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = power; l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }

        private Renderer Box(string name, Vector3 at, Vector3 size, Color c, Texture2D tex = null, float tile = 1f, float shine = 0.1f) =>
            Shape(PrimitiveType.Cube, name, at, size, c, tex, tile, shine);

        private Renderer Shape(PrimitiveType type, string name, Vector3 at, Vector3 size, Color c, Texture2D tex = null, float tile = 1f, float shine = 0.1f)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(transform);
            go.transform.position = at;
            go.transform.localScale = size;
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.material.color = c;
            if (tex != null) { r.material.mainTexture = tex; r.material.mainTextureScale = Vector2.one * tile; }
            if (r.material.HasProperty("_Glossiness")) r.material.SetFloat("_Glossiness", shine);
            return r;
        }

        private void Cone(Vector3 at, float radius, float height, Color c)
        {
            var m = new Mesh(); const int n = 10; var v = new Vector3[n * 3]; var t = new int[n * 3];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, b = (i + 1) * Mathf.PI * 2f / n;
                v[i * 3] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius); v[i * 3 + 1] = Vector3.up * height; v[i * 3 + 2] = new Vector3(Mathf.Cos(b) * radius, 0f, Mathf.Sin(b) * radius);
                t[i * 3] = i * 3; t[i * 3 + 1] = i * 3 + 1; t[i * 3 + 2] = i * 3 + 2;
            }
            m.vertices = v; m.triangles = t; m.RecalculateNormals(); m.RecalculateBounds();
            Shape(PrimitiveType.Cube, "Pine", at, Vector3.one, c).GetComponent<MeshFilter>().mesh = m;
        }

        private static void Glow(Renderer r, Color c)
        {
            r.material.EnableKeyword("_EMISSION");
            if (r.material.HasProperty("_EmissionColor")) r.material.SetColor("_EmissionColor", c);
        }

        public static ParticleSystem Particles(Transform parent, Vector3 at, Texture2D tex, bool bright)
        {
            var go = new GameObject("Particles");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shader = bright ? Shader.Find("Legacy Shaders/Particles/Additive") : null;
            if (shader == null) shader = Shader.Find("Sprites/Default");
            go.GetComponent<ParticleSystemRenderer>().material = new Material(shader) { mainTexture = tex };
            return ps;
        }

        /// Flames licking up from a strip of ground (or a burning fighter).
        public static ParticleSystem Flames(Transform parent, Vector3 at, Vector3 area, float rate, float size)
        {
            var ps = Particles(parent, at, Soft(), true);
            var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.05f); m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.45f * size, 1f * size); m.maxParticles = 900;
            var v = ps.velocityOverLifetime; v.enabled = true;
            v.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f); v.y = new ParticleSystem.MinMaxCurve(0.9f * size, 2.3f * size); v.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.6f, 0.2f), 0f), new GradientColorKey(new Color(1f, 0.28f, 0.04f), 0.45f), new GradientColorKey(new Color(0.35f, 0.04f, 0f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.5f, 0.15f), new GradientAlphaKey(0f, 1f) });
            var c = ps.colorOverLifetime; c.enabled = true; c.color = g;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = area;
            var em = ps.emission; em.rateOverTime = rate;
            // Tall tongues of fire instead of round puffs.
            var look = ps.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Stretch; look.lengthScale = 1.7f; look.velocityScale = 0.12f;
            ps.Play();
            return ps;
        }

        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        public static Texture2D Soft() => Make("soft", 64, (x, y) =>
        {
            float a = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), Vector2.one * 0.5f) * 2f);
            return new Color(1f, 1f, 1f, a * a);
        });

        /// Grainy grey texture for asphalt, rock and snow.
        private static Texture2D Noise(float low, float high, float scale) => Make($"n{low}{high}{scale}", 256, (x, y) =>
        {
            float n = Mathf.PerlinNoise(x * scale, y * scale) * 0.5f + Mathf.PerlinNoise(x * scale * 3.1f + 9f, y * scale * 3.1f) * 0.3f + Mathf.PerlinNoise(x * 4f + 3f, y * 4f) * 0.2f;
            float v = Mathf.Lerp(low, high, n);
            return new Color(v, v, v);
        });

        /// Pale ice with white cracks running through it.
        private static Texture2D Cracks() => Make("cracks", 512, (x, y) =>
        {
            float a = Mathf.Abs(Mathf.PerlinNoise(x * 7f + 2f, y * 7f) - 0.5f), b = Mathf.Abs(Mathf.PerlinNoise(x * 13f, y * 13f + 5f) - 0.5f);
            float line = Mathf.Max(Mathf.Clamp01(1f - a * 70f), Mathf.Clamp01(1f - b * 90f) * 0.6f);
            float v = 0.8f + 0.2f * Mathf.PerlinNoise(x * 4f, y * 4f);
            return Color.Lerp(new Color(v, v, v), new Color(1.6f, 1.5f, 1.4f), line * 0.55f);
        });

        private static Texture2D Bricks() => Make("bricks", 256, (x, y) =>
        {
            float rows = y * 16f; int row = (int)rows; float cols = x * 8f + row % 2 * 0.5f;
            bool mortar = rows - row < 0.12f || cols - Mathf.Floor(cols) < 0.06f;
            float v = mortar ? 0.45f : 0.75f + 0.25f * Mathf.PerlinNoise(Mathf.Floor(cols) * 3.7f, row * 5.3f);
            return new Color(v, v, v);
        });

        public static Texture2D Make(string key, int size, System.Func<float, float, Color> f)
        {
            if (cache.TryGetValue(key, out var t) && t != null) return t;
            t = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = key == "soft" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat, anisoLevel = 8 };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) px[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size);
            t.SetPixels(px);
            t.Apply();
            return cache[key] = t;
        }
    }
}
