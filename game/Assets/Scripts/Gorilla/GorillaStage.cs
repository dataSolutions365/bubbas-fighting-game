using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    public enum ArenaKind { BoxingRing, Street, Cliff, Fire, Ice, Temple, Rooftop, Shrine, Pit, Foundry, DinoValley, Harbor, FrozenPalace, RobotFactory, Castle }

    /// Builds the arena you picked and runs its dangers: a cliff to be knocked
    /// off, fire that burns near the edge, slippery ice, and things to throw.
    /// Each one has a painted picture behind it (GorillaBackdrop); the rest is made in code.
    public class GorillaStage : MonoBehaviour
    {
        public static readonly string[] Names = { "Boxing Ring", "Street Fight", "Cliff", "Ring of Fire", "Ice Lake", "Jungle Temple", "Rooftop", "Moonlit Shrine", "Fight Pit", "Steel Foundry", "Dino Valley", "Harbor", "Frozen Palace", "Robot Factory", "Castle Tournament" };
        public static readonly string[] Blurbs =
        {
            "The classic. Ropes on every side.",
            "Throw trash cans and bricks. Smash them into dumpsters and onto cars!",
            "Big hits near the edge knock you off. Throw rocks.",
            "Stay away from the flames at the edge. They burn!",
            "Slippery ice. Grab snowballs and throw them.",
            "Ancient ruins deep in the jungle. Throw stones.",
            "High above the city at night. Throw bricks.",
            "Cherry blossoms under the full moon. Just you and your fists.",
            "The underground pit. Trash cans and bricks, no rules.",
            "Molten steel and giant machines. Throw scrap metal.",
            "A steaming prehistoric valley. Throw rocks.",
            "A stormy harbor at high tide. Waves crash over the dock.",
            "The Ice Queen's throne room. Slippery ice floor. Throw snowballs.",
            "Robot arms and sparks on the assembly line. Throw scrap metal.",
            "A knights' tournament outside the castle walls. Throw stones.",
        };
        /// Each arena's painted picture in Resources/Backdrops.
        public static readonly string[] Pictures =
            { "boxing_arena", "alley", "cliff", "volcano", "ice_lake", "jungle_temple", "rooftop", "shrine", "fight_pit", "foundry", "dino_valley", "harbor", "frozen_palace", "robot_factory", "castle_tournament" };

        private static bool[] ready;
        /// An arena is in the game once its painted picture is in Resources/Backdrops. The newer
        /// home arenas (Steel Foundry, Dino Valley, Harbor, ...) only show once their pictures are in.
        public static bool Ready(ArenaKind k)
        {
            if (ready == null)
            {
                ready = new bool[Names.Length];
                for (int i = 0; i < ready.Length; i++) ready[i] = i <= (int)ArenaKind.Pit || Resources.Load<Texture2D>("Backdrops/" + Pictures[i]) != null;
            }
            return ready[(int)k];
        }

        public ArenaKind kind;
        /// Seen from the side, with the fight on one line.
        public bool flat;
        public float Half { get; private set; } = 6.3f;
        /// The Boxing Ring stands on a raised platform: how high its mat is above the arena floor (0 elsewhere).
        public float RingDrop { get; private set; }
        /// The outer edge of the ring's platform, and how far the floor around it goes.
        public float ApronHalf { get; private set; }
        public float FloorHalf { get; private set; }
        public Color sky = Color.black;
        /// Ropes and walls, hidden when the camera looks through them.
        public readonly List<Renderer> edges = new List<Renderer>();
        public readonly List<GorillaThrowable> items = new List<GorillaThrowable>();
        public readonly List<GorillaProp> props = new List<GorillaProp>();
        private int spawned;
        private float nextItem;
        private readonly List<Light> flicker = new List<Light>();

        public string ItemName => kind == ArenaKind.Street || kind == ArenaKind.Rooftop || kind == ArenaKind.Pit ? "brick" : kind == ArenaKind.Foundry || kind == ArenaKind.RobotFactory ? "scrap" : kind == ArenaKind.Cliff || kind == ArenaKind.DinoValley ? "rock" : kind == ArenaKind.Temple || kind == ArenaKind.Castle ? "stone" : kind == ArenaKind.Ice || kind == ArenaKind.FrozenPalace ? "snowball" : null;
        /// Streets and the pit have trash cans lying around too.
        private bool HasTrashCans => kind == ArenaKind.Street || kind == ArenaKind.Pit;

        public void Build(ArenaKind k)
        {
            kind = k;
            RenderSettings.fog = false;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            switch (k)
            {
                case ArenaKind.Street: Street(); break;
                case ArenaKind.Cliff: Cliff(); break;
                case ArenaKind.Fire: Fire(); break;
                case ArenaKind.Ice: Ice(); break;
                case ArenaKind.Temple: Temple(); break;
                case ArenaKind.Rooftop: Rooftop(); break;
                case ArenaKind.Shrine: Shrine(); break;
                case ArenaKind.Pit: Pit(); break;
                case ArenaKind.Foundry: Foundry(); break;
                case ArenaKind.DinoValley: DinoValley(); break;
                case ArenaKind.Harbor: Harbor(); break;
                case ArenaKind.FrozenPalace: FrozenPalace(); break;
                case ArenaKind.RobotFactory: RobotFactory(); break;
                case ArenaKind.Castle: Castle(); break;
                default: Ring(); break;
            }
            for (int i = 0; i < 3; i++) SpawnItem();
        }

        // ---------------------------------------------------------------- arenas

        // Every arena stands in front of one of Preston's painted pictures (Resources/Backdrops), with a 3D floor
        // and lights matched to it. The fighting parts stay 3D: the ring and ropes, dumpsters and cars, the fire
        // at the edge, the ice, the cliff you can fall off.

        private GorillaBackdrop Backdrop(string picture, float horizon, Color mist, float floorEnd)
        {
            sky = new Color(mist.r, mist.g, mist.b);
            return GorillaBackdrop.Make(transform, picture, horizon, mist, floorEnd);
        }

        private void Floor(float y, float solid, float fade, GorillaBackdrop.Ground ground, Color tint, float shine, Color glow = default) =>
            GorillaBackdrop.Floor(transform, y, solid, fade, ground, tint, shine, glow);

        /// A flat lit floor for the 3D arenas (it takes the fighters' shadows): a slab covering where the camera looks.
        /// The painted arenas use Floor(), whose disk only shows from below, so their painted ground shows through.
        private void Slab(GorillaBackdrop.Ground ground, Color tint, float shine, float x0 = -40f, float x1 = 40f, float z0 = -40f, float z1 = 14f, string texture = null, float tileM = 4f)
        {
            var (albedo, _) = GorillaBackdrop.FloorTexture(ground);
            // A ground texture Preston made (Resources/ArenaTextures) takes the place of the generated one.
            var own = texture != null ? Resources.Load<Texture2D>("ArenaTextures/" + texture) : null;
            // A photo already carries its own colour, so the tint only dims it slightly.
            if (own != null) { albedo = own; albedo.wrapMode = TextureWrapMode.Repeat; tint = Color.Lerp(tint, Color.white, 0.5f); }
            var slab = Box("Floor slab", new Vector3((x0 + x1) * 0.5f, -0.15f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.3f, z1 - z0), tint, albedo, 1f, shine);
            slab.material.mainTextureScale = new Vector2(x1 - x0, z1 - z0) / (own != null ? tileM : 4f);
            // Keep the photo's repeat seam away from the middle of the screen.
            if (own != null) slab.material.mainTextureOffset = new Vector2(0.37f, 0.21f);
            slab.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// One of Preston's ground photos (Resources/ArenaTextures), set to repeat; null if it isn't there.
        private static Texture2D Photo(string name)
        {
            var t = Resources.Load<Texture2D>("ArenaTextures/" + name);
            if (t != null) t.wrapMode = TextureWrapMode.Repeat;
            return t;
        }

        /// Rain, dust, embers, petals or snow drifting through the fight. A few hundred particles: fine on phones.
        private ParticleSystem Weather(Color c, float rate, float life, Vector3 velocity, Vector2 size, bool bright, bool streaks = false, float spread = 0.3f)
        {
            var ps = Particles(transform, new Vector3(0f, streaks ? 9f : 3f, 2f), Soft(), bright);
            var m = ps.main; m.startLifetime = life; m.startSpeed = 0f; m.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y); m.startColor = c; m.maxParticles = (int)(rate * life * 1.2f) + 10;
            var v = ps.velocityOverLifetime; v.enabled = true;
            v.x = new ParticleSystem.MinMaxCurve(velocity.x - spread, velocity.x + spread);
            v.y = new ParticleSystem.MinMaxCurve(velocity.y - spread, velocity.y + spread);
            v.z = new ParticleSystem.MinMaxCurve(velocity.z - spread, velocity.z + spread);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(30f, streaks ? 1f : 6f, 16f);
            var em = ps.emission; em.rateOverTime = rate;
            if (!streaks)
            {
                var col = ps.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
            }
            else
            {
                var look = ps.GetComponent<ParticleSystemRenderer>();
                look.renderMode = ParticleSystemRenderMode.Stretch; look.lengthScale = 1f; look.velocityScale = 0.06f;
            }
            ps.Play();
            return ps;
        }

        private void Ring()
        {
            Half = 6.3f;
            if (PaintedWild) Backdrop("boxing_arena", 0.4f, new Color(0.3f, 0.27f, 0.23f, 0.18f), 26f);
            else { sky = new Color(0.12f, 0.11f, 0.1f); GorillaCity.Build(transform, sky, GorillaCity.Layout.Boxing); RenderSettings.reflectionIntensity = 0.3f; }
            Ambient(0.3f, 0.28f, 0.26f);
            Sun(62f, -30f, 0.9f, new Color(1f, 0.93f, 0.8f), true); // the big spotlights over the ring
            Sun(28f, 160f, 0.4f, new Color(1f, 0.85f, 0.65f), false); // warm light from the stands behind
            Sun(28f, 215f, 0.2f, new Color(0.65f, 0.78f, 1f), false);
            if (PaintedWild) Fog(new Color(0.22f, 0.2f, 0.17f), 22f, 70f); else Fog(new Color(0.16f, 0.14f, 0.12f), 30f, 160f);
            float edge = Half + 0.4f;
            // A real ring: a platform about waist high, so a fighter knocked through the ropes drops to the
            // floor beside it, stands there, and climbs back up.
            float drop = RingDrop = 1.1f;
            ApronHalf = edge + 0.5f;
            FloorHalf = ApronHalf + 3.3f;
            Floor(-drop, 20f, 30f, GorillaBackdrop.Ground.Concrete, new Color(0.42f, 0.38f, 0.32f), 0.12f);
            var cloth = Noise(0.85f, 1f, 60f);
            // The skirt hangs from the edge of the apron down to the floor; the padded apron edge sits on top.
            Box("Ring skirt", new Vector3(0f, -drop * 0.5f - 0.06f, 0f), new Vector3(ApronHalf * 2f, drop - 0.12f, ApronHalf * 2f), new Color(0.07f, 0.09f, 0.2f), cloth, 3f);
            Box("Ring apron", new Vector3(0f, -0.065f, 0f), new Vector3(ApronHalf * 2f + 0.04f, 0.11f, ApronHalf * 2f + 0.04f), new Color(0.12f, 0.12f, 0.14f));
            // A white stripe along the bottom of the skirt, so the edge of the platform reads at a glance.
            Box("Ring skirt trim", new Vector3(0f, -drop + 0.09f, 0f), new Vector3(ApronHalf * 2f + 0.02f, 0.05f, ApronHalf * 2f + 0.02f), new Color(0.82f, 0.82f, 0.85f));
            // 3D: styled like Preston's ring model, his canvas photo on the mat, white ropes and red and blue corner posts.
            Color rope = PaintedWild ? new Color(0.85f, 0.1f, 0.1f) : new Color(0.9f, 0.9f, 0.88f);
            var canvas = PaintedWild ? null : Photo("ground-ring-canvas");
            if (canvas != null) Box("Ring mat", new Vector3(0f, -0.005f, 0f), new Vector3(Half * 2f, 0.01f, Half * 2f), new Color(0.72f, 0.74f, 0.8f), canvas, 3f, 0.15f);
            else Box("Ring mat", new Vector3(0f, -0.005f, 0f), new Vector3(Half * 2f, 0.01f, Half * 2f), new Color(0.23f, 0.24f, 0.28f), Noise(0.92f, 1f, 40f), 6f);
            for (int i = -1; i <= 1; i += 2)
            {
                // The corner posts stand on the floor and go up through the apron.
                for (int j = -1; j <= 1; j += 2) edges.Add(Box("Post", new Vector3(edge * i, (1.85f - drop) * 0.5f, edge * j), new Vector3(0.3f, 1.85f + drop, 0.3f), PaintedWild ? new Color(0.75f, 0.75f, 0.78f) : i * j > 0 ? new Color(0.75f, 0.1f, 0.1f) : i < 0 ? new Color(0.12f, 0.25f, 0.75f) : new Color(0.85f, 0.85f, 0.85f)));
                for (int h = 0; h < 3; h++)
                {
                    float y = 0.6f + h * 0.5f;
                    edges.Add(Box("Rope", new Vector3(0f, y, edge * i), new Vector3(edge * 2f + 0.3f, 0.06f, 0.06f), rope));
                    edges.Add(Box("Rope", new Vector3(edge * i, y, 0f), new Vector3(0.06f, 0.06f, edge * 2f + 0.3f), rope));
                }
            }
            Weather(new Color(1f, 0.95f, 0.85f, 0.25f), 25f, 8f, new Vector3(0.05f, 0.05f, 0f), new Vector2(0.02f, 0.05f), true); // dust in the spotlights
        }

        private void Street()
        {
            Half = 6f;
            if (PaintedStreet)
            {
                var picture = Backdrop("alley", 0.47f, new Color(0.13f, 0.11f, 0.18f, 0.5f), 24f);
                // The alley's walls, dumpsters and cans are painted only a street's width away, so the picture
                // slides along with the camera much like the 3D street does, instead of sitting still behind it.
                picture.seemsFar = 42f;
                picture.slideRoom = 5f;
                Fog(new Color(0.1f, 0.09f, 0.15f), 16f, 60f);
            }
            else
            {
                // A real 3D alley (GorillaCity): walls, fire escapes, neon and the cross street at the end, all at their real distances.
                var haze = new Color(0.1f, 0.09f, 0.15f);
                sky = haze;
                Fog(haze, 14f, 190f);
                GorillaCity.Build(transform, haze, GorillaCity.Layout.Alley);
                RenderSettings.reflectionIntensity = 0.35f;
            }
            Ambient(0.25f, 0.24f, 0.36f);
            Sun(50f, 25f, 0.45f, new Color(0.65f, 0.72f, 1f), true);
            var asphalt = Noise(0.55f, 1f, 90f);
            // Wet asphalt, shiny where the neon hits it.
            // In the 3D alley the street needs to show (and the fighters' shadows on it); the painting had its own.
            if (PaintedStreet) Floor(0f, 18f, 30f, GorillaBackdrop.Ground.Asphalt, new Color(0.15f, 0.15f, 0.18f), 0.72f);
            else Slab(GorillaBackdrop.Ground.Asphalt, new Color(0.3f, 0.3f, 0.34f), 0.75f, -GorillaCity.AlleyHalf + 1.8f, GorillaCity.AlleyHalf - 1.8f, -40f, 60f);
            // Neon from the signs in the picture: pink on the left, blue on the right.
            Lamp(new Vector3(-7f, 3.2f, 4f), new Color(1f, 0.3f, 0.75f), 13f, 1.6f);
            Lamp(new Vector3(7f, 3.2f, 4f), new Color(0.3f, 0.6f, 1f), 13f, 1.5f);
            Lamp(new Vector3(0f, 4.5f, -3f), new Color(0.85f, 0.88f, 1f), 12f, 0.8f);
            for (int side = -1; side <= 1; side += 2)
            {
                // Two dumpsters on each side, right where a hard hit will send you. Not in the flat fight:
                // there they'd stand in the middle of the painted street, and the painting has its own.
                if (!flat)
                {
                    Dumpster(new Vector3(3.6f, 0f, (Half + 0.75f) * side), asphalt);
                    Dumpster(new Vector3(-3.2f, 0f, (Half + 0.75f) * side), asphalt);
                    edges.Add(Box("Crate", new Vector3(-4f * side, 0.55f, 8.6f * side), new Vector3(0.9f, 0.9f, 0.9f), new Color(0.45f, 0.32f, 0.18f), asphalt, 1f));
                }
                // A parked car closes off each end of the street. In the flat fight both ends have a dumpster:
                // a car seen side-on right next to the camera looked like a toy against the painting.
                if (flat)
                {
                    var d = Dumpster(new Vector3((Half + 0.75f) * side, 0f, 0f), asphalt);
                    d.transform.rotation = Quaternion.Euler(0f, -90f * side, 0f); // front toward the fight
                    d.half = new Vector2(d.half.y, d.half.x);
                    d.atEnd = true;
                }
                else Car(new Vector3((Half + 1.1f) * side, 0f, 0.4f * side), side > 0 ? new Color(0.5f, 0.08f, 0.07f) : new Color(0.1f, 0.2f, 0.42f));
            }
            Weather(new Color(0.7f, 0.75f, 0.9f, 0.35f), 260f, 0.9f, new Vector3(0.6f, -14f, 0f), new Vector2(0.015f, 0.025f), false, true, 0.4f); // rain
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
            // Its sloped front faces the fight.
            if (at.z > 0.5f) p.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            p.soft = GorillaJunk.Dumpster(p.transform, props.Count * 7 + 3);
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
            Half = 4.6f;
            if (PaintedWild) Backdrop("cliff", 0.58f, new Color(0.78f, 0.62f, 0.5f, 0.35f), Half + 4f);
            else { sky = new Color(0.7f, 0.58f, 0.5f); GorillaCity.Build(transform, sky, GorillaCity.Layout.Cliff); RenderSettings.reflectionIntensity = 0.3f; }
            Ambient(0.46f, 0.4f, 0.38f);
            Sun(20f, 200f, 1.05f, new Color(1f, 0.8f, 0.55f), true); // the low sun in the picture, behind the fight
            Sun(30f, 20f, 0.45f, new Color(0.75f, 0.72f, 0.85f), false); // soft sky light on the faces
            if (PaintedWild) Fog(new Color(0.7f, 0.58f, 0.5f), 30f, 120f); else Fog(new Color(0.7f, 0.58f, 0.5f), 40f, 520f);
            var rock = Noise(0.5f, 1f, 14f);
            var sand = PaintedWild ? null : Photo("ground-sandstone");
            if (sand != null) Box("Cliff top", new Vector3(0f, -0.4f, 0f), new Vector3(Half * 2f + 0.5f, 0.8f, Half * 2f + 0.5f), new Color(0.82f, 0.76f, 0.7f), sand, 2.5f);
            else Box("Cliff top", new Vector3(0f, -0.4f, 0f), new Vector3(Half * 2f + 0.5f, 0.8f, Half * 2f + 0.5f), new Color(0.58f, 0.48f, 0.37f), rock, 2f);
            var rng = new System.Random(4);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            // The rock pillar under your feet.
            for (int i = 0; i < 46; i++)
            {
                float y = -R(0.9f, 24f), spread = Half - 0.2f + y * 0.03f;
                var b = Box("Rock", new Vector3(R(-spread, spread) * 0.8f, y, R(-spread, spread) * 0.8f), new Vector3(R(3f, 5f), R(2f, 5f), R(3f, 5f)), Color.Lerp(new Color(0.48f, 0.38f, 0.3f), new Color(0.34f, 0.27f, 0.23f), R(0f, 1f)), rock, 1f);
                b.transform.rotation = Quaternion.Euler(R(-8f, 8f), R(0f, 90f), R(-8f, 8f));
                float top = b.bounds.max.y;
                if (top > -0.15f) b.transform.position += Vector3.down * (top + 0.15f);
            }
            for (int i = -1; i <= 1; i += 2)
            {
                // A worn edge, so you can see where it ends.
                Box("Edge", new Vector3(0f, 0.001f, (Half + 0.05f) * i), new Vector3(Half * 2f + 0.5f, 0.006f, 0.35f), new Color(0.8f, 0.66f, 0.5f), rock, 1f);
                Box("Edge", new Vector3((Half + 0.05f) * i, 0.001f, 0f), new Vector3(0.35f, 0.006f, Half * 2f + 0.5f), new Color(0.8f, 0.66f, 0.5f), rock, 1f);
            }
            Weather(new Color(1f, 0.92f, 0.8f, 0.3f), 18f, 7f, new Vector3(0.8f, 0.1f, 0f), new Vector2(0.02f, 0.05f), true); // dust on the wind
        }

        // The home arenas: light and weather matched to Preston's paintings.

        /// Megaton's home: a steel foundry, molten metal pouring behind the fight.
        private void Foundry()
        {
            Half = 6f;
            if (PaintedHalls) Backdrop("foundry", 0.43f, new Color(0.3f, 0.18f, 0.1f, 0.45f), 24f);
            else
            {
                // A real 3D hall (GorillaCity): walls, trusses, hanging lights and their beams.
                sky = new Color(0.2f, 0.14f, 0.1f);
                GorillaCity.Build(transform, sky, GorillaCity.Layout.Foundry);
                RenderSettings.reflectionIntensity = 0.3f;
            }
            Ambient(0.28f, 0.24f, 0.22f);
            Sun(60f, 10f, 0.8f, new Color(0.85f, 0.9f, 1f), true);   // the work lights up in the rafters
            Sun(25f, 180f, 0.6f, new Color(1f, 0.55f, 0.2f), false); // the glow of the molten steel behind
            Fog(new Color(0.2f, 0.14f, 0.1f), 18f, 60f);
            if (PaintedHalls) Floor(0f, 18f, 30f, GorillaBackdrop.Ground.Concrete, new Color(0.36f, 0.34f, 0.32f), 0.25f);
            else Slab(GorillaBackdrop.Ground.Concrete, new Color(0.25f, 0.22f, 0.2f), 0.25f, -26f, 26f, -40f, 27f);
            flicker.Add(Lamp(new Vector3(0f, 1.5f, Half + 2f), new Color(1f, 0.5f, 0.15f), 10f, 1.4f));
            Weather(new Color(1f, 0.65f, 0.25f, 0.9f), 35f, 3f, new Vector3(0.4f, 1.2f, 0f), new Vector2(0.02f, 0.05f), true, false, 0.6f); // sparks
        }

        /// Intaragias's home: a steaming prehistoric valley with a smoking volcano far off.
        private void DinoValley()
        {
            Half = 6f;
            if (PaintedWild) Backdrop("dino_valley", 0.39f, new Color(0.45f, 0.48f, 0.38f, 0.45f), 24f);
            else { sky = new Color(0.55f, 0.58f, 0.48f); GorillaCity.Build(transform, sky, GorillaCity.Layout.Dino); RenderSettings.reflectionIntensity = 0.3f; }
            Ambient(0.38f, 0.4f, 0.33f);
            Sun(35f, 190f, 0.9f, new Color(1f, 0.85f, 0.6f), true); // hazy sun behind the ferns
            Sun(30f, 20f, 0.35f, new Color(0.75f, 0.9f, 0.75f), false);
            if (PaintedWild) Fog(new Color(0.42f, 0.45f, 0.36f), 20f, 70f); else Fog(new Color(0.55f, 0.58f, 0.48f), 35f, 480f);
            if (PaintedWild) Floor(0f, 18f, 30f, GorillaBackdrop.Ground.Rock, new Color(0.42f, 0.38f, 0.3f), 0.12f);
            else Slab(GorillaBackdrop.Ground.Rock, new Color(0.42f, 0.38f, 0.3f), 0.1f, -200f, 200f, -40f, 172f, "ground-jungle-dirt", 6f); // runs right out to the painting
            Weather(new Color(0.95f, 1f, 0.9f, 0.25f), 20f, 9f, new Vector3(0.3f, 0.3f, 0f), new Vector2(0.15f, 0.4f), false); // steam drifting
        }

        /// Chrome Sea's home: a harbor dock at high tide, waves breaking behind the fight.
        private void Harbor()
        {
            Half = 6f;
            if (PaintedHalls) Backdrop("harbor", 0.4f, new Color(0.3f, 0.38f, 0.45f, 0.45f), 24f);
            else
            {
                // A real 3D harbor (GorillaCity): rolling sea, breakwater with bursting waves, lighthouse, cranes and a ship.
                sky = new Color(0.28f, 0.34f, 0.4f);
                GorillaCity.Build(transform, sky, GorillaCity.Layout.Harbor);
                RenderSettings.reflectionIntensity = 0.3f;
            }
            Ambient(0.32f, 0.37f, 0.44f);
            Sun(40f, 190f, 0.75f, new Color(0.8f, 0.88f, 1f), true); // light breaking through the storm
            Sun(30f, 20f, 0.3f, new Color(0.7f, 0.85f, 0.9f), false);
            if (PaintedHalls) Fog(new Color(0.28f, 0.34f, 0.4f), 18f, 65f);
            else Fog(new Color(0.3f, 0.36f, 0.42f), 25f, 520f); // sea spray and rain haze, the far shore fading
            if (PaintedHalls) Floor(0f, 18f, 30f, GorillaBackdrop.Ground.Concrete, new Color(0.34f, 0.36f, 0.38f), 0.5f); // wet dock
            else Slab(GorillaBackdrop.Ground.Concrete, new Color(0.24f, 0.26f, 0.29f), 0.6f, -60f, 60f, -40f, 14f);
            Weather(new Color(0.8f, 0.9f, 1f, 0.5f), 140f, 1.2f, new Vector3(-1f, -9f, 0f), new Vector2(0.015f, 0.03f), false, true); // rain
        }

        /// Ice Queen's home: her ice throne room. The floor is ice, slippery like the Ice Lake.
        private void FrozenPalace()
        {
            Half = 6.3f;
            if (PaintedWild) Backdrop("frozen_palace", 0.38f, new Color(0.5f, 0.6f, 0.72f, 0.4f), 26f);
            else { sky = new Color(0.3f, 0.4f, 0.52f); GorillaCity.Build(transform, sky, GorillaCity.Layout.Palace); RenderSettings.reflectionIntensity = 0.5f; }
            Ambient(0.38f, 0.44f, 0.54f);
            Sun(55f, 190f, 0.7f, new Color(0.8f, 0.9f, 1f), true);   // the ice chandeliers
            Sun(30f, 20f, 0.35f, new Color(0.65f, 0.9f, 1f), false);
            if (PaintedWild) Fog(new Color(0.36f, 0.44f, 0.54f), 20f, 75f); else Fog(new Color(0.3f, 0.4f, 0.52f), 30f, 220f);
            if (PaintedWild) Floor(-0.07f, 18f, 30f, GorillaBackdrop.Ground.Snow, new Color(0.52f, 0.62f, 0.72f), 0.7f);
            else Slab(GorillaBackdrop.Ground.Snow, new Color(0.55f, 0.65f, 0.76f), 0.7f, -40f, 40f, -40f, 60f, "ground-ice-floor", 4f);
            // No ice slab on top: the painted ice floor shows through, as in the other painted arenas.
            Weather(new Color(0.85f, 0.95f, 1f, 0.6f), 30f, 8f, new Vector3(0.1f, -0.2f, 0f), new Vector2(0.02f, 0.05f), true); // ice glitter in the air
        }

        /// Metal Zinc's home: a robot factory with arms on the assembly line and purple light.
        private void RobotFactory()
        {
            Half = 6f;
            if (PaintedHalls) Backdrop("robot_factory", 0.37f, new Color(0.18f, 0.18f, 0.26f, 0.45f), 24f);
            else
            {
                // A real 3D hall (GorillaCity): walls, trusses, hanging lights and their beams.
                sky = new Color(0.14f, 0.14f, 0.2f);
                GorillaCity.Build(transform, sky, GorillaCity.Layout.Factory);
                RenderSettings.reflectionIntensity = 0.3f;
            }
            Ambient(0.26f, 0.26f, 0.32f);
            Sun(60f, 10f, 0.8f, new Color(0.8f, 0.8f, 1f), true);    // the strip lights overhead
            Sun(25f, 180f, PaintedHalls ? 0.4f : 0.2f, new Color(0.75f, 0.45f, 1f), false); // purple glow from the line
            Fog(new Color(0.14f, 0.14f, 0.2f), 18f, 60f);
            if (PaintedHalls) Floor(0f, 18f, 30f, GorillaBackdrop.Ground.Concrete, new Color(0.3f, 0.3f, 0.34f), 0.35f);
            else Slab(GorillaBackdrop.Ground.Concrete, new Color(0.24f, 0.24f, 0.25f), 0.15f, -26f, 26f, -40f, 27f);
            flicker.Add(Lamp(new Vector3(0f, 1.5f, Half + 2f), new Color(1f, 0.25f, 0.2f), 7f, 1f)); // red warning lights
            Weather(new Color(1f, 0.85f, 0.5f, 0.9f), 20f, 1.5f, new Vector3(0.3f, 1f, 0f), new Vector2(0.015f, 0.04f), true, false, 0.8f); // welding sparks
        }

        /// Sir Aurelius's home: a tournament field outside the castle, flags and fences all round.
        private void Castle()
        {
            Half = 6f;
            if (PaintedOutdoor) Backdrop("castle_tournament", 0.45f, new Color(0.75f, 0.62f, 0.48f, 0.35f), 24f);
            else
            {
                // Real 3D scenery (GorillaCity): tilt barrier, grandstands, tents, the castle and hills behind.
                sky = new Color(0.66f, 0.58f, 0.5f);
                GorillaCity.Build(transform, sky, GorillaCity.Layout.Castle);
                RenderSettings.reflectionIntensity = 0.3f;
            }
            Ambient(0.46f, 0.42f, 0.38f);
            Sun(25f, 200f, 1f, new Color(1f, 0.82f, 0.58f), true);   // the low evening sun behind the castle
            Sun(30f, 20f, 0.4f, new Color(0.75f, 0.75f, 0.9f), false);
            if (PaintedOutdoor) Fog(new Color(0.68f, 0.58f, 0.48f), 28f, 110f);
            else Fog(new Color(0.66f, 0.58f, 0.5f), 45f, 750f);
            if (PaintedOutdoor) Floor(0f, 18f, 30f, GorillaBackdrop.Ground.Rock, new Color(0.55f, 0.45f, 0.34f), 0.08f); // packed dirt
            else Slab(GorillaBackdrop.Ground.Rock, new Color(0.48f, 0.39f, 0.29f), 0.06f, -60f, 60f, -40f, 16f, "ground-dirt", 6f);
            Weather(new Color(1f, 0.92f, 0.78f, 0.3f), 18f, 7f, new Vector3(0.6f, 0.1f, 0f), new Vector2(0.02f, 0.05f), true); // dust kicked up
        }

        private void Fire()
        {
            Half = 5.2f;
            if (PaintedWild) Backdrop("volcano", 0.6f, new Color(0.35f, 0.14f, 0.07f, 0.45f), 22f);
            else { sky = new Color(0.3f, 0.13f, 0.08f); GorillaCity.Build(transform, sky, GorillaCity.Layout.Fire); RenderSettings.reflectionIntensity = 0.3f; }
            Ambient(0.34f, 0.22f, 0.18f);
            Sun(35f, 170f, 0.8f, new Color(1f, 0.55f, 0.3f), true); // the eruption behind the fight
            Sun(40f, 20f, 0.35f, new Color(1f, 0.75f, 0.6f), false);
            if (PaintedWild) Fog(new Color(0.22f, 0.09f, 0.05f), 16f, 55f); else Fog(new Color(0.3f, 0.13f, 0.08f), 30f, 420f);
            var rock = Noise(0.35f, 1f, 18f);
            if (PaintedWild) Floor(0f, 16f, 26f, GorillaBackdrop.Ground.LavaRock, new Color(0.22f, 0.18f, 0.16f), 0.15f, new Color(1f, 0.35f, 0.08f) * 1.1f);
            else Slab(GorillaBackdrop.Ground.LavaRock, new Color(0.3f, 0.25f, 0.22f), 0.15f, -200f, 200f, -40f, 172f, "ground-lava-rock", 5f); // runs right out to the painting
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
            Weather(new Color(1f, 0.55f, 0.2f, 0.9f), 40f, 4f, new Vector3(0.3f, 0.9f, 0f), new Vector2(0.03f, 0.07f), true, false, 0.4f); // embers rising
        }

        private void Ice()
        {
            Half = 6.3f;
            if (PaintedWild) Backdrop("ice_lake", 0.4f, new Color(0.45f, 0.55f, 0.66f, 0.45f), 26f);
            else { sky = new Color(0.3f, 0.38f, 0.48f); GorillaCity.Build(transform, sky, GorillaCity.Layout.IceLake); RenderSettings.reflectionIntensity = 0.5f; }
            Ambient(0.34f, 0.4f, 0.5f);
            Sun(30f, 190f, 0.7f, new Color(0.75f, 0.85f, 1f), true); // moonlight off the mountains behind
            Sun(30f, 20f, 0.35f, new Color(0.7f, 1f, 0.85f), false); // a touch of green from the northern lights
            if (PaintedWild) Fog(new Color(0.32f, 0.4f, 0.5f), 20f, 75f); else Fog(new Color(0.3f, 0.38f, 0.48f), 35f, 480f);
            var snow = Noise(0.86f, 1f, 24f);
            if (PaintedWild) Floor(-0.07f, 18f, 30f, GorillaBackdrop.Ground.Snow, new Color(0.5f, 0.6f, 0.68f), 0.55f);
            else Slab(GorillaBackdrop.Ground.Snow, new Color(0.5f, 0.6f, 0.68f), 0.55f, -200f, 200f, -40f, 185f, "ground-lake-ice", 6f); // the lake runs right out to the painting
            if (PaintedWild) Box("Ice", new Vector3(0f, -0.05f, 0f), new Vector3(Half * 2f + 0.6f, 0.1f, Half * 2f + 0.6f), new Color(0.38f, 0.5f, 0.6f), Cracks(), 1f, 0.85f);
            var rng = new System.Random(9);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int i = 0; i < 56; i++)
            {
                float t = i / 56f * 4f; int s = (int)t; float u = (t - s) * 2f - 1f; float d = Half + R(0.8f, 1.3f);
                var at = s == 0 ? new Vector3(u * d, 0f, d) : s == 1 ? new Vector3(d, 0f, -u * d) : s == 2 ? new Vector3(-u * d, 0f, -d) : new Vector3(-d, 0f, u * d);
                edges.Add(Shape(PrimitiveType.Sphere, "Snow bank", at, new Vector3(R(1f, 2f), R(0.5f, 1f), R(1f, 2f)), new Color(0.7f, 0.75f, 0.83f), snow));
            }
            Weather(new Color(1f, 1f, 1f, 0.8f), 160f, 7f, new Vector3(0.4f, -1.3f, 0.2f), new Vector2(0.03f, 0.08f), false); // snow
        }

        private void Temple()
        {
            Half = 6f;
            if (PaintedOutdoor) Backdrop("jungle_temple", 0.4f, new Color(0.55f, 0.52f, 0.38f, 0.45f), 24f);
            else
            {
                // Real 3D scenery (GorillaCity): steps, temples, stone gorilla guardians, giant trees, cliffs and a waterfall.
                sky = new Color(0.6f, 0.6f, 0.46f);
                GorillaCity.Build(transform, sky, GorillaCity.Layout.Temple);
                RenderSettings.reflectionIntensity = 0.3f;
            }
            Ambient(0.42f, 0.42f, 0.32f);
            Sun(25f, 180f, 1f, new Color(1f, 0.82f, 0.5f), true); // gold sunlight through the trees behind
            Sun(35f, 25f, 0.4f, new Color(0.8f, 0.9f, 0.7f), false);
            if (PaintedOutdoor) Fog(new Color(0.45f, 0.43f, 0.32f), 22f, 80f);
            else Fog(new Color(0.6f, 0.6f, 0.46f), 35f, 520f);
            if (PaintedOutdoor) Floor(0f, 18f, 30f, GorillaBackdrop.Ground.MossyStone, new Color(0.6f, 0.55f, 0.42f), 0.12f);
            else Slab(GorillaBackdrop.Ground.MossyStone, new Color(0.46f, 0.44f, 0.34f), 0.1f, -60f, 60f, -40f, 16f, "ground-mossy-stone", 6f);
            Weather(new Color(1f, 0.9f, 0.6f, 0.35f), 25f, 8f, new Vector3(0.15f, 0.05f, 0f), new Vector2(0.02f, 0.05f), true); // dust in the sunbeams
        }

        /// Show the Rooftop arena with its old painted picture instead of the 3D city (for before/after shots).
        public static bool PaintedRooftop;
        /// The same for the Street Fight alley.
        public static bool PaintedStreet;
        /// The same for the indoor arenas (Fight Pit, Steel Foundry, Robot Factory) and the Harbor.
        public static bool PaintedHalls;
        /// The same for the outdoor arenas built in 3D so far (Castle, Jungle Temple, Moonlit Shrine).
        /// True brings back the painted pictures for Fire, Cliff, Ice Lake, Frozen Palace, Dino Valley and the Boxing Ring.
        public static bool PaintedWild;
        public static bool PaintedOutdoor;

        private void Rooftop()
        {
            Half = 6f;
            if (!PaintedRooftop) { RooftopCity(); return; }
            Backdrop("rooftop", 0.55f, new Color(0.16f, 0.15f, 0.2f, 0.45f), 24f);
            Ambient(0.26f, 0.26f, 0.34f);
            Sun(45f, 30f, 0.5f, new Color(1f, 0.82f, 0.6f), true); // warm street light from below the roof edge
            Sun(25f, 190f, 0.45f, new Color(0.55f, 0.65f, 1f), false); // the city glow behind
            Lamp(new Vector3(-8f, 3f, 5f), new Color(1f, 0.35f, 0.8f), 12f, 1.1f); // billboards
            Lamp(new Vector3(8f, 3f, 5f), new Color(0.35f, 0.8f, 1f), 12f, 1.1f);
            Fog(new Color(0.12f, 0.12f, 0.17f), 20f, 70f);
            Floor(0f, 18f, 30f, GorillaBackdrop.Ground.Concrete, new Color(0.4f, 0.4f, 0.42f), 0.35f);
            var metal = Noise(0.6f, 1f, 30f);
            // Vents and an air-conditioner at the back, like the ones in the picture.
            edges.Add(Box("Air conditioner", new Vector3(-4.5f, 0.45f, 7.5f), new Vector3(1.4f, 0.9f, 1f), new Color(0.5f, 0.5f, 0.52f), metal, 1f, 0.3f));
            edges.Add(Box("Vent", new Vector3(3.8f, 0.3f, 7f), new Vector3(0.5f, 0.6f, 0.5f), new Color(0.42f, 0.42f, 0.44f), metal, 1f, 0.3f));
            edges.Add(Box("Vent", new Vector3(6.5f, 0.3f, 8.5f), new Vector3(0.5f, 0.6f, 0.5f), new Color(0.42f, 0.42f, 0.44f), metal, 1f, 0.3f));
        }

        /// The Rooftop as a real 3D city (GorillaCity): next-door roofs with water towers, an elevated highway
        /// with traffic, and the skyline behind, every building at its real distance so they shift as the camera moves.
        private void RooftopCity()
        {
            var haze = new Color(0.15f, 0.13f, 0.18f);
            sky = haze;
            Ambient(0.26f, 0.26f, 0.34f);
            Sun(45f, 30f, 0.5f, new Color(1f, 0.82f, 0.6f), true); // warm street light from below the roof edge
            Sun(25f, 190f, 0.45f, new Color(0.55f, 0.65f, 1f), false); // the city glow behind
            Lamp(new Vector3(-8f, 3f, 5f), new Color(1f, 0.35f, 0.8f), 12f, 1.1f); // billboards
            Lamp(new Vector3(8f, 3f, 5f), new Color(0.35f, 0.8f, 1f), 12f, 1.1f);
            // Haze thickening with distance: the far towers fade into the city glow, which is what makes it read as deep.
            Fog(haze, 30f, 650f);
            GorillaCity.Build(transform, haze);
            // The default sky reflection is a bright day sky; at night it made the roof look pale and chalky.
            RenderSettings.reflectionIntensity = 0.2f;
            // The roof itself: big concrete slabs with dark seams, stains and damp patches, like the painted one.
            var roofTex = Make("roofslabs", 512, (u, v) =>
            {
                const float slabs = 4f; // 4 x 4 slabs per 12 m tile
                float su = u * slabs, sv = v * slabs; int iu = Mathf.FloorToInt(su), iv = Mathf.FloorToInt(sv);
                float edge = Mathf.Min(Mathf.Min(su - iu, 1f - (su - iu)), Mathf.Min(sv - iv, 1f - (sv - iv)));
                float seam = Mathf.Clamp01(1f - edge / 0.012f);
                float tone = Mathf.Lerp(0.82f, 1.08f, Mathf.PerlinNoise(iu * 3.7f + 0.3f, iv * 5.1f + 0.7f));
                float grit = 0.9f + 0.1f * Mathf.PerlinNoise(u * 260f, v * 260f);
                float stain = Mathf.Clamp01((Mathf.PerlinNoise(u * 6f + 4f, v * 6f) - 0.45f) * 2.2f);
                float damp = Mathf.Clamp01((Mathf.PerlinNoise(u * 3f + 11f, v * 3f + 2f) - 0.6f) * 5f);
                float c = tone * grit * Mathf.Lerp(1f, 0.6f, stain) * Mathf.Lerp(1f, 0.45f, damp) * Mathf.Lerp(1f, 0.35f, seam);
                return new Color(c, c * 0.98f, c * 0.95f);
            });
            Vector2 roofSize = new Vector2(GorillaCity.RoofHalf * 2f, GorillaCity.RoofFront - GorillaCity.RoofBack);
            var slab = Box("Roof", new Vector3(0f, -0.15f, (GorillaCity.RoofFront + GorillaCity.RoofBack) * 0.5f),
                new Vector3(roofSize.x, 0.3f, roofSize.y), new Color(0.26f, 0.26f, 0.27f), roofTex, 1f, 0.25f);
            slab.material.mainTextureScale = roofSize / 12f;
            slab.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var metal = Noise(0.6f, 1f, 30f);
            edges.Add(Box("Air conditioner", new Vector3(-4.5f, 0.45f, 7.5f), new Vector3(1.4f, 0.9f, 1f), new Color(0.5f, 0.5f, 0.52f), metal, 1f, 0.3f));
            edges.Add(Box("Vent", new Vector3(3.8f, 0.3f, 7f), new Vector3(0.5f, 0.6f, 0.5f), new Color(0.42f, 0.42f, 0.44f), metal, 1f, 0.3f));
            edges.Add(Box("Vent", new Vector3(6.5f, 0.3f, 8.5f), new Vector3(0.5f, 0.6f, 0.5f), new Color(0.42f, 0.42f, 0.44f), metal, 1f, 0.3f));
            Weather(new Color(1f, 0.9f, 0.75f, 0.25f), 18f, 8f, new Vector3(0.2f, 0.05f, 0f), new Vector2(0.02f, 0.05f), true); // dust in the street light
        }

        private void Shrine()
        {
            Half = 6f;
            if (PaintedOutdoor) Backdrop("shrine", 0.36f, new Color(0.25f, 0.3f, 0.42f, 0.5f), 24f);
            else
            {
                // Real 3D scenery (GorillaCity): balustrade and lanterns, torii gate, shrine hall, cherry trees, mountains under the moon.
                sky = new Color(0.16f, 0.2f, 0.3f);
                GorillaCity.Build(transform, sky, GorillaCity.Layout.Shrine);
                RenderSettings.reflectionIntensity = 0.35f;
            }
            // 3D: the buildings face away from the moon, so more sky light and a stronger front fill keep them readable.
            if (PaintedOutdoor) Ambient(0.28f, 0.32f, 0.44f); else Ambient(0.42f, 0.46f, 0.6f);
            Sun(35f, 190f, 0.75f, new Color(0.7f, 0.8f, 1f), true); // the full moon behind the shrine
            Sun(30f, 20f, PaintedOutdoor ? 0.3f : 0.6f, new Color(0.7f, 0.74f, 0.95f), false);
            Lamp(new Vector3(-6.5f, 1.6f, 4f), new Color(1f, 0.65f, 0.3f), 9f, 1.4f); // stone lanterns
            Lamp(new Vector3(6.5f, 1.6f, 4f), new Color(1f, 0.65f, 0.3f), 9f, 1.4f);
            if (PaintedOutdoor) Fog(new Color(0.2f, 0.24f, 0.34f), 20f, 70f);
            else Fog(new Color(0.16f, 0.2f, 0.3f), 35f, 600f);
            if (PaintedOutdoor) Floor(0f, 18f, 30f, GorillaBackdrop.Ground.StoneTiles, new Color(0.46f, 0.47f, 0.52f), 0.4f);
            else Slab(GorillaBackdrop.Ground.StoneTiles, new Color(0.24f, 0.25f, 0.32f), 0.25f, -60f, 60f, -40f, 16f, "ground-shrine-stone", 6f);
            Weather(new Color(1f, 0.72f, 0.85f, 0.9f), 22f, 8f, new Vector3(0.6f, -0.5f, 0f), new Vector2(0.05f, 0.09f), false, false, 0.3f); // cherry blossom petals
        }

        private void Pit()
        {
            Half = 6f;
            if (PaintedHalls) Backdrop("fight_pit", 0.38f, new Color(0.26f, 0.24f, 0.21f, 0.5f), 24f);
            else
            {
                // A real 3D hall (GorillaCity): walls, trusses, hanging lights and their beams.
                sky = new Color(0.2f, 0.18f, 0.16f);
                GorillaCity.Build(transform, sky, GorillaCity.Layout.Pit);
                RenderSettings.reflectionIntensity = 0.3f;
            }
            Ambient(0.25f, 0.24f, 0.23f);
            Sun(70f, 10f, 0.95f, new Color(0.95f, 0.95f, 1f), true); // the work lights hanging over the pit
            Sun(25f, 180f, 0.3f, new Color(1f, 0.8f, 0.55f), false);
            Fog(new Color(0.2f, 0.18f, 0.16f), 20f, 65f);
            if (PaintedHalls) Floor(0f, 18f, 30f, GorillaBackdrop.Ground.Concrete, new Color(0.44f, 0.41f, 0.36f), 0.15f);
            else Slab(GorillaBackdrop.Ground.Concrete, new Color(0.26f, 0.245f, 0.23f), 0.15f, -26f, 26f, -40f, 27f);
            Weather(new Color(1f, 0.95f, 0.85f, 0.3f), 25f, 8f, new Vector3(0.05f, 0.05f, 0f), new Vector2(0.02f, 0.05f), true); // dust in the light
        }

        // ---------------------------------------------------------------- every frame

        /// rivalPressed: null when the computer plays the rival. me: the fighter this device's player controls.
        public void Tick(GorillaFighter player, GorillaFighter rival, bool playerPressed, System.Action<string> say, bool? rivalPressed = null, GorillaFighter me = null)
        {
            for (int i = 0; i < flicker.Count; i++) flicker[i].intensity = 1.5f + 0.6f * Mathf.PerlinNoise(GorillaClock.time * 6f, i * 7f);
            items.RemoveAll(i => i == null);
            if (ItemName != null && GorillaClock.time > nextItem && items.Count < 4) SpawnItem();

            foreach (var f in new[] { player, rival })
            {
                if (kind == ArenaKind.Fire && !f.IsKO && !f.InSpecial && f.heldBy == null)
                {
                    float off = Mathf.Max(Mathf.Abs(f.transform.position.x), Mathf.Abs(f.transform.position.z));
                    if (off > Half - 0.55f && f.Burn(8f * Time.deltaTime)) say(f == (me ?? player) ? "YOU'RE BURNING! Get away from the fire!" : "The rival is on fire!");
                }
                if (ItemName == null || f.IsKO) continue;

                // E picks up, E again throws. The computer does both on its own.
                bool press = f == player ? playerPressed : rivalPressed ?? Random.value < Time.deltaTime * 1.5f;
                if (!press || f.Busy) continue;
                if (f.held != null)
                {
                    if (f == player || rivalPressed.HasValue || f.Distance > 2f) Throw(f);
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

        /// A dented galvanized trash can with a lid, like the ones in the painted alley.
        private GorillaThrowable TrashCan()
        {
            var root = GorillaJunk.TrashCan(transform, spawned * 31 + 5);
            root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var t = root.AddComponent<GorillaThrowable>();
            t.heavy = true;
            t.restHeight = GorillaJunk.CanHeight * 0.5f;
            t.lieHeight = GorillaJunk.CanRadius;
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
            i.Throw(f, i.heavy ? 13f : kind == ArenaKind.Ice || kind == ArenaKind.FrozenPalace ? 5f : 8f);
        }

        private void SpawnItem()
        {
            nextItem = GorillaClock.time + 6f;
            if (ItemName == null) return;
            float s = Half * 0.8f, deep = flat ? 0.35f : s;
            if (HasTrashCans && spawned++ % 2 == 0)
            {
                var can = TrashCan();
                can.transform.position = new Vector3(Random.Range(-s, s), can.restHeight, Random.Range(-deep, deep));
                items.Add(can);
                return;
            }
            Renderer r;
            if (ItemName == "scrap") r = Box("Scrap", Vector3.zero, new Vector3(0.34f, 0.08f, 0.2f), new Color(0.35f, 0.33f, 0.32f), Noise(0.5f, 1f, 16f), 1f, 0.6f);
            else if (ItemName == "brick") r = Box("Brick", Vector3.zero, new Vector3(0.3f, 0.12f, 0.15f), new Color(0.6f, 0.25f, 0.17f), Noise(0.6f, 1f, 20f), 1f);
            else r = Shape(PrimitiveType.Sphere, ItemName, Vector3.zero, Vector3.one * 0.28f, kind == ArenaKind.Ice || kind == ArenaKind.FrozenPalace ? new Color(0.92f, 0.95f, 1f) : new Color(0.4f, 0.34f, 0.3f), Noise(0.6f, 1f, 8f));
            if (kind == ArenaKind.Cliff || kind == ArenaKind.Temple || kind == ArenaKind.Castle) r.transform.localScale = new Vector3(0.32f, 0.23f, 0.27f);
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
            // Small bias so shadows start at the feet instead of a hand's width away (fighters looked like they floated).
            l.shadowBias = 0.015f; l.shadowNormalBias = 0.12f;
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
