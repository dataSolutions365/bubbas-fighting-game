using UnityEngine;

namespace Bubba.Gorilla
{
    /// The outdoor arenas as real 3D scenery, built the same cheap way as the city (merged packs, one-pass
    /// shader, no real lights, no shadows): the Castle tournament field, the Jungle Temple and the Moonlit Shrine.
    public partial class GorillaCity
    {
        // ------------------------------------------------------------ textures

        /// Cut stone blocks in courses, mortar lines between, each block its own shade.
        private static Texture2D StoneBlocks() => GorillaStage.Make("stoneblocks", 256, (x, y) =>
        {
            float rows = y * 8f; int row = (int)rows; float cols = x * 4f + (row % 2) * 0.5f;
            bool mortar = rows - row < 0.06f || cols - Mathf.Floor(cols) < 0.03f;
            float block = 0.78f + 0.22f * Mathf.PerlinNoise(Mathf.Floor(cols) * 4.7f + row * 1.3f, row * 6.1f);
            float grain = 0.88f + 0.12f * Mathf.PerlinNoise(x * 40f, y * 40f);
            float v = (mortar ? 0.55f : block) * grain;
            return new Color(v, v * 0.97f, v * 0.92f);
        });

        /// Leaves: dark and light clumps, for every tree and bush (the colour comes from the tint).
        private static Texture2D Leaves() => GorillaStage.Make("leaves", 128, (x, y) =>
        {
            float a = Mathf.PerlinNoise(x * 14f, y * 14f), b = Mathf.PerlinNoise(x * 37f + 9f, y * 37f + 3f);
            float v = 0.45f + 0.55f * Mathf.Clamp01(a * 0.6f + b * 0.7f - 0.1f);
            return new Color(v, v, v);
        });

        /// Bark: long vertical ridges.
        private static Texture2D Bark() => GorillaStage.Make("bark", 128, (x, y) =>
        {
            float ridge = 0.6f + 0.4f * Mathf.PerlinNoise(x * 30f, y * 3f);
            return new Color(ridge, ridge * 0.92f, ridge * 0.85f);
        });

        /// Planks for stands, fences and shrine walls.
        private static Texture2D Planks() => GorillaStage.Make("planks", 128, (x, y) =>
        {
            float row = Mathf.Floor(y * 8f);
            float seam = Mathf.Repeat(y * 8f, 1f) < 0.07f ? 0.55f : 1f;
            float grain = 0.75f + 0.25f * Mathf.PerlinNoise(x * 3f + row * 7f, y * 60f);
            float v = seam * grain * (0.85f + 0.15f * Mathf.PerlinNoise(row * 3.3f, 1f));
            return new Color(v, v, v);
        });

        /// Grass and dirt seen from low down: soft blotches.
        private static Texture2D Turf() => GorillaStage.Make("turf", 128, (x, y) =>
        {
            float v = 0.7f + 0.3f * Mathf.PerlinNoise(x * 9f, y * 9f) * (0.8f + 0.2f * Mathf.PerlinNoise(x * 41f, y * 41f));
            return new Color(v, v, v);
        });

        // ------------------------------------------------------------ building blocks

        /// A ring of hills or mountains round the arena, its top line drawn from noise. Faces the middle.
        private static void Ridge(Pack p, float radius, float hMin, float hMax, float jag, float seed, float a0 = -120f, float a1 = 120f, int seg = 90)
        {
            float H(float a) => hMin + (hMax - hMin) * Mathf.Clamp01(
                Mathf.PerlinNoise(a * 0.018f + seed, seed * 0.7f) * 0.75f + Mathf.PerlinNoise(a * jag + seed * 3f, 2.3f) * 0.45f - 0.1f);
            for (int i = 0; i < seg; i++)
            {
                float aa = Mathf.Lerp(a0, a1, (float)i / seg), ab = Mathf.Lerp(a0, a1, (float)(i + 1) / seg);
                Vector3 da = new Vector3(Mathf.Sin(aa * Mathf.Deg2Rad), 0f, Mathf.Cos(aa * Mathf.Deg2Rad)), db = new Vector3(Mathf.Sin(ab * Mathf.Deg2Rad), 0f, Mathf.Cos(ab * Mathf.Deg2Rad));
                Vector3 pa = da * radius, pb = db * radius;
                p.QuadTo(pa + Vector3.down * 5f, pb + Vector3.down * 5f, pb + Vector3.up * H(ab), pa + Vector3.up * H(aa), -(da + db), new Vector2(radius * 0.02f, 1f));
            }
        }

        /// Soft additive glow quads face the camera's side (-z): lantern halos, sun shafts.
        private static Material Additive(Color c)
        {
            var m = new Material(Shader.Find("Legacy Shaders/Particles/Additive")) { mainTexture = GorillaStage.Soft() };
            m.SetColor("_TintColor", c);
            return m;
        }

        private static void Halo(Pack p, Vector3 c, float r) =>
            p.Quad(c + new Vector3(-r, -r, -0.3f), c + new Vector3(r, -r, -0.3f), c + new Vector3(r, r, -0.3f), c + new Vector3(-r, r, -0.3f), Vector3.back,
                   Vector2.zero, Vector2.right, Vector2.one, Vector2.up);

        /// The top of Preston's painting as the far distance: a curved band <paramref name="radius"/> metres out, the picture's
        /// v from <paramref name="v0"/> (at the ground) upward, faded in between fadeFrom and fadeTo so the painted foreground never shows.
        private void PaintedFar(string painting, float radius, float halfAngle, float v0, float groundY, float fadeFrom, float fadeTo, Color tint)
        {
            var tex = Resources.Load<Texture2D>("Backdrops/" + painting);
            var shader = Resources.Load<Shader>("Stages/StageFar");
            if (tex == null || shader == null) return;
            float width = radius * halfAngle * 2f * Mathf.Deg2Rad, fullH = width * tex.height / tex.width;
            float y0 = groundY - v0 * fullH;
            var p = new Pack();
            const int seg = 40;
            for (int i = 0; i < seg; i++)
            {
                float a0 = Mathf.Lerp(-halfAngle, halfAngle, (float)i / seg) * Mathf.Deg2Rad, a1 = Mathf.Lerp(-halfAngle, halfAngle, (float)(i + 1) / seg) * Mathf.Deg2Rad;
                Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)) * radius, d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1)) * radius;
                float u0 = (float)i / seg, u1 = (float)(i + 1) / seg;
                p.Quad(d0 + Vector3.up * (y0 + fadeFrom * fullH), d1 + Vector3.up * (y0 + fadeFrom * fullH), d1 + Vector3.up * (y0 + fullH), d0 + Vector3.up * (y0 + fullH), Vector3.back,
                       new Vector2(u0, fadeFrom), new Vector2(u1, fadeFrom), new Vector2(u1, 1f), new Vector2(u0, 1f));
            }
            var m = new Material(shader) { mainTexture = tex };
            m.SetColor("_Tint", tint);
            m.SetVector("_Fade", new Vector4(fadeFrom, fadeTo, 0f, 0f));
            p.Make(transform, "Painted distance", m);
        }

        private static void Lights(Material m, Color ambient, Color key, Vector3 keyDir)
        {
            m.SetColor("_Ambient", ambient);
            m.SetColor("_Key", key);
            m.SetVector("_KeyDir", keyDir.normalized);
        }

        // ------------------------------------------------------------ the arenas

        private void Outdoor(Color fog, Layout layout)
        {
            var rng = new System.Random(layout == Layout.Castle ? 1212 : layout == Layout.Temple ? 3434 : 5656);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var black = Solid("black", Color.black);

            Pack stone = new Pack(), wood = new Pack(), leaf = new Pack(), bark = new Pack(), cloth = new Pack(), paint = new Pack(),
                 turf = new Pack(), far = new Pack(), farther = new Pack(), lamps = new Pack(), halos = new Pack(), shafts = new Pack(), crowd = new Pack();

            var ownStone = Resources.Load<Texture2D>("ArenaTextures/castle-stone");
            Material stoneM = CityMat(ownStone != null && layout == Layout.Castle ? ownStone : StoneBlocks(), black, Color.white, Color.black);
            Material woodM = CityMat(Planks(), black, Color.white, Color.black);
            Material leafM = CityMat(Leaves(), black, Color.white, Color.black);
            Material barkM = CityMat(Bark(), black, Color.white, Color.black);
            Material clothM = CityMat(Solid("white", Color.white), black, Color.white, Color.black);
            Material paintM = CityMat(Solid("white", Color.white), black, Color.white, Color.black);
            Material turfM = CityMat(Turf(), black, Color.white, Color.black);
            Material farM = CityMat(Turf(), black, Color.white, Color.black);
            Material fartherM = CityMat(Turf(), black, Color.white, Color.black);
            Material lampM = CityMat(black, Solid("white", Color.white), Color.black, new Color(1f, 0.72f, 0.38f) * 1.5f);
            Material haloM = Additive(new Color(1f, 0.7f, 0.4f, 0.45f));
            Material shaftM = Additive(new Color(1f, 0.85f, 0.55f, 0.13f));
            var all = new[] { stoneM, woodM, leafM, barkM, clothM, paintM, turfM, farM, fartherM };

            // Preston's Hyper3D models (Resources/ArenaModels) take the place of the code-built shapes when they're there.
            // They face the camera (models are made facing +z, the camera looks along +z, so turn them round).
            bool Model(string name, Vector3 at, float height, float yaw = 0f) => GorillaGlb.Place(transform, name, at, height, 180f + yaw) != null;

            /// A tree: a trunk leaning a little, a few branches, a canopy of clumps.
            void Tree(Vector3 at, float height, float trunkR, Color leafC, float spread, int clumps, bool buttress = false)
            {
                Vector3 top = at + new Vector3(R(-1f, 1f) * height * 0.06f, height * 0.72f, R(-1f, 1f) * height * 0.04f);
                bark.tint = new Color(0.45f, 0.38f, 0.32f);
                bark.Beam(at + Vector3.down * 0.5f, top, trunkR * 2f);
                if (buttress)
                    for (int k = 0; k < 5; k++)
                    {
                        float a = k * 72f + R(-20f, 20f);
                        Vector3 o = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0f, Mathf.Cos(a * Mathf.Deg2Rad));
                        bark.Beam(at + o * trunkR * 3.2f + Vector3.down * 0.2f, at + o * trunkR * 0.5f + Vector3.up * height * 0.18f, trunkR * 0.9f);
                    }
                for (int k = 0; k < 3; k++)
                {
                    Vector3 from = Vector3.Lerp(at, top, R(0.55f, 0.9f));
                    bark.Beam(from, from + new Vector3(R(-1f, 1f) * spread * 0.6f, R(1f, 3f), R(-0.5f, 0.5f) * spread * 0.6f), trunkR * 0.7f);
                }
                bark.tint = Color.white;
                for (int k = 0; k < clumps; k++)
                {
                    float shade = R(0.75f, 1.15f);
                    leaf.tint = new Color(leafC.r * shade, leafC.g * shade, leafC.b * shade);
                    Vector3 c = top + new Vector3(R(-1f, 1f) * spread, R(-0.2f, 0.35f) * spread, R(-0.7f, 0.7f) * spread);
                    float r = R(0.45f, 0.7f) * spread;
                    leaf.Blob(c, new Vector3(r, r * R(0.55f, 0.75f), r), 4, 7, 2f);
                }
                leaf.tint = Color.white;
            }

            if (layout == Layout.Castle) Castle();
            else if (layout == Layout.Temple) Temple();
            else Shrine();

            // ---- Sir Aurelius's tournament field: packed dirt, a tilt barrier hung with pennants, grandstands under
            // striped canopies, tents and weapon racks, and the castle behind in the low evening sun.
            void Castle()
            {
                Color purple = new Color(0.42f, 0.2f, 0.55f), gold = new Color(0.95f, 0.72f, 0.25f), cream = new Color(0.9f, 0.85f, 0.75f);
                foreach (var m in all) Lights(m, new Color(0.5f, 0.46f, 0.46f), new Color(0.55f, 0.42f, 0.28f), new Vector3(-0.55f, 0.6f, -0.55f));

                // The field beyond the floor slab, then grass out to the hills.
                turf.tint = new Color(0.62f, 0.5f, 0.36f);
                turf.Quad(new Vector3(-140f, -0.03f, -40f), new Vector3(140f, -0.03f, -40f), new Vector3(140f, -0.03f, 64f), new Vector3(-140f, -0.03f, 64f), Vector3.up,
                          Vector2.zero, new Vector2(40f, 0f), new Vector2(40f, 15f), new Vector2(0f, 15f));
                turf.tint = new Color(0.36f, 0.42f, 0.24f);
                turf.Quad(new Vector3(-900f, -0.06f, 64f), new Vector3(900f, -0.06f, 64f), new Vector3(900f, -0.06f, 900f), new Vector3(-900f, -0.06f, 900f), Vector3.up,
                          Vector2.zero, new Vector2(120f, 0f), new Vector2(120f, 60f), new Vector2(0f, 60f));
                turf.tint = Color.white;

                // The tilt barrier: striped posts, a rail, pennants hanging off a rope.
                const float barZ = 11f;
                bool barModel = GorillaGlb.Has("tilt-barrier");
                if (barModel) for (float x = -19.8f; x <= 20f; x += 4.35f) Model("tilt-barrier", new Vector3(x, 0f, barZ), 2f); // each section about 4.4 m long
                for (float x = -22f; x <= 22f && !barModel; x += 4f)
                {
                    for (int s = 0; s < 6; s++)
                    {
                        paint.tint = s % 2 == 0 ? purple : cream;
                        paint.Cylinder(new Vector3(x, s * 0.25f, barZ), 0.13f, 0.25f, 8, Vector2.one, s == 5);
                    }
                    paint.Beam(new Vector3(x - 0.5f, 0f, barZ), new Vector3(x, 0.8f, barZ), 0.12f);
                    paint.Beam(new Vector3(x + 0.5f, 0f, barZ), new Vector3(x, 0.8f, barZ), 0.12f);
                }
                paint.tint = cream;
                if (!barModel) paint.Beam(new Vector3(-22f, 1.2f, barZ), new Vector3(22f, 1.2f, barZ), 0.14f);
                paint.tint = new Color(0.5f, 0.45f, 0.4f);
                if (!barModel) paint.Beam(new Vector3(-22f, 1.5f, barZ), new Vector3(22f, 1.5f, barZ), 0.03f);
                for (float x = -22f; x < 22f && !barModel; x += 0.8f)
                {
                    cloth.tint = Mathf.RoundToInt(x / 0.8f) % 2 == 0 ? purple : gold;
                    float sag = 0.12f * Mathf.Sin(Mathf.Repeat(x + 22f, 4f) / 4f * Mathf.PI);
                    cloth.Tri2(new Vector3(x + 0.05f, 1.5f - sag, barZ), new Vector3(x + 0.7f, 1.5f - sag, barZ), new Vector3(x + 0.375f, 0.95f - sag, barZ));
                }

                // Two grandstands: tiers of benches, posts holding up a striped canopy, banners down the front.
                void Stand(float x0, float x1, float z0)
                {
                    for (int tier = 0; tier < 5; tier++)
                    {
                        wood.tint = new Color(0.55f, 0.4f, 0.28f);
                        wood.Box(new Vector3((x0 + x1) * 0.5f, 0.4f + tier * 0.8f, z0 + 1f + tier * 1.2f), new Vector3(x1 - x0, 0.8f + tier * 1.6f, 1.2f), new Vector2(3f, 3f), 0f);
                    }
                    for (int row = 0; row < 4; row++)
                    {
                        float z = z0 + 1.6f + row * 1.2f, y = 0.8f + row * 0.8f;
                        crowd.Quad(new Vector3(x0, y, z), new Vector3(x1, y, z), new Vector3(x1, y + 1.6f, z), new Vector3(x0, y + 1.6f, z), Vector3.back,
                                   new Vector2(row * 0.37f, 0f), new Vector2(row * 0.37f + (x1 - x0) / 5f, 0f), new Vector2(row * 0.37f + (x1 - x0) / 5f, 1f), new Vector2(row * 0.37f, 1f));
                    }
                    wood.tint = new Color(0.45f, 0.32f, 0.22f);
                    for (float x = x0; x <= x1 + 0.01f; x += (x1 - x0) / 4f)
                    {
                        wood.Box(new Vector3(x, 3.75f, z0 + 0.3f), new Vector3(0.35f, 7.5f, 0.35f), new Vector2(3f, 3f), 0f);
                        wood.Box(new Vector3(x, 4.5f, z0 + 7.2f), new Vector3(0.35f, 9f, 0.35f), new Vector2(3f, 3f), 0f);
                    }
                    wood.tint = Color.white;
                    // The canopy: stripes of cloth sloping up toward the back, a scalloped valance along the front.
                    float stripe = (x1 - x0) / 12f;
                    for (int k = 0; k < 12; k++)
                    {
                        cloth.tint = k % 2 == 0 ? purple : gold;
                        float a = x0 + k * stripe, b = a + stripe;
                        cloth.QuadTo(new Vector3(a, 7.5f, z0 - 0.3f), new Vector3(b, 7.5f, z0 - 0.3f), new Vector3(b, 9.2f, z0 + 7.6f), new Vector3(a, 9.2f, z0 + 7.6f), new Vector3(0f, 1f, -0.2f));
                        cloth.QuadTo(new Vector3(a, 7.5f, z0 - 0.3f), new Vector3(b, 7.5f, z0 - 0.3f), new Vector3(b, 9.2f, z0 + 7.6f), new Vector3(a, 9.2f, z0 + 7.6f), Vector3.down);
                        cloth.Tri2(new Vector3(a, 7.5f, z0 - 0.32f), new Vector3(b, 7.5f, z0 - 0.32f), new Vector3((a + b) * 0.5f, 6.7f, z0 - 0.32f));
                    }
                    // Long banners hanging down the front posts.
                    for (float x = x0 + (x1 - x0) / 8f; x < x1; x += (x1 - x0) / 4f)
                    {
                        cloth.tint = purple;
                        cloth.QuadTo(new Vector3(x - 0.6f, 3.2f, z0 + 0.05f), new Vector3(x + 0.6f, 3.2f, z0 + 0.05f), new Vector3(x + 0.6f, 6.9f, z0 + 0.05f), new Vector3(x - 0.6f, 6.9f, z0 + 0.05f), Vector3.back);
                        cloth.tint = gold;
                        cloth.Tri2(new Vector3(x - 0.6f, 3.21f, z0 + 0.02f), new Vector3(x + 0.6f, 3.21f, z0 + 0.02f), new Vector3(x, 2.6f, z0 + 0.02f));
                    }
                    cloth.tint = Color.white;
                }
                if (!Model("grandstand", new Vector3(-23f, 0f, 28f), 10f, 0f)) Stand(-34f, -12f, 24f);
                if (!Model("grandstand", new Vector3(21f, 0f, 26f), 10f, 0f)) Stand(8f, 34f, 22f);

                // Tents off to the left, striped, with a pennant on top.
                foreach (var (tx, tz) in new[] { (-44f, 16f), (-52f, 26f), (-38f, 34f), (44f, 34f) })
                {
                    cloth.tint = cream;
                    cloth.Cylinder(new Vector3(tx, 0f, tz), 3f, 2.4f, 12, Vector2.one, false);
                    cloth.tint = purple;
                    cloth.Cone(new Vector3(tx, 2.4f, tz), 3.3f, 2.8f, 12);
                    paint.tint = new Color(0.4f, 0.3f, 0.2f);
                    paint.Beam(new Vector3(tx, 5f, tz), new Vector3(tx, 6.6f, tz), 0.08f);
                    cloth.tint = gold;
                    cloth.Tri2(new Vector3(tx, 6.6f, tz), new Vector3(tx, 6.1f, tz), new Vector3(tx + 1.2f, 6.35f, tz));
                }
                cloth.tint = Color.white;

                // Weapon racks, barrels, hay.
                foreach (float rx in new[] { -16f, 18f })
                {
                    wood.tint = new Color(0.5f, 0.36f, 0.24f);
                    wood.Box(new Vector3(rx, 1.1f, 15f), new Vector3(3f, 0.15f, 0.15f), new Vector2(3f, 3f), 0f);
                    wood.Box(new Vector3(rx, 0.3f, 15f), new Vector3(3f, 0.15f, 0.6f), new Vector2(3f, 3f), 0f);
                    for (int k = -1; k <= 1; k += 2) wood.Box(new Vector3(rx + k * 1.5f, 0.7f, 15f), new Vector3(0.15f, 1.4f, 0.15f), new Vector2(3f, 3f), 0f);
                    paint.tint = new Color(0.55f, 0.5f, 0.45f);
                    for (float s = -1.2f; s <= 1.2f; s += 0.4f) paint.Beam(new Vector3(rx + s, 0.2f, 15.2f), new Vector3(rx + s + 0.15f, 3.6f, 14.8f), 0.05f);
                }
                wood.tint = Color.white;
                for (int k = 0; k < 7; k++)
                {
                    float x = R(-30f, 30f); if (Mathf.Abs(x) < 9f) x = 9f * Mathf.Sign(x) + x * 0.3f;
                    wood.tint = new Color(0.5f, 0.38f, 0.27f);
                    wood.Cylinder(new Vector3(x, 0f, R(16f, 20f)), 0.45f, 1.1f, 10, new Vector2(1.5f, 1.5f));
                    turf.tint = new Color(0.85f, 0.7f, 0.38f);
                    turf.Box(new Vector3(x + R(1f, 2f), 0.4f, R(17f, 20f)), new Vector3(1.6f, 0.8f, 1f), new Vector2(1f, 1f), 0f);
                }
                wood.tint = Color.white; turf.tint = Color.white;

                // The castle: a curtain wall with battlements, round towers, a gatehouse and the great keep, flags flying.
                const float wallZ = 84f, wallH = 13f;
                stone.tint = new Color(0.82f, 0.74f, 0.64f);
                // Preston's wall model: sections about 2.16 times as wide as tall, end to end along the whole front.
                bool wallModel = GorillaGlb.Has("castle-wall");
                if (wallModel) for (float x = -75f + 13f; x < 80f; x += wallH * 2.1f) Model("castle-wall", new Vector3(x, 0f, wallZ), wallH);
                else stone.Box(new Vector3(0f, wallH * 0.5f, wallZ), new Vector3(150f, wallH, 5f), new Vector2(6f, 3f), 0f);
                void Merlons(float x0, float x1, float y, float z)
                {
                    for (float x = x0; x < x1; x += 2.6f) stone.Box(new Vector3(x + 0.7f, y + 0.8f, z), new Vector3(1.4f, 1.6f, 1.2f), new Vector2(6f, 3f), 0f);
                }
                if (!wallModel) Merlons(-75f, 75f, wallH, wallZ - 2f);
                void Tower(float x, float z, float r, float h)
                {
                    if (Model("castle-tower", new Vector3(x, 0f, z), h + 3f)) return;
                    stone.Cylinder(new Vector3(x, 0f, z), r, h, 18, new Vector2(6f, 3f));
                    stone.Cylinder(new Vector3(x, h, z), r + 0.6f, 1f, 18, new Vector2(6f, 3f));
                    for (int k = 0; k < 12; k++)
                    {
                        float a = k * 30f * Mathf.Deg2Rad;
                        stone.Box(new Vector3(x + Mathf.Sin(a) * r, h + 1.8f, z - Mathf.Cos(a) * r), new Vector3(1.4f, 1.6f, 1.4f), new Vector2(6f, 3f), 0f);
                    }
                    for (float y = 4f; y < h - 2f; y += 5f) lamps.Box(new Vector3(x + R(-1f, 1f), y, z - r + 0.05f), new Vector3(0.4f, 1.3f, 0.15f), Vector2.one, 0f);
                    paint.tint = new Color(0.3f, 0.25f, 0.2f);
                    paint.Beam(new Vector3(x, h + 1f, z), new Vector3(x, h + 9f, z), 0.18f);
                    cloth.tint = purple;
                    cloth.QuadTo(new Vector3(x, h + 6.2f, z), new Vector3(x + 4.5f, h + 6.6f, z + 0.4f), new Vector3(x + 4.5f, h + 8.6f, z + 0.4f), new Vector3(x, h + 8.9f, z), Vector3.back);
                    cloth.QuadTo(new Vector3(x, h + 6.2f, z), new Vector3(x + 4.5f, h + 6.6f, z + 0.4f), new Vector3(x + 4.5f, h + 8.6f, z + 0.4f), new Vector3(x, h + 8.9f, z), Vector3.forward);
                }
                stone.tint = new Color(0.8f, 0.72f, 0.62f);
                Tower(-62f, wallZ, 5f, 19f);
                Tower(-30f, wallZ, 5.5f, 21f);
                Tower(38f, wallZ, 5f, 19f);
                Tower(70f, wallZ, 5f, 18f);
                // Gatehouse with a dark arch and a portcullis.
                if (!Model("gatehouse", new Vector3(-8f, 0f, wallZ - 3f), 21f))
                {
                    stone.tint = new Color(0.78f, 0.7f, 0.6f);
                    stone.Box(new Vector3(-8f, 9f, wallZ - 2f), new Vector3(14f, 18f, 8f), new Vector2(6f, 3f), 0f);
                    Merlons(-15f, -1f, 18f, wallZ - 5.6f);
                    paint.tint = new Color(0.06f, 0.05f, 0.05f);
                    paint.Box(new Vector3(-8f, 3.2f, wallZ - 6.02f), new Vector3(5f, 6.4f, 0.05f), Vector2.one, 0f);
                    paint.tint = new Color(0.25f, 0.22f, 0.2f);
                    for (float x = -10f; x <= -6f; x += 0.7f) paint.Box(new Vector3(x, 3.2f, wallZ - 6.1f), new Vector3(0.12f, 6.4f, 0.12f), Vector2.one, 0f);
                    for (float y = 0.8f; y < 6.4f; y += 0.9f) paint.Box(new Vector3(-8f, y, wallZ - 6.1f), new Vector3(5f, 0.12f, 0.12f), Vector2.one, 0f);
                }
                // The keep behind, tallest, with corner turrets.
                if (!Model("keep", new Vector3(14f, 0f, wallZ + 16f), 36f))
                {
                    stone.tint = new Color(0.84f, 0.76f, 0.66f);
                    stone.Box(new Vector3(14f, 15f, wallZ + 16f), new Vector3(26f, 30f, 20f), new Vector2(6f, 3f), 0f);
                    Merlons(1f, 27f, 30f, wallZ + 6.6f);
                    Tower(1f, wallZ + 6f, 3.2f, 35f);
                    Tower(27f, wallZ + 6f, 3.2f, 35f);
                    for (float x = 6f; x < 26f; x += 5f) for (float y = 10f; y < 28f; y += 7f)
                            lamps.Box(new Vector3(x, y, wallZ + 5.95f), new Vector3(0.7f, 2f, 0.1f), Vector2.one, 0f);
                }
                stone.tint = Color.white; cloth.tint = Color.white; paint.tint = Color.white;
                // Bunting along the wall top, as in the painting.
                for (float x = -70f; x < 70f && !wallModel; x += 1.4f)
                {
                    cloth.tint = Mathf.RoundToInt(x / 1.4f) % 2 == 0 ? purple : gold;
                    cloth.Tri2(new Vector3(x, wallH - 0.3f, wallZ - 2.6f), new Vector3(x + 1.2f, wallH - 0.3f, wallZ - 2.6f), new Vector3(x + 0.6f, wallH - 1.6f, wallZ - 2.6f));
                }
                cloth.tint = Color.white;

                // Trees and hills.
                for (int k = 0; k < 26; k++)
                {
                    float x = R(-160f, 160f), z = R(100f, 180f);
                    if (Mathf.Abs(x) < 80f && z < 120f) continue;
                    Tree(new Vector3(x, 0f, z), R(10f, 16f), 0.5f, new Color(0.3f, 0.38f, 0.2f), R(4f, 6f), 4);
                }
                for (int k = 0; k < 6; k++) Tree(new Vector3((k % 2 == 0 ? -1f : 1f) * R(55f, 80f), 0f, R(30f, 60f)), R(9f, 13f), 0.4f, new Color(0.32f, 0.4f, 0.2f), R(3.5f, 5f), 4);
                far.tint = new Color(0.42f, 0.48f, 0.36f);
                Ridge(far, 420f, 15f, 55f, 0.05f, 3.1f);
                farther.tint = new Color(0.55f, 0.55f, 0.6f);
                Ridge(farther, 700f, 40f, 120f, 0.035f, 8.7f);
            }

            // ---- The Jungle Temple: a mossy stone court, steps up to two temples with great stone gorilla guardians,
            // broken pillars, giant trees with vines, cliffs and a waterfall far behind, sunbeams through the haze.
            void Temple()
            {
                Color moss = new Color(0.62f, 0.66f, 0.5f), stoneC = new Color(0.7f, 0.68f, 0.6f);
                foreach (var m in all) Lights(m, new Color(0.46f, 0.47f, 0.38f), new Color(0.5f, 0.42f, 0.25f), new Vector3(-0.5f, 0.75f, -0.25f));

                var mossy = GorillaBackdrop.FloorTexture(GorillaBackdrop.Ground.MossyStone).albedo;
                Material courtM = CityMat(mossy, black, Color.white, Color.black);
                Lights(courtM, new Color(0.46f, 0.47f, 0.38f), new Color(0.5f, 0.42f, 0.25f), new Vector3(-0.5f, 0.75f, -0.25f));
                Pack court = new Pack();
                court.tint = new Color(0.55f, 0.53f, 0.42f);
                court.Quad(new Vector3(-90f, -0.03f, -40f), new Vector3(90f, -0.03f, -40f), new Vector3(90f, -0.03f, 18f), new Vector3(-90f, -0.03f, 18f), Vector3.up,
                           new Vector2(-90f, -40f) * 0.25f, new Vector2(90f, -40f) * 0.25f, new Vector2(90f, 18f) * 0.25f, new Vector2(-90f, 18f) * 0.25f);
                // Steps up to the temple terrace.
                for (int s = 0; s < 6; s++)
                {
                    stone.tint = stoneC * (0.85f + 0.03f * s);
                    stone.Box(new Vector3(0f, 0.2f + s * 0.2f, 18.8f + s * 0.8f + 10f), new Vector3(70f - s * 1.5f, 0.4f + s * 0.4f, 20f), new Vector2(4f, 2f), 0f);
                }
                court.tint = new Color(0.5f, 0.5f, 0.38f);
                court.Quad(new Vector3(-80f, 2.41f, 24f), new Vector3(80f, 2.41f, 24f), new Vector3(80f, 2.41f, 80f), new Vector3(-80f, 2.41f, 80f), Vector3.up,
                           new Vector2(-80f, 24f) * 0.25f, new Vector2(80f, 24f) * 0.25f, new Vector2(80f, 80f) * 0.25f, new Vector2(-80f, 80f) * 0.25f);
                court.Make(transform, "Temple court", courtM);

                // Two temples: stepped bases, a pillared shrine on top with a dark doorway.
                void TempleTop(float x, float z, float w)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        stone.tint = stoneC * (0.9f - k * 0.05f);
                        float ww = w - k * 3f;
                        stone.Box(new Vector3(x, 2.4f + 1.4f + k * 2.8f, z + k * 1.5f), new Vector3(ww, 2.8f, ww * 0.7f), new Vector2(4f, 2f), 0f);
                        stone.Box(new Vector3(x, 2.4f + 2.8f + k * 2.8f + 0.2f, z + k * 1.5f), new Vector3(ww + 0.6f, 0.4f, ww * 0.7f + 0.6f), new Vector2(4f, 2f), 0f);
                    }
                    float topY = 2.4f + 8.4f, tw = w - 9f;
                    stone.tint = stoneC * 0.8f;
                    for (int k = -1; k <= 1; k += 2)
                        for (int c = 0; c < 2; c++)
                            stone.Cylinder(new Vector3(x + k * (tw * 0.5f - 0.8f - c * 1.8f), topY, z + 3f - tw * 0.3f), 0.5f, 5f, 10, new Vector2(4f, 2f));
                    stone.Box(new Vector3(x, topY + 5.6f, z + 4f), new Vector3(tw + 1f, 1.2f, tw * 0.8f), new Vector2(4f, 2f), 0f);
                    stone.Box(new Vector3(x, topY + 7f, z + 4.5f), new Vector3(tw - 2f, 1.6f, tw * 0.6f), new Vector2(4f, 2f), 0f);
                    stone.Box(new Vector3(x, topY + 2.5f, z + 4.5f + tw * 0.2f), new Vector3(tw - 1f, 5f, tw * 0.4f), new Vector2(4f, 2f), 0f);
                    paint.tint = new Color(0.04f, 0.04f, 0.03f);
                    paint.Box(new Vector3(x, topY + 1.8f, z + 4.5f + tw * 0.2f - tw * 0.2f - 0.03f), new Vector3(2.2f, 3.6f, 0.05f), Vector2.one, 0f);
                    // Stairs up the front.
                    for (int s = 0; s < 14; s++)
                    {
                        stone.tint = stoneC * 0.92f;
                        stone.Box(new Vector3(x, 2.4f + s * 0.6f + 0.3f, z - w * 0.35f - 0.5f + s * 0.55f), new Vector3(4f, 0.6f, 0.6f), new Vector2(4f, 2f), 0f);
                    }
                    stone.tint = Color.white; paint.tint = Color.white;
                }
                if (!Model("temple-ruin", new Vector3(-24f, 2.4f, 42f), 15f)) TempleTop(-24f, 40f, 22f);
                if (!Model("temple-ruin", new Vector3(22f, 2.4f, 48f), 14f, 8f)) TempleTop(22f, 46f, 20f);

                // The stone gorilla guardians, sitting on plinths in front of each temple.
                void Guardian(float x, float z, float s, float turn)
                {
                    Vector3 o = new Vector3(x, 2.4f, z);
                    stone.tint = stoneC * 0.82f;
                    stone.Box(o + new Vector3(0f, 0.9f, 0f), new Vector3(5f * s, 1.8f, 4f * s), new Vector2(4f, 2f), 0f);
                    o.y += 1.8f;
                    Vector3 V(float a, float b, float c) => o + Quaternion.Euler(0f, turn, 0f) * new Vector3(a, b, c) * s;
                    stone.tint = moss * 0.95f;
                    stone.Blob(V(0f, 2.2f, 0.2f), new Vector3(1.7f, 2.1f, 1.3f) * s, 6, 10, 3f);        // body
                    stone.Blob(V(0f, 3.4f, -0.2f), new Vector3(1.9f, 1.1f, 1.4f) * s, 5, 10, 3f);       // shoulders
                    stone.Blob(V(0f, 4.6f, -0.6f), new Vector3(0.85f, 0.9f, 0.85f) * s, 5, 9, 2f);      // head
                    stone.Blob(V(0f, 4.85f, -1.2f), new Vector3(0.8f, 0.22f, 0.3f) * s, 3, 8, 1f);      // brow
                    stone.Blob(V(0f, 4.25f, -1.25f), new Vector3(0.55f, 0.4f, 0.35f) * s, 4, 8, 1f);    // muzzle
                    for (int k = -1; k <= 1; k += 2)
                    {
                        stone.Beam(V(k * 1.8f, 3.6f, -0.3f), V(k * 2.1f, 1.8f, -1.1f), 0.95f * s);          // upper arm
                        stone.Beam(V(k * 2.1f, 1.8f, -1.1f), V(k * 1.9f, 0.4f, -1.6f), 0.8f * s);           // forearm
                        stone.Blob(V(k * 1.9f, 0.35f, -1.7f), new Vector3(0.6f, 0.4f, 0.6f) * s, 3, 8, 1f); // fist on the plinth
                        stone.Blob(V(k * 0.9f, 0.6f, -0.9f), new Vector3(0.65f, 0.6f, 1f) * s, 4, 8, 1f);   // knees
                    }
                    stone.tint = Color.white;
                    leaf.tint = new Color(0.3f, 0.42f, 0.18f);
                    for (int k = 0; k < 5; k++) leaf.Blob(o + new Vector3(R(-2.5f, 2.5f) * s, R(-1.6f, -0.6f), R(-2f, 2f) * s), Vector3.one * R(0.6f, 1.1f), 3, 6, 1f);
                    leaf.tint = Color.white;
                }
                if (!Model("gorilla-statue", new Vector3(-13f, 2.4f, 30f), 9f, 12f)) Guardian(-13f, 30f, 1.25f, 12f);
                if (!Model("gorilla-statue", new Vector3(12f, 2.4f, 32f), 9f, -12f)) Guardian(12f, 32f, 1.25f, -12f);
                // Two more guardians at the sides of the court, turned in toward the fight, so the arena is ringed by them.
                Model("gorilla-statue", new Vector3(-27f, 0f, 13f), 7.5f, 55f);
                Model("gorilla-statue", new Vector3(27f, 0f, 13f), 7.5f, -55f);

                // Broken pillars round the court, a few fallen ones.
                foreach (float side in new[] { -1f, 1f })
                    for (int k = 0; k < 4; k++)
                    {
                        float x = side * R(14f, 34f), z = R(6f, 16f), h = R(2f, 7f);
                        stone.tint = stoneC * R(0.8f, 1f);
                        if (!Model("broken-pillar", new Vector3(x, 0f, z), h + 0.6f, R(0f, 360f)))
                        {
                            stone.Box(new Vector3(x, 0.3f, z), new Vector3(1.8f, 0.6f, 1.8f), new Vector2(4f, 2f), 0f);
                            stone.Cylinder(new Vector3(x, 0.6f, z), 0.7f, h, 10, new Vector2(4f, 2f));
                        }
                        leaf.tint = new Color(0.3f, 0.45f, 0.2f);
                        leaf.Blob(new Vector3(x + R(-0.8f, 0.8f), 0.3f, z - 0.8f), new Vector3(1.2f, 0.7f, 1f), 3, 6, 1f);
                        if (k == 1)
                        {
                            stone.tint = stoneC * 0.85f;
                            stone.Beam(new Vector3(x + side * 1.5f, 0.6f, z + 2f), new Vector3(x + side * 6f, 0.6f, z - 0.5f), 1.3f);
                        }
                    }
                stone.tint = Color.white; leaf.tint = Color.white;

                // Ruined walls at the sides of the court.
                foreach (float side in new[] { -1f, 1f })
                    for (float z = -4f; z < 22f; z += 6.5f)
                    {
                        stone.tint = stoneC * R(0.7f, 0.85f);
                        stone.Box(new Vector3(side * R(38f, 42f), 2f, z), new Vector3(2f, R(2f, 6f), 6f), new Vector2(4f, 2f), 0f);
                    }
                stone.tint = Color.white;

                // Giant trees framing the court, vines hanging from the branches.
                bool treeModel = GorillaGlb.Has("jungle-tree");
                foreach (var (tx, ty, tz, th, yaw) in new[] { (-34f, 0f, 24f, 30f, 0f), (36f, 0f, 20f, 32f, 70f), (0f, 2.4f, 70f, 30f, 300f) })
                    if (!(tx == 0f && Model("jungle-tree-2", new Vector3(tx, ty, tz), th, yaw)) && !Model("jungle-tree", new Vector3(tx, ty, tz), th, yaw)) Tree(new Vector3(tx, ty, tz), th, th / 16f, new Color(0.3f, 0.42f, 0.18f), th / 3.2f, 8, true);
                leaf.tint = new Color(0.22f, 0.32f, 0.14f);
                foreach (var (vx, vz, vy) in treeModel ? new (float, float, float)[0] : new[] { (-34f, 24f, 22f), (36f, 20f, 23f), (0f, 70f, 24f) })
                    for (int k = 0; k < 9; k++)
                    {
                        Vector3 a = new Vector3(vx + R(-8f, 8f), vy + R(-1f, 3f), vz + R(-5f, 2f));
                        leaf.Beam(a, a + new Vector3(R(-0.5f, 0.5f), -R(6f, 15f), 0f), 0.09f);
                    }
                leaf.tint = Color.white;
                // The far jungle, cliffs and waterfall come from the painting itself; a thinner band of code trees in front of it.
                PaintedFar("jungle_temple", 190f, 44f, 0.5f, 2.4f, 0.66f, 0.76f, new Color(0.95f, 0.95f, 0.9f));
                for (int k = 0; k < 14; k++)
                {
                    float x = R(-120f, 120f), z = R(85f, 120f);
                    if (Mathf.Abs(x) < 40f) continue;
                    Tree(new Vector3(x, 2.4f, z), R(18f, 32f), R(0.6f, 1.2f), new Color(0.28f, 0.4f, 0.2f) * R(0.85f, 1.1f), R(6f, 10f), 4);
                }
                // Palms on the outer edges.
                Model("palm-tree", new Vector3(-46f, 0f, 6f), 17f, 20f);
                Model("palm-tree", new Vector3(47f, 0f, 2f), 15f, 200f);
                // Bushes and ferns along the edges of the court: Preston's fern bush model where it's in, a few code bushes between.
                bool fernModel = GorillaGlb.Has("fern-bush");
                if (fernModel)
                    foreach (var (fx, fz) in new[] { (-20f, 4f), (21f, 7f), (-31f, 18f), (33f, 16f), (-16f, 20f), (18f, 21f) })
                        Model("fern-bush", new Vector3(fx, 0f, fz), R(1.8f, 2.4f), R(0f, 360f));
                for (int k = 0; k < (fernModel ? 16 : 40); k++)
                {
                    float side = k % 2 == 0 ? -1f : 1f, x = side * R(18f, 50f), z = R(-8f, 24f);
                    leaf.tint = new Color(0.3f, 0.45f, 0.18f) * R(0.8f, 1.15f);
                    leaf.Blob(new Vector3(x, 0f, z), new Vector3(R(1.5f, 3f), R(1f, 2f), R(1.5f, 3f)), 4, 7, 2f);
                }
                leaf.tint = Color.white;

                // Cliffs far behind, a waterfall pouring down them, mist at its foot.
                far.tint = new Color(0.55f, 0.58f, 0.48f);
                Ridge(far, 260f, 45f, 95f, 0.09f, 5.3f, -70f, 70f, 70);
                farther.tint = new Color(0.62f, 0.66f, 0.6f);
                Ridge(farther, 520f, 60f, 160f, 0.05f, 9.1f);
                Pack falls = new Pack();
                foreach (var (fx, fw) in new (float, float)[0]) // the painting has the waterfall now
                {
                    float fz = 260f * Mathf.Cos(Mathf.Asin(fx / 260f)) - 3f;
                    falls.QuadTo(new Vector3(fx - fw, -2f, fz), new Vector3(fx + fw, -2f, fz), new Vector3(fx + fw * 0.6f, 75f, fz), new Vector3(fx - fw * 0.6f, 75f, fz), Vector3.back, new Vector2(1f, 1f));
                }
                falls.Make(transform, "Waterfall", CityMat(Solid("white", Color.white), Solid("white", Color.white), new Color(0.6f, 0.65f, 0.65f), new Color(0.35f, 0.38f, 0.38f)));

                // Sunbeams slanting down through the canopy.
                for (int k = 0; k < 7; k++)
                {
                    float x = R(-40f, 40f), z = R(20f, 60f), w = R(2f, 5f);
                    Vector3 top = new Vector3(x - 14f, 40f, z + 6f), foot = new Vector3(x, 0f, z);
                    shafts.QuadTo(foot + Vector3.left * w, foot + Vector3.right * w, top + Vector3.right * w * 1.6f, top + Vector3.left * w * 1.6f, Vector3.back);
                }
            }

            // ---- The Moonlit Shrine: stone tiles wet with dew, a stone balustrade with lanterns, a red torii gate,
            // the shrine hall under its sweeping roof, cherry trees in bloom, misty mountains under the full moon.
            void Shrine()
            {
                Color red = new Color(0.72f, 0.16f, 0.1f), blossom = new Color(1f, 0.66f, 0.82f), stoneC = new Color(0.62f, 0.64f, 0.7f);
                foreach (var m in all) Lights(m, new Color(0.44f, 0.48f, 0.64f), new Color(0.34f, 0.38f, 0.52f), new Vector3(-0.35f, 0.6f, -0.5f));

                var tiles = GorillaBackdrop.FloorTexture(GorillaBackdrop.Ground.StoneTiles).albedo;
                Material courtM = CityMat(tiles, black, Color.white, Color.black);
                Lights(courtM, new Color(0.3f, 0.34f, 0.48f), new Color(0.26f, 0.3f, 0.42f), new Vector3(-0.35f, 0.6f, -0.5f));
                Pack court = new Pack();
                court.tint = new Color(0.5f, 0.52f, 0.6f);
                court.Quad(new Vector3(-90f, -0.03f, -40f), new Vector3(90f, -0.03f, -40f), new Vector3(90f, -0.03f, 17f), new Vector3(-90f, -0.03f, 17f), Vector3.up,
                           new Vector2(-90f, -40f) * 0.25f, new Vector2(90f, -40f) * 0.25f, new Vector2(90f, 17f) * 0.25f, new Vector2(-90f, 17f) * 0.25f);
                court.Quad(new Vector3(-90f, 2.2f, 17f), new Vector3(90f, 2.2f, 17f), new Vector3(90f, 2.2f, 90f), new Vector3(-90f, 2.2f, 90f), Vector3.up,
                           new Vector2(-90f, 17f) * 0.25f, new Vector2(90f, 17f) * 0.25f, new Vector2(90f, 90f) * 0.25f, new Vector2(-90f, 90f) * 0.25f);
                court.Make(transform, "Shrine court", courtM);

                // The terrace wall with a stone balustrade, stairs up through it in two places.
                stone.tint = stoneC * 0.8f;
                float[] gaps = { -12f, 9f };
                bool InGap(float x) => Mathf.Abs(x - gaps[0]) < 3f || Mathf.Abs(x - gaps[1]) < 3f;
                for (float x = -80f; x < 80f; x += 2f)
                {
                    float xm = x + 1f;
                    if (InGap(xm)) continue;
                    stone.Box(new Vector3(xm, 1.1f, 17.5f), new Vector3(2f, 2.2f, 1f), new Vector2(4f, 2f), 0f);
                    stone.Box(new Vector3(xm, 2.6f, 17.3f), new Vector3(0.25f, 0.8f, 0.25f), new Vector2(4f, 2f), 0f);
                    stone.Box(new Vector3(xm + 1f, 3.05f, 17.3f), new Vector3(2.05f, 0.15f, 0.35f), new Vector2(4f, 2f), 0f);
                }
                foreach (float g in gaps)
                    for (int s = 0; s < 6; s++)
                        stone.Box(new Vector3(g, 0.185f * (s + 1), 15.2f + s * 0.4f), new Vector3(6f, 0.37f * (s + 1), 0.6f), new Vector2(4f, 2f), 0f);
                stone.tint = Color.white;

                // Stone lanterns along the front and up on the terrace.
                void Lantern(Vector3 at, float s)
                {
                    if (Model("stone-lantern", at, 2.6f * s)) { Halo(halos, at + new Vector3(0f, 1.65f, 0f) * s, 1.4f * s); return; }
                    stone.tint = stoneC * 0.9f;
                    stone.Box(at + new Vector3(0f, 0.15f, 0f) * s, new Vector3(1.1f, 0.3f, 1.1f) * s, new Vector2(4f, 2f), 0f);
                    stone.Cylinder(at + new Vector3(0f, 0.3f, 0f) * s, 0.22f * s, 1.1f * s, 8, new Vector2(4f, 2f));
                    stone.Box(at + new Vector3(0f, 1.5f, 0f) * s, new Vector3(0.95f, 0.15f, 0.95f) * s, new Vector2(4f, 2f), 0f);
                    stone.Box(at + new Vector3(0f, 1.9f, 0f) * s, new Vector3(0.75f, 0.65f, 0.75f) * s, new Vector2(4f, 2f), 0f, null, false);
                    lamps.Box(at + new Vector3(0f, 1.9f, 0f) * s, new Vector3(0.5f, 0.45f, 0.77f) * s, Vector2.one, 0f);
                    stone.Roof(at + new Vector3(0f, 2.22f, 0f) * s, 1.4f * s, 1.4f * s, 0.55f * s, 0.05f);
                    stone.tint = Color.white;
                    Halo(halos, at + new Vector3(0f, 1.9f, 0f) * s, 1.6f * s);
                }
                foreach (float x in new[] { -30f, -19f, 19f, 30f }) Lantern(new Vector3(x, 0f, 14.5f), 1.2f);
                foreach (float x in new[] { -16f, -8f, 5f, 13f }) Lantern(new Vector3(x, 2.2f, 21f), 1.1f);

                // The torii gate over the left stairs.
                if (!Model("torii-gate", new Vector3(-12f, 2.2f, 26f), 8.6f))
                {
                    float gx = -12f, gz = 26f, y0 = 2.2f;
                    paint.tint = red;
                    for (int k = -1; k <= 1; k += 2)
                    {
                        paint.Cylinder(new Vector3(gx + k * 3.6f, y0, gz), 0.42f, 7.4f, 12, Vector2.one);
                        paint.tint = new Color(0.12f, 0.1f, 0.1f);
                        paint.Cylinder(new Vector3(gx + k * 3.6f, y0, gz), 0.5f, 0.6f, 12, Vector2.one);
                        paint.tint = red;
                    }
                    paint.Box(new Vector3(gx, y0 + 5.6f, gz), new Vector3(9.4f, 0.5f, 0.45f), Vector2.one, 0f);
                    paint.Box(new Vector3(gx, y0 + 6.5f, gz), new Vector3(0.5f, 1.3f, 0.3f), Vector2.one, 0f);
                    paint.Box(new Vector3(gx, y0 + 7.35f, gz), new Vector3(10.4f, 0.55f, 0.75f), Vector2.one, 0f);
                    paint.tint = new Color(0.12f, 0.1f, 0.1f);
                    paint.Box(new Vector3(gx, y0 + 7.85f, gz), new Vector3(10.6f, 0.45f, 0.95f), Vector2.one, 0f);
                    for (int k = -1; k <= 1; k += 2)
                        paint.Beam(new Vector3(gx + k * 5.2f, y0 + 7.85f, gz), new Vector3(gx + k * 6.6f, y0 + 8.45f, gz), 0.55f);
                    paint.tint = Color.white;
                }

                // The shrine hall on a stone base: red posts, lit paper doors, a two-tier sweeping roof.
                if (!Model("shrine-hall", new Vector3(14f, 2.2f, 38f), 11f))
                {
                    float hx = 14f, hz = 38f, y0 = 2.2f;
                    stone.tint = stoneC * 0.85f;
                    stone.Box(new Vector3(hx, y0 + 0.6f, hz), new Vector3(20f, 1.2f, 13f), new Vector2(4f, 2f), 0f);
                    for (int s = 0; s < 4; s++) stone.Box(new Vector3(hx, y0 + 0.15f + s * 0.3f, hz - 7f - (3 - s) * 0.4f), new Vector3(6f, 0.3f, 0.5f), new Vector2(4f, 2f), 0f);
                    stone.tint = Color.white;
                    wood.tint = new Color(0.4f, 0.26f, 0.2f);
                    wood.Box(new Vector3(hx, y0 + 1.2f + 2.6f, hz + 0.5f), new Vector3(15f, 5.2f, 9f), new Vector2(2f, 2f), 0f);
                    wood.tint = Color.white;
                    for (float x = hx - 6f; x <= hx + 6.01f; x += 3f)
                    {
                        lamps.Box(new Vector3(x + 1.5f, y0 + 3.4f, hz - 4.02f), new Vector3(2.2f, 3.4f, 0.05f), Vector2.one, 0f);
                        Halo(halos, new Vector3(x + 1.5f, y0 + 3.4f, hz - 4.2f), 1.8f);
                    }
                    paint.tint = red;
                    for (float x = hx - 7.5f; x <= hx + 7.51f; x += 3f) paint.Cylinder(new Vector3(x, y0 + 1.2f, hz - 5f), 0.3f, 5.4f, 10, Vector2.one);
                    paint.Box(new Vector3(hx, y0 + 6.4f, hz - 5f), new Vector3(16f, 0.5f, 0.4f), Vector2.one, 0f);
                    paint.tint = new Color(0.16f, 0.18f, 0.24f);
                    paint.Roof(new Vector3(hx, y0 + 6.6f, hz), 22f, 16f, 3.2f, 0.55f);
                    wood.tint = new Color(0.36f, 0.23f, 0.18f);
                    wood.Box(new Vector3(hx, y0 + 9.5f, hz), new Vector3(9f, 2f, 6f), new Vector2(2f, 2f), 0f);
                    paint.Roof(new Vector3(hx, y0 + 10.4f, hz), 15f, 10f, 3.4f, 0.6f);
                    paint.Box(new Vector3(hx, y0 + 13.85f, hz), new Vector3(10f, 0.35f, 0.5f), Vector2.one, 0f);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        paint.Beam(new Vector3(hx + k * 11f, y0 + 6.6f, hz - 8f), new Vector3(hx + k * 12.2f, y0 + 7.4f, hz - 8.8f), 0.4f);
                        paint.Beam(new Vector3(hx + k * 7.5f, y0 + 10.4f, hz - 5f), new Vector3(hx + k * 8.5f, y0 + 11.1f, hz - 5.6f), 0.35f);
                    }
                    paint.tint = Color.white; wood.tint = Color.white;
                }
                {
                    float y0 = 2.2f;
                    // Smaller halls off to the left and behind.
                    foreach (var (sx, sz, sw) in new[] { (-34f, 48f, 12f), (-52f, 60f, 10f), (42f, 62f, 10f) })
                    {
                        wood.tint = new Color(0.36f, 0.24f, 0.2f);
                        wood.Box(new Vector3(sx, y0 + 2.2f, sz), new Vector3(sw, 4.4f, sw * 0.6f), new Vector2(2f, 2f), 0f);
                        lamps.Box(new Vector3(sx, y0 + 2f, sz - sw * 0.3f - 0.03f), new Vector3(sw * 0.5f, 2f, 0.05f), Vector2.one, 0f);
                        paint.tint = new Color(0.16f, 0.18f, 0.24f);
                        paint.Roof(new Vector3(sx, y0 + 4.4f, sz), sw + 4f, sw * 0.6f + 4f, 3f, 0.5f);
                    }
                    paint.tint = Color.white; wood.tint = Color.white;
                    // Red railing along the terrace edge.
                    paint.tint = red * 0.9f;
                    foreach (var (a, b) in new[] { (-60f, -15.5f), (-8.5f, 5.5f), (12.5f, 60f) })
                    {
                        paint.Beam(new Vector3(a, y0 + 1.6f, 19.5f), new Vector3(b, y0 + 1.6f, 19.5f), 0.14f);
                        paint.Beam(new Vector3(a, y0 + 0.9f, 19.5f), new Vector3(b, y0 + 0.9f, 19.5f), 0.1f);
                        for (float x = a; x <= b; x += 2.5f) paint.Box(new Vector3(x, y0 + 0.85f, 19.5f), new Vector3(0.16f, 1.7f, 0.16f), Vector2.one, 0f);
                    }
                    paint.tint = Color.white;
                }

                // Cherry trees in bloom, glowing faintly pink in the moonlight.
                Pack bloom = new Pack();
                void Cherry(Vector3 at, float h, float spread)
                {
                    if (Model("cherry-tree", at, h * 1.1f, R(0f, 360f))) return;
                    bark.tint = new Color(0.3f, 0.24f, 0.24f);
                    Vector3 mid = at + new Vector3(R(-1f, 1f), h * 0.45f, R(-0.5f, 0.5f));
                    bark.Beam(at + Vector3.down * 0.3f, mid, h * 0.06f);
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 end = mid + new Vector3(R(-1f, 1f) * spread * 0.8f, R(0.3f, 0.6f) * h, R(-0.5f, 0.5f) * spread * 0.6f);
                        bark.Beam(mid, end, h * 0.035f);
                        for (int c = 0; c < 3; c++)
                        {
                            float sh = R(0.85f, 1.1f);
                            bloom.tint = new Color(blossom.r * sh, blossom.g * sh, blossom.b * sh, R(0.6f, 1f));
                            float r = R(0.3f, 0.45f) * spread;
                            bloom.Blob(end + new Vector3(R(-1f, 1f), R(-0.5f, 0.8f), R(-1f, 1f)) * spread * 0.3f, new Vector3(r, r * 0.7f, r), 4, 7, 2f);
                        }
                    }
                    bark.tint = Color.white;
                }
                Cherry(new Vector3(-30f, 2.2f, 26f), 10f, 7f);
                Cherry(new Vector3(30f, 2.2f, 24f), 11f, 7.5f);
                if (!Model("cherry-tree-2", new Vector3(-1f, 2.2f, 46f), 7.5f, 15f)) Cherry(new Vector3(-1f, 2.2f, 46f), 9f, 6f);
                var bloomM = CityMat(Leaves(), Leaves(), Color.white, new Color(0.32f, 0.12f, 0.2f));
                Lights(bloomM, new Color(0.42f, 0.4f, 0.55f), new Color(0.3f, 0.3f, 0.42f), new Vector3(-0.35f, 0.6f, -0.5f));
                bloom.Make(transform, "Cherry blossom", bloomM);
                // Pines on the hillside behind.
                for (int k = 0; k < 0; k++) // the painting has the hills and pines now
                {
                    float x = R(-200f, 200f), z = R(75f, 160f), h = R(8f, 18f);
                    leaf.tint = new Color(0.14f, 0.2f, 0.2f) * R(0.8f, 1.2f);
                    leaf.Cone(new Vector3(x, 2.2f + (z - 75f) * 0.25f, z), h * 0.3f, h, 7);
                }
                leaf.tint = Color.white;
                PaintedFar("shrine", 230f, 44f, 0.42f, 2.2f, 0.5f, 0.62f, new Color(0.9f, 0.92f, 1f));
                far.tint = new Color(0.22f, 0.26f, 0.34f);
                farther.tint = new Color(0.3f, 0.34f, 0.44f);
                Ridge(farther, 600f, 70f, 210f, 0.06f, 6.4f);
            }

            stone.Make(transform, "Stone", stoneM);
            wood.Make(transform, "Wood", woodM);
            leaf.Make(transform, "Leaves", leafM);
            bark.Make(transform, "Trunks", barkM);
            cloth.Make(transform, "Cloth", clothM);
            paint.Make(transform, "Painted", paintM);
            turf.Make(transform, "Ground", turfM);
            far.Make(transform, "Hills", farM);
            farther.Make(transform, "Mountains", fartherM);
            lamps.Make(transform, "Lit windows", lampM);
            halos.Make(transform, "Lamp glow", haloM);
            shafts.Make(transform, "Sunbeams", shaftM);
            if (crowd.v.Count > 0) crowd.Make(transform, "Crowd", new Material(Shader.Find("Sprites/Default")) { mainTexture = Crowd(), color = new Color(0.62f, 0.56f, 0.5f) });

            Sky(fog);
            skyMat.SetFloat("_Stars", 0f);
            if (layout == Layout.Castle)
            {
                // Low evening sun behind the castle, warm streaky cloud.
                skyMat.SetColor("_Zenith", new Color(0.33f, 0.45f, 0.66f));
                skyMat.SetColor("_Horizon", new Color(0.98f, 0.75f, 0.52f));
                skyMat.SetVector("_MoonDir", new Vector4(0.3f, 0.1f, 0.95f, 0f));
                skyMat.SetFloat("_MoonSize", 0.9997f);
                skyMat.SetColor("_MoonColor", new Color(1.4f, 1.15f, 0.8f));
                skyMat.SetFloat("_Clouds", 0.55f);
                skyMat.SetColor("_CloudColor", new Color(1f, 0.82f, 0.66f));
            }
            else if (layout == Layout.Temple)
            {
                // Hazy golden light, no sun disc (it's behind the canopy).
                skyMat.SetFloat("_Moon", 0f);
                skyMat.SetColor("_Zenith", new Color(0.55f, 0.66f, 0.72f));
                skyMat.SetColor("_Horizon", new Color(1f, 0.9f, 0.66f));
                skyMat.SetFloat("_Clouds", 0.35f);
                skyMat.SetColor("_CloudColor", new Color(1f, 0.95f, 0.85f));
            }
            else
            {
                // Night: a big full moon low over the mountains, stars, drifting cloud.
                skyMat.SetFloat("_Stars", 1f);
                skyMat.SetColor("_Zenith", new Color(0.03f, 0.05f, 0.12f));
                skyMat.SetColor("_Horizon", new Color(0.2f, 0.26f, 0.4f));
                skyMat.SetVector("_MoonDir", new Vector4(-0.22f, 0.16f, 0.96f, 0f));
                skyMat.SetFloat("_MoonSize", 0.9993f);
                skyMat.SetColor("_MoonColor", new Color(1f, 0.98f, 0.92f));
                skyMat.SetFloat("_Clouds", 0.6f);
                skyMat.SetColor("_CloudColor", new Color(0.22f, 0.27f, 0.38f));
            }
        }
    }
}
