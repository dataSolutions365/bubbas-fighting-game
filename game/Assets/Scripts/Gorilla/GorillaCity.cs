using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// The Rooftop arena as a real 3D city instead of a painted picture: the roof you fight on with its
    /// parapet, neighbouring roofs with water towers, an elevated highway with traffic, rows of buildings
    /// behind it and a downtown skyline far off, all with lit windows, under a night sky.
    /// Because every building is at its own real distance, near ones slide past far ones as the camera
    /// moves (parallax), like a filmed city.
    ///
    /// Built for phones: all the buildings of one kind are merged into one mesh (about 15 draw calls for
    /// the whole city), they use a one-pass shader with no real lights (Bubba/StageCity), cast no shadows,
    /// and the window textures are made in code at 256 px (no art files to download).
    public class GorillaCity : MonoBehaviour
    {
        /// The roof you fight on: x from -RoofHalf to +RoofHalf, z from RoofBack to RoofFront (the parapet).
        public const float RoofHalf = 30f, RoofFront = 10.5f, RoofBack = -40f;
        /// The highway's centre line crosses x = 0 at this z, turned this many degrees (its right end comes nearer).
        private const float HighwayZ = 36f, HighwayYaw = 15f;

        /// The river the bridge crosses: a clear strip, no buildings.
        private const float RiverZ = 200f, RiverHalf = 16f, RiverX0 = -380f, RiverX1 = 60f;
        private static bool OnRiver(float x, float z, float margin) =>
            x > RiverX0 - margin && x < RiverX1 + margin && Mathf.Abs(z - RiverZ) < RiverHalf + margin;

        /// Whether a building at (x, z) reaching <paramref name="margin"/> metres out would stand on the highway.
        private static bool OnHighway(float x, float z, float margin)
        {
            float a = HighwayYaw * Mathf.Deg2Rad;
            // Distance from the centre line, which runs along (cos a, 0, -sin a) through (0, 0, HighwayZ).
            float across = (x * Mathf.Sin(a) + (z - HighwayZ) * Mathf.Cos(a));
            return Mathf.Abs(across) < 4.5f + margin + 2f;
        }

        private Transform sky;
        private Material beacon;
        private Camera lastCam;
        private float lastFar;

        // ------------------------------------------------------------ mesh building

        /// Quads collected for one material, merged into a single mesh at the end.
        private class Pack
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Color> col = new List<Color>();
            /// Colour multiplied into the facade of whatever is added next, so buildings of one kind differ.
            public Color tint = Color.white;
            public readonly List<int> t = new List<int>();

            public void Quad(Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Vector3 normal, Vector2 ubl, Vector2 ubr, Vector2 utr, Vector2 utl)
            {
                int i = v.Count;
                v.Add(bl); v.Add(br); v.Add(tr); v.Add(tl);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(ubl); uv.Add(ubr); uv.Add(utr); uv.Add(utl);
                for (int k = 0; k < 4; k++) col.Add(tint);
                t.Add(i); t.Add(i + 3); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 1);
            }

            /// The four walls of a box (and its top, into <paramref name="roof"/> if given, else into this pack).
            /// Wall UVs are in metres / tile, with v from the world height so window rows line up.
            public void Box(Vector3 center, Vector3 size, Vector2 tile, float uOffset, Pack roof = null, bool top = true, float vOffset = 0f)
            {
                Vector3 h = size * 0.5f;
                float y0 = center.y - h.y, y1 = center.y + h.y;
                var faces = new[] { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
                float along = uOffset;
                foreach (var N in faces)
                {
                    Vector3 R = Vector3.Cross(N, Vector3.up); // the viewer's right, looking at this face
                    float hw = Mathf.Abs(Vector3.Dot(R, h)), hd = Mathf.Abs(Vector3.Dot(N, h));
                    Vector3 c = new Vector3(center.x, 0f, center.z) + N * hd;
                    Vector3 bl = c - R * hw + Vector3.up * y0, br = c + R * hw + Vector3.up * y0;
                    Vector3 tr = c + R * hw + Vector3.up * y1, tl = c - R * hw + Vector3.up * y1;
                    float u0 = along / tile.x, u1 = (along + hw * 2f) / tile.x, v0 = y0 / tile.y + vOffset, v1 = y1 / tile.y + vOffset;
                    Quad(bl, br, tr, tl, N, new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
                    along += hw * 2f;
                }
                if (!top) return;
                var p = roof ?? this;
                float x0 = center.x - h.x, x1 = center.x + h.x, z0 = center.z - h.z, z1 = center.z + h.z;
                p.Quad(new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.up,
                       new Vector2(x0, z0) * 0.25f, new Vector2(x1, z0) * 0.25f, new Vector2(x1, z1) * 0.25f, new Vector2(x0, z1) * 0.25f);
            }

            public void Cylinder(Vector3 bottom, float radius, float height, int seg, Vector2 tile, bool cap = true)
            {
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, -Mathf.Cos(a0)), d1 = new Vector3(Mathf.Sin(a1), 0f, -Mathf.Cos(a1));
                    Vector3 nrm = (d0 + d1).normalized;
                    float u0 = a0 * radius / tile.x, u1 = a1 * radius / tile.x;
                    Quad(bottom + d0 * radius, bottom + d1 * radius, bottom + d1 * radius + Vector3.up * height, bottom + d0 * radius + Vector3.up * height, nrm,
                         new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, height / tile.y), new Vector2(u0, height / tile.y));
                    if (cap)
                    {
                        Vector3 top = bottom + Vector3.up * height;
                        int k = v.Count;
                        v.Add(top); v.Add(top + d1 * radius); v.Add(top + d0 * radius);
                        for (int j = 0; j < 3; j++) { n.Add(Vector3.up); uv.Add(Vector2.zero); col.Add(tint); }
                        t.Add(k); t.Add(k + 1); t.Add(k + 2);
                    }
                }
            }

            /// A square beam from a to b (cables, braces): any angle, unlike Box.
            public void Beam(Vector3 a, Vector3 b, float thick)
            {
                Vector3 dir = (b - a).normalized;
                Vector3 s1 = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized * thick * 0.5f;
                Vector3 s2 = Vector3.Cross(dir, s1).normalized * thick * 0.5f;
                Vector3[] side = { s1 + s2, s1 - s2, -s1 - s2, -s1 + s2 };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p0 = side[i], p1 = side[(i + 1) % 4];
                    Vector3 nrm = (p0 + p1).normalized;
                    // Wound so the face points out along nrm.
                    if (Vector3.Dot(Vector3.Cross(p1 - p0, dir), nrm) < 0f) { var t0 = p0; p0 = p1; p1 = t0; }
                    Quad(a + p0, a + p1, b + p1, b + p0, nrm, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                }
            }

            public void Cone(Vector3 bottom, float radius, float height, int seg)
            {
                Vector3 apex = bottom + Vector3.up * height;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, -Mathf.Cos(a0)), d1 = new Vector3(Mathf.Sin(a1), 0f, -Mathf.Cos(a1));
                    Vector3 nrm = ((d0 + d1).normalized * height + Vector3.up * radius).normalized;
                    int k = v.Count;
                    v.Add(bottom + d0 * radius); v.Add(apex); v.Add(bottom + d1 * radius);
                    for (int j = 0; j < 3; j++) { n.Add(nrm); col.Add(tint); }
                    uv.Add(Vector2.zero); uv.Add(new Vector2(0.5f, 1f)); uv.Add(Vector2.right);
                    t.Add(k); t.Add(k + 1); t.Add(k + 2);
                }
            }

            public GameObject Make(Transform parent, string name, Material m)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                if (v.Count == 0) return go;
                var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(col); mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                return go;
            }
        }

        // ------------------------------------------------------------ window textures

        private struct Facade
        {
            public string key;
            public Color frame, glass, warm, cool;
            public float insetX, insetY, lit, coolShare, darkFloors;
            public Vector2 cell; // metres per window
        }

        private const int Cells = 16, Px = 512;

        /// A facade tile of 16 x 16 windows: the wall colour (albedo) and the lit windows (glow), from the same random draw.
        private static (Texture2D albedo, Texture2D glow) Windows(Facade f, int seed)
        {
            var a = new Color32[Px * Px];
            var g = new Color32[Px * Px];
            int per = Px / Cells;
            for (int cy = 0; cy < Cells; cy++)
            {
                bool darkFloor = Hash(cy, 999, seed) < f.darkFloors;
                for (int cx = 0; cx < Cells; cx++)
                {
                    float r1 = Hash(cx, cy, seed), r2 = Hash(cx + 31, cy + 17, seed), r3 = Hash(cx + 7, cy + 59, seed);
                    bool lit = !darkFloor && r1 < f.lit;
                    Color glowC = (r2 < f.coolShare ? f.cool : f.warm) * Mathf.Lerp(0.45f, 1f, r3);
                    float blind = Mathf.Lerp(0.55f, 1f, Hash(cx + 3, cy + 91, seed)); // how far the blind is down
                    for (int py = 0; py < per; py++)
                        for (int px = 0; px < per; px++)
                        {
                            float lx = (px + 0.5f) / per, ly = (py + 0.5f) / per;
                            bool win = lx > f.insetX && lx < 1f - f.insetX && ly > f.insetY && ly < 1f - f.insetY;
                            int idx = (cy * per + py) * Px + cx * per + px;
                            float grain = 0.9f + 0.1f * Hash(cx * per + px, cy * per + py, seed + 5);
                            if (!win)
                            {
                                a[idx] = (Color32)(f.frame * grain);
                                g[idx] = new Color32(0, 0, 0, 255);
                                continue;
                            }
                            float wy = (ly - f.insetY) / (1f - 2f * f.insetY);
                            a[idx] = (Color32)(f.glass * grain);
                            if (lit)
                            {
                                // Brighter low in the window, dimmer where the blind hangs.
                                float k = wy > blind ? 0.35f : Mathf.Lerp(1f, 0.75f, wy);
                                g[idx] = (Color32)(glowC * k);
                            }
                            else g[idx] = (Color32)(f.glass * 0.25f * grain);
                        }
                }
            }
            return (Tex(f.key + "a", a), Tex(f.key + "g", g));
        }

        private static Texture2D Tex(string name, Color32[] px)
        {
            var t = new Texture2D(Px, Px, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4, filterMode = FilterMode.Trilinear };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        private static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// Billboards: four bright swirling designs in one 2 x 2 picture.
        private static Texture2D Billboards()
        {
            // Four night-time ads: a dark panel with one bright shape and a stripe of "text", not a full rainbow,
            // so they glow like real signs without being the brightest thing behind the fight.
            const int W = 256;
            var px = new Color32[W * W];
            Color[] accent = { new Color(1f, 0.3f, 0.6f), new Color(0.3f, 0.85f, 1f), new Color(1f, 0.6f, 0.2f), new Color(0.5f, 1f, 0.55f) };
            Color[] panel = { new Color(0.12f, 0.05f, 0.18f), new Color(0.03f, 0.08f, 0.16f), new Color(0.15f, 0.06f, 0.03f), new Color(0.03f, 0.12f, 0.08f) };
            for (int y = 0; y < W; y++)
                for (int x = 0; x < W; x++)
                {
                    int q = (x * 2 / W) + (y * 2 / W) * 2;
                    float u = (x % (W / 2)) / (W / 2f), v = (y % (W / 2)) / (W / 2f);
                    Color c = Color.Lerp(panel[q], panel[q] * 2.2f, v);
                    // The shape: a ring, a disc, a slash or a star-ish burst on the left third.
                    float dx = (u - 0.25f) * 2f, dy = (v - 0.5f) * 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float shape = q == 0 ? Mathf.Clamp01(1f - Mathf.Abs(r - 0.28f) * 18f)
                                : q == 1 ? Mathf.Clamp01((0.3f - r) * 14f)
                                : q == 2 ? Mathf.Clamp01(1f - Mathf.Abs(dx + dy * 1.4f) * 9f) * (r < 0.4f ? 1f : 0f)
                                : Mathf.Clamp01((0.18f + 0.12f * Mathf.Cos(Mathf.Atan2(dy, dx) * 5f) - r) * 12f);
                    c = Color.Lerp(c, accent[q], shape);
                    // Two lines of "lettering" on the right.
                    bool line = u > 0.5f && u < 0.92f && ((v > 0.55f && v < 0.68f) || (v > 0.34f && v < 0.42f && u < 0.8f));
                    if (line && Mathf.Repeat(u * 34f, 1f) < 0.75f) c = Color.Lerp(c, Color.white * 0.9f, 0.85f);
                    bool border = u < 0.02f || u > 0.98f || v < 0.04f || v > 0.96f;
                    px[y * W + x] = (Color32)(border ? new Color(0.05f, 0.05f, 0.06f) : c);
                }
            var t = new Texture2D(W, W, TextureFormat.RGBA32, true) { name = "billboards", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        // ------------------------------------------------------------ materials

        private static readonly Color AmbientC = new Color(0.2f, 0.19f, 0.25f), KeyC = new Color(0.16f, 0.12f, 0.12f);

        private static Material CityMat(Texture2D albedo, Texture2D glow, Color tint, Color glowC)
        {
            var m = new Material(Resources.Load<Shader>("Stages/StageCity"));
            if (albedo != null) m.SetTexture("_MainTex", albedo);
            if (glow != null) m.SetTexture("_GlowTex", glow);
            m.SetColor("_Tint", tint);
            m.SetColor("_Glow", glowC);
            m.SetColor("_Ambient", AmbientC);
            m.SetColor("_Key", KeyC);
            return m;
        }

        private static Texture2D Solid(string name, Color c)
        {
            var t = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = name };
            var px = new Color32[16];
            for (int i = 0; i < 16; i++) px[i] = c;
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        // ------------------------------------------------------------ the city

        public enum Layout { Rooftop, Alley }

        public static GorillaCity Build(Transform parent, Color fog, Layout layout = Layout.Rooftop)
        {
            var city = new GameObject("City").AddComponent<GorillaCity>();
            city.transform.SetParent(parent, false);
            city.Make(fog, layout);
            return city;
        }

        /// The Street Fight alley: brick walls this far either side of the middle.
        public const float AlleyHalf = 9.5f;

        private void Make(Color fog, Layout layout)
        {
            var rng = new System.Random(20261216);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // Three kinds of building, each its own window pattern.
            var glassF = new Facade { key = "glass", frame = new Color(0.16f, 0.2f, 0.26f), glass = new Color(0.1f, 0.13f, 0.2f), warm = new Color(1f, 0.85f, 0.6f), cool = new Color(0.75f, 0.88f, 1f), insetX = 0.06f, insetY = 0.14f, lit = 0.42f, coolShare = 0.7f, darkFloors = 0.15f, cell = new Vector2(2.4f, 3.6f) };
            var officeF = new Facade { key = "office", frame = new Color(0.42f, 0.4f, 0.38f), glass = new Color(0.12f, 0.12f, 0.14f), warm = new Color(1f, 0.82f, 0.52f), cool = new Color(0.85f, 0.92f, 1f), insetX = 0.2f, insetY = 0.22f, lit = 0.38f, coolShare = 0.35f, darkFloors = 0.12f, cell = new Vector2(2.6f, 3.4f) };
            var brickF = new Facade { key = "brick", frame = new Color(0.42f, 0.24f, 0.18f), glass = new Color(0.1f, 0.09f, 0.09f), warm = new Color(1f, 0.72f, 0.38f), cool = new Color(0.7f, 0.85f, 1f), insetX = 0.28f, insetY = 0.2f, lit = 0.32f, coolShare = 0.2f, darkFloors = 0.05f, cell = new Vector2(2.8f, 3.1f) };
            var (ga, gg) = Windows(glassF, 11);
            var (oa, og) = Windows(officeF, 23);
            var (ba, bg) = Windows(brickF, 37);
            var glassM = CityMat(ga, gg, Color.white, new Color(0.95f, 0.95f, 1f));
            var officeM = CityMat(oa, og, Color.white, new Color(0.9f, 0.85f, 0.8f));
            var brickM = CityMat(ba, bg, Color.white, new Color(1f, 0.9f, 0.8f));
            Vector2 Tile(Facade f) => f.cell * Cells;

            var concreteTex = GorillaBackdrop.FloorTexture(GorillaBackdrop.Ground.Concrete).albedo;
            var roofM = CityMat(concreteTex, Solid("black", Color.black), new Color(0.42f, 0.41f, 0.43f), Color.black);
            var metalM = CityMat(Solid("grey", new Color(0.5f, 0.5f, 0.52f)), Solid("black", Color.black), new Color(0.7f, 0.7f, 0.74f), Color.black);
            var rustM = CityMat(GorillaStage.Make("woodrust", 128, (x, y) =>
            {
                float plank = 0.75f + 0.25f * Mathf.PerlinNoise(Mathf.Floor(x * 24f) * 3.1f, y * 2f);
                float seam = Mathf.Repeat(x * 24f, 1f) < 0.08f ? 0.5f : 1f;
                float hoop = Mathf.Repeat(y * 5f, 1f) < 0.06f ? 0.45f : 1f;
                float v = plank * seam * hoop;
                return new Color(0.5f * v, 0.36f * v, 0.26f * v);
            }), Solid("black", Color.black), Color.white, Color.black);
            var lampM = CityMat(Solid("black", Color.black), Solid("white", Color.white), Color.black, new Color(1f, 0.78f, 0.45f) * 1.4f);
            beacon = CityMat(Solid("black", Color.black), Solid("white", Color.white), Color.black, new Color(1f, 0.1f, 0.08f));
            var boardM = CityMat(Solid("black", Color.black), Billboards(), Color.black, Color.white * 0.9f);
            var groundM = CityMat(Solid("ground", new Color(0.3f, 0.3f, 0.32f)), Solid("black", Color.black), Color.white, Color.black);

            // Near things (inside about 40 m) and far things go in separate packs, so the far meshes' bounds stay small enough to be skipped when the camera turns away.
            Pack glass = new Pack(), office = new Pack(), brick = new Pack(), roofs = new Pack(), metal = new Pack(), rust = new Pack(), lamps = new Pack(), beacons = new Pack(), boards = new Pack(), ground = new Pack();
            Pack nearOffice = new Pack(), nearBrick = new Pack(), nearRoofs = new Pack();

            void Building(Pack p, Facade f, Pack roof, float x, float z, float w, float d, float top, float bottom = -60f, bool escapes = false, int escapeFace = 0)
            {
                // Each building its own shade, so a row of them doesn't read as one block.
                float shade = R(0.7f, 1.15f);
                // Alpha is how many of its lights are on: some buildings are mostly asleep, some lit up.
                p.tint = new Color(shade * R(0.9f, 1.1f), shade, shade * R(0.9f, 1.1f), rng.NextDouble() < 0.2 ? R(0.25f, 0.5f) : R(0.75f, 1.3f));
                // A random start in the window pattern (whole floors, so the rows stay level) so no two look alike.
                p.Box(new Vector3(x, (top + bottom) * 0.5f, z), new Vector3(w, top - bottom, d), Tile(f), R(0f, 200f), roof, true, Mathf.Floor(R(0f, Cells)) / Cells);
                p.tint = Color.white;
                if (top - bottom < 8f) return;
                // A cornice round the top and a ledge lower down, so the walls aren't flat slabs.
                roof.tint = new Color(shade * 0.8f, shade * 0.8f, shade * 0.82f);
                roof.Box(new Vector3(x, top + 0.3f, z), new Vector3(w + 0.7f, 0.6f, d + 0.7f), new Vector2(4f, 4f), 0f);
                float ledge = top - R(4f, 9f);
                if (ledge > bottom + 4f) roof.Box(new Vector3(x, ledge, z), new Vector3(w + 0.35f, 0.3f, d + 0.35f), new Vector2(4f, 4f), 0f, null, false);
                roof.tint = Color.white;
                // Roof clutter: stair huts, air-conditioners, an antenna now and then.
                int boxes = rng.Next(1, 4);
                for (int k = 0; k < boxes; k++)
                {
                    float bw = R(1.5f, Mathf.Min(5f, w * 0.35f)), bh = R(1.2f, 3f);
                    roof.Box(new Vector3(x + R(-0.3f, 0.3f) * w, top + 0.6f + bh * 0.5f, z + R(-0.3f, 0.3f) * d), new Vector3(bw, bh, R(1.5f, Mathf.Min(5f, d * 0.35f))), new Vector2(4f, 4f), 0f);
                }
                if (rng.NextDouble() < 0.25) metal.Box(new Vector3(x + R(-0.3f, 0.3f) * w, top + 3.5f, z + R(-0.3f, 0.3f) * d), new Vector3(0.12f, 6f, 0.12f), new Vector2(4f, 4f), 0f);
                if (!escapes) return;
                // Fire escapes down the front (or the side facing the alley): a landing every other floor with a rail and the ladder between.
                float low = Mathf.Max(bottom, top - 40f, escapeFace != 0 ? 3.2f : -999f);
                if (escapeFace == 0)
                {
                    float fx = x + R(-0.25f, 0.25f) * w, fz = z - d * 0.5f - 0.6f;
                    for (float y = top - 3f; y > low; y -= 6.4f)
                    {
                        metal.Box(new Vector3(fx, y, fz), new Vector3(3.6f, 0.1f, 1.2f), new Vector2(4f, 4f), 0f);
                        metal.Box(new Vector3(fx, y + 0.5f, fz - 0.6f), new Vector3(3.6f, 0.05f, 0.05f), new Vector2(4f, 4f), 0f);
                        metal.Box(new Vector3(fx, y + 0.95f, fz - 0.6f), new Vector3(3.6f, 0.06f, 0.06f), new Vector2(4f, 4f), 0f);
                        metal.Box(new Vector3(fx + R(-1.2f, 1.2f), y - 3.2f, fz - 0.2f), new Vector3(0.5f, 6.4f, 0.08f), new Vector2(4f, 4f), 0f);
                    }
                }
                else
                {
                    float fz = z + R(-0.25f, 0.25f) * d, fx = x + escapeFace * (w * 0.5f + 0.6f), o = escapeFace * 0.6f;
                    for (float y = top - 3f; y > low; y -= 3.1f)
                    {
                        metal.Box(new Vector3(fx, y, fz), new Vector3(1.2f, 0.1f, 3.6f), new Vector2(4f, 4f), 0f);
                        metal.Box(new Vector3(fx + o, y + 0.5f, fz), new Vector3(0.05f, 0.05f, 3.6f), new Vector2(4f, 4f), 0f);
                        metal.Box(new Vector3(fx + o, y + 0.95f, fz), new Vector3(0.06f, 0.06f, 3.6f), new Vector2(4f, 4f), 0f);
                        for (int k = -1; k <= 1; k += 2) metal.Box(new Vector3(fx + o, y + 0.5f, fz + k * 1.8f), new Vector3(0.06f, 1f, 0.06f), new Vector2(4f, 4f), 0f);
                        // A stair running down to the landing below.
                        metal.Beam(new Vector3(fx, y, fz - 1.6f), new Vector3(fx, y - 3.1f, fz + 1.6f), 0.12f);
                    }
                }
            }

            // How tall a building at (x, z) must be for its top to stand <paramref name="degrees"/> above the fight camera's eye line.
            float Above(float x, float z, float degrees) => 2.4f + Mathf.Sqrt(x * x + (z + 13f) * (z + 13f)) * Mathf.Tan(degrees * Mathf.Deg2Rad);

            void WaterTower(float x, float z, float baseY, float scale)
            {
                float legH = 4.2f * scale, tankR = 2.1f * scale, tankH = 3.4f * scale, legR = tankR * 0.75f;
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                    Vector3 at = new Vector3(x + Mathf.Cos(a) * legR, baseY + legH * 0.5f, z + Mathf.Sin(a) * legR);
                    metal.Box(at, new Vector3(0.22f, legH, 0.22f) * scale, new Vector2(4f, 4f), 0f);
                }
                // Cross braces and a deck ring under the tank.
                for (int k = 0; k < 2; k++)
                {
                    float y = baseY + legH * (0.35f + 0.4f * k);
                    metal.Box(new Vector3(x, y, z - legR * 0.707f), new Vector3(legR * 1.45f, 0.12f * scale, 0.12f * scale), new Vector2(4f, 4f), 0f);
                    metal.Box(new Vector3(x, y, z + legR * 0.707f), new Vector3(legR * 1.45f, 0.12f * scale, 0.12f * scale), new Vector2(4f, 4f), 0f);
                    metal.Box(new Vector3(x - legR * 0.707f, y, z), new Vector3(0.12f * scale, 0.12f * scale, legR * 1.45f), new Vector2(4f, 4f), 0f);
                    metal.Box(new Vector3(x + legR * 0.707f, y, z), new Vector3(0.12f * scale, 0.12f * scale, legR * 1.45f), new Vector2(4f, 4f), 0f);
                }
                metal.Box(new Vector3(x, baseY + legH, z), new Vector3(tankR * 2.3f, 0.18f * scale, tankR * 2.3f), new Vector2(4f, 4f), 0f);
                rust.Cylinder(new Vector3(x, baseY + legH, z), tankR, tankH, 14, new Vector2(tankR * Mathf.PI * 2f, tankH));
                rust.Cone(new Vector3(x, baseY + legH + tankH, z), tankR * 1.06f, tankR * 0.55f, 14);
            }

            void Billboard(float x, float y, float z, float w, int design, float yaw = 0f)
            {
                float h = w * 0.5f;
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                Vector3 c = new Vector3(x, y, z), side = rot * Vector3.right, U = Vector3.up, N = rot * Vector3.back;
                float u0 = (design % 2) * 0.5f, v0 = (design / 2) * 0.5f;
                boards.Quad(c - side * w * 0.5f - U * h * 0.5f + N * 0.05f, c + side * w * 0.5f - U * h * 0.5f + N * 0.05f, c + side * w * 0.5f + U * h * 0.5f + N * 0.05f, c - side * w * 0.5f + U * h * 0.5f + N * 0.05f, N,
                            new Vector2(u0, v0), new Vector2(u0 + 0.5f, v0), new Vector2(u0 + 0.5f, v0 + 0.5f), new Vector2(u0, v0 + 0.5f));
                metal.Box(c - N * 0.2f, new Vector3(w + 0.4f, h + 0.4f, 0.3f), new Vector2(4f, 4f), 0f);
                metal.Box(c - N * 0.4f - U * (h * 0.5f + 2f) - side * w * 0.3f, new Vector3(0.35f, 4f, 0.35f), new Vector2(4f, 4f), 0f);
                metal.Box(c - N * 0.4f - U * (h * 0.5f + 2f) + side * w * 0.3f, new Vector3(0.35f, 4f, 0.35f), new Vector2(4f, 4f), 0f);
            }

            // ---- the Street Fight alley: brick walls close on both sides running off into the rain, fire escapes,
            // neon signs, wires overhead, and the lit cross street at the far end.
            void Alley()
            {
                var neonColors = new[] { new Color(1f, 0.25f, 0.7f), new Color(0.25f, 0.65f, 1f), new Color(0.3f, 1f, 0.9f), new Color(1f, 0.55f, 0.2f) };
                var neon = new Pack[neonColors.Length];
                var neonHalo = new Pack[neonColors.Length];
                for (int i = 0; i < neon.Length; i++) { neon[i] = new Pack(); neonHalo[i] = new Pack(); }
                Pack street = new Pack(), doorGlow = new Pack();

                // The street and its kerbs, on past the end of the round 3D floor.
                street.Quad(new Vector3(-AlleyHalf, -0.03f, -30f), new Vector3(AlleyHalf, -0.03f, -30f), new Vector3(AlleyHalf, -0.03f, 190f), new Vector3(-AlleyHalf, -0.03f, 190f), Vector3.up,
                            new Vector2(-AlleyHalf, -30f) * 0.25f, new Vector2(AlleyHalf, -30f) * 0.25f, new Vector2(AlleyHalf, 190f) * 0.25f, new Vector2(-AlleyHalf, 190f) * 0.25f);
                for (int side = -1; side <= 1; side += 2)
                    roofs.Box(new Vector3(side * (AlleyHalf - 0.9f), 0.08f, 80f), new Vector3(1.8f, 0.16f, 220f), new Vector2(4f, 4f), 0f);

                // The walls: a row of buildings each side, different heights and kinds, fire escapes on the alley side.
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = -30f;
                    int n = 0;
                    while (z < 175f)
                    {
                        float len = R(12f, 24f), depth = 16f, top = R(12f, 26f);
                        bool isBrick = rng.NextDouble() < 0.75;
                        float cx = side * (AlleyHalf + depth * 0.5f), cz = z + len * 0.5f;
                        if (isBrick) Building(brick, brickF, roofs, cx, cz, depth, len, top, -2f, z > -10f && rng.NextDouble() < 0.7, -side);
                        else Building(office, officeF, roofs, cx, cz, depth, len, top, -2f);
                        float face = side * AlleyHalf;
                        // A doorway with a lamp over it, a drainpipe, an air-conditioner or two.
                        if (n % 2 == 0)
                        {
                            float dz = cz + R(-len, len) * 0.3f;
                            roofs.Box(new Vector3(face - side * 0.05f, 1.2f, dz), new Vector3(0.12f, 2.4f, 1.4f), new Vector2(4f, 4f), 0f);
                            lamps.Box(new Vector3(face - side * 0.25f, 2.8f, dz), new Vector3(0.35f, 0.2f, 0.35f), new Vector2(4f, 4f), 0f);
                            const float g = 1.6f; Vector3 c = new Vector3(face - side * 0.5f, 2.6f, dz);
                            doorGlow.Quad(c + new Vector3(0f, -g, -g), c + new Vector3(0f, -g, g), c + new Vector3(0f, g, g), c + new Vector3(0f, g, -g), Vector3.left * side,
                                          Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                        }
                        metal.Box(new Vector3(face - side * 0.15f, top * 0.5f, z + 0.6f), new Vector3(0.18f, top, 0.18f), new Vector2(4f, 4f), 0f);
                        for (int k = 0; k < 2; k++)
                            metal.Box(new Vector3(face - side * 0.35f, R(4f, top - 2f), cz + R(-len, len) * 0.35f), new Vector3(0.7f, 0.55f, 0.9f), new Vector2(4f, 4f), 0f);
                        // A neon sign sticking out from the wall, facing down the alley, with its glow.
                        if (z > -8f && rng.NextDouble() < 0.7)
                        {
                            int ci = rng.Next(neonColors.Length);
                            float sy = R(4f, 9f), sh = R(1.6f, 3.2f), sz = cz + R(-len, len) * 0.3f, sx = face - side * 0.9f;
                            metal.Box(new Vector3(face - side * 0.45f, sy + sh * 0.5f, sz), new Vector3(0.9f, 0.1f, 0.1f), new Vector2(4f, 4f), 0f);
                            neon[ci].Box(new Vector3(sx, sy, sz), new Vector3(0.9f, sh, 0.18f), new Vector2(4f, 4f), 0f);
                            float g = sh * 0.9f; Vector3 c = new Vector3(sx, sy, sz - 0.3f);
                            neonHalo[ci].Quad(c + new Vector3(-g, -g, 0f), c + new Vector3(g, -g, 0f), c + new Vector3(g, g, 0f), c + new Vector3(-g, g, 0f), Vector3.back,
                                              Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                        }
                        z += len + R(0f, 2.5f);
                        n++;
                    }
                }

                // Wires and washing lines zig-zagging overhead.
                for (float z = 4f; z < 170f; z += R(6f, 14f))
                {
                    float ya = R(7f, 12f), yb = R(7f, 12f);
                    metal.Beam(new Vector3(-AlleyHalf, ya, z), new Vector3(0f, Mathf.Min(ya, yb) - 0.8f, z + 1.5f), 0.05f);
                    metal.Beam(new Vector3(0f, Mathf.Min(ya, yb) - 0.8f, z + 1.5f), new Vector3(AlleyHalf, yb, z + 3f), 0.05f);
                }

                // Dumpsters, crates and parked cars further down, getting lost in the rain.
                for (float z = 14f; z < 150f; z += R(9f, 20f))
                {
                    float side = rng.NextDouble() < 0.5 ? -1f : 1f, x = side * (AlleyHalf - 1.6f);
                    if (rng.NextDouble() < 0.6)
                    {
                        metal.tint = new Color(0.3f, 0.5f, 0.32f);
                        metal.Box(new Vector3(x, 0.65f, z), new Vector3(1.4f, 1.3f, 2.3f), new Vector2(4f, 4f), 0f);
                        metal.Box(new Vector3(x, 1.35f, z), new Vector3(1.5f, 0.1f, 2.4f), new Vector2(4f, 4f), 0f);
                        metal.tint = Color.white;
                    }
                    else roofs.Box(new Vector3(x + R(-0.3f, 0.3f), 0.45f, z), new Vector3(0.9f, 0.9f, 0.9f), new Vector2(4f, 4f), 0f);
                }

                // The cross street at the end: a lit row of shopfronts and taller buildings over it, a street lamp.
                Building(office, officeF, roofs, -30f, 196f, 50f, 14f, 34f, -2f);
                Building(brick, brickF, roofs, 22f, 196f, 36f, 14f, 22f, -2f, true);
                Building(glass, glassF, roofs, 5f, 260f, 30f, 30f, 95f, -2f);
                Building(glass, glassF, roofs, -40f, 300f, 34f, 30f, 140f, -2f);
                Building(office, officeF, roofs, 45f, 280f, 30f, 30f, 70f, -2f);
                for (int i = -1; i <= 1; i++)
                {
                    lamps.Box(new Vector3(i * 14f, 3f, 188.8f), new Vector3(9f, 2.6f, 0.2f), new Vector2(4f, 4f), 0f); // lit shop windows
                    metal.Box(new Vector3(i * 14f + 6f, 3.5f, 186f), new Vector3(0.2f, 7f, 0.2f), new Vector2(4f, 4f), 0f);
                    lamps.Box(new Vector3(i * 14f + 6f, 7.1f, 185.5f), new Vector3(0.6f, 0.2f, 0.9f), new Vector2(4f, 4f), 0f);
                }
                roofs.Box(new Vector3(0f, 0.02f, 182f), new Vector3(120f, 0.05f, 12f), new Vector2(4f, 4f), 0f, null, true);

                var asphalt = GorillaBackdrop.FloorTexture(GorillaBackdrop.Ground.Asphalt).albedo;
                street.Make(transform, "Alley street", CityMat(asphalt, Solid("black", Color.black), new Color(0.16f, 0.16f, 0.19f), Color.black));
                var halo = new Material(Shader.Find("Legacy Shaders/Particles/Additive")) { mainTexture = GorillaStage.Soft() };
                halo.SetColor("_TintColor", new Color(1f, 0.75f, 0.45f, 0.3f));
                doorGlow.Make(transform, "Door lamp glow", halo);
                for (int i = 0; i < neon.Length; i++)
                {
                    neon[i].Make(transform, "Neon " + i, CityMat(Solid("black", Color.black), Solid("white", Color.white), Color.black, neonColors[i] * 1.6f));
                    var h = new Material(Shader.Find("Legacy Shaders/Particles/Additive")) { mainTexture = GorillaStage.Soft() };
                    h.SetColor("_TintColor", new Color(neonColors[i].r, neonColors[i].g, neonColors[i].b, 0.35f));
                    neonHalo[i].Make(transform, "Neon glow " + i, h);
                }
            }

            Transform highway = null; const float hwTop = 3f;
            if (layout == Layout.Rooftop)
            {
                // ---- the roof you fight on: the building under it and a concrete parapet along the front and sides.
                nearOffice.Box(new Vector3(0f, -30.15f, (RoofFront + RoofBack) * 0.5f), new Vector3(RoofHalf * 2f, 60f, RoofFront - RoofBack), Tile(officeF), 0f, null, false);
                nearRoofs.Box(new Vector3(0f, 0.35f, RoofFront + 0.2f), new Vector3(RoofHalf * 2f + 0.8f, 0.7f, 0.4f), new Vector2(4f, 4f), 0f);
                nearRoofs.Box(new Vector3(0f, 0.76f, RoofFront + 0.2f), new Vector3(RoofHalf * 2f + 1f, 0.12f, 0.6f), new Vector2(4f, 4f), 0f); // coping
                nearRoofs.Box(new Vector3(-RoofHalf - 0.2f, 0.35f, (RoofFront + RoofBack) * 0.5f), new Vector3(0.4f, 0.7f, RoofFront - RoofBack), new Vector2(4f, 4f), 0f);
                nearRoofs.Box(new Vector3(RoofHalf + 0.2f, 0.35f, (RoofFront + RoofBack) * 0.5f), new Vector3(0.4f, 0.7f, RoofFront - RoofBack), new Vector2(4f, 4f), 0f);
                // A safety rail on the parapet and a roof-access ladder hoop, like the picture.
                for (float x = -RoofHalf; x <= RoofHalf; x += 3f) metal.Box(new Vector3(x, 1.2f, RoofFront + 0.2f), new Vector3(0.07f, 0.9f, 0.07f), new Vector2(4f, 4f), 0f);
                metal.Box(new Vector3(0f, 1.62f, RoofFront + 0.2f), new Vector3(RoofHalf * 2f, 0.07f, 0.07f), new Vector2(4f, 4f), 0f);
                metal.Box(new Vector3(0f, 1.2f, RoofFront + 0.2f), new Vector3(RoofHalf * 2f, 0.05f, 0.05f), new Vector2(4f, 4f), 0f);

                // ---- next-door roofs, just past the parapet: the closest layer, so they slide the most.
                // Kept below eye level so the highway and the skyline show over them.
                Building(nearBrick, brickF, nearRoofs, -20f, 18f, 16f, 10f, 0.4f, -60f, true);
                Building(nearOffice, officeF, nearRoofs, -4f, 17.5f, 12f, 9f, -3f);
                Building(nearBrick, brickF, nearRoofs, 9f, 19f, 13f, 10f, -1.2f, -60f, true);
                Building(nearOffice, officeF, nearRoofs, 23f, 17f, 12f, 9f, 1.2f);
                Building(nearBrick, brickF, nearRoofs, -42f, -4f, 18f, 30f, 4f, -60f, true);
                Building(nearOffice, officeF, nearRoofs, 44f, -14f, 20f, 28f, -3f);
                Building(nearOffice, officeF, nearRoofs, -40f, 22f, 12f, 14f, 8f);
                Building(nearBrick, brickF, nearRoofs, 42f, 8f, 12f, 8f, 5f, -60f, true);
                WaterTower(-22f, 18.5f, 0.4f, 1f);
                WaterTower(25f, 16.5f, 1.2f, 1f);
                WaterTower(-38f, 20f, 8f, 0.9f);
                Billboard(-17f, 4.6f, 14.5f, 7f, 0, 8f);
                Billboard(41f, 11f, 4.5f, 9f, 1, -10f);

                // ---- the elevated highway: it comes in big on the right, behind the next-door roofs, and runs off into the
                // city on the left, so you see its deck, lamps and traffic in perspective. Built along its own x axis, then turned.
                highway = new GameObject("Highway").transform;
                highway.SetParent(transform, false);
                highway.localPosition = new Vector3(0f, 0f, HighwayZ);
                highway.localRotation = Quaternion.Euler(0f, HighwayYaw, 0f);
                Pack hwRoad = new Pack(), hwMetal = new Pack(), hwLamps = new Pack(), hwHalo = new Pack();
                const float hwW = 9f, hwLen = 1100f;
                hwRoad.Box(new Vector3(0f, hwTop - 0.9f, 0f), new Vector3(hwLen, 1.8f, hwW), new Vector2(4f, 4f), 0f);
                hwRoad.Box(new Vector3(0f, hwTop + 0.27f, -hwW * 0.5f + 0.2f), new Vector3(hwLen, 0.55f, 0.4f), new Vector2(4f, 4f), 0f);
                hwRoad.Box(new Vector3(0f, hwTop + 0.27f, hwW * 0.5f - 0.2f), new Vector3(hwLen, 0.55f, 0.4f), new Vector2(4f, 4f), 0f);
                hwMetal.Box(new Vector3(0f, hwTop + 0.85f, -hwW * 0.5f + 0.2f), new Vector3(hwLen, 0.08f, 0.08f), new Vector2(4f, 4f), 0f);
                var halo = new Material(Shader.Find("Legacy Shaders/Particles/Additive")) { mainTexture = GorillaStage.Soft() };
                halo.SetColor("_TintColor", new Color(1f, 0.7f, 0.4f, 0.35f));
                for (float x = -hwLen * 0.5f + 15f; x < hwLen * 0.5f; x += 30f)
                {
                    hwRoad.Box(new Vector3(x, (hwTop - 1.8f - 60f) * 0.5f, 0f), new Vector3(2.4f, hwTop - 1.8f + 60f, 3.2f), new Vector2(4f, 4f), 0f, null, false);
                    // Street lamps on both sides, leaning over the lanes, each with a soft glow round it.
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float lx = x + (side < 0 ? 0f : 15f), lz = side * (hwW * 0.5f - 0.3f);
                        hwMetal.Box(new Vector3(lx, hwTop + 4f, lz), new Vector3(0.18f, 8f, 0.18f), new Vector2(4f, 4f), 0f);
                        hwMetal.Box(new Vector3(lx, hwTop + 7.9f, lz - side * 0.9f), new Vector3(0.14f, 0.14f, 1.9f), new Vector2(4f, 4f), 0f);
                        Vector3 head = new Vector3(lx, hwTop + 7.75f, lz - side * 1.8f);
                        hwLamps.Box(head, new Vector3(0.6f, 0.2f, 0.8f), new Vector2(4f, 4f), 0f);
                        const float g = 2.2f;
                        hwHalo.Quad(head + new Vector3(-g, -g, -0.6f), head + new Vector3(g, -g, -0.6f), head + new Vector3(g, g, -0.6f), head + new Vector3(-g, g, -0.6f), Vector3.back,
                                    Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    }
                }
                // Amber lights along the outside of the deck, so the highway reads as a lit line of road even edge-on.
                for (float x = -hwLen * 0.5f; x < hwLen * 0.5f; x += 7f)
                    hwLamps.Box(new Vector3(x, hwTop - 0.35f, -hwW * 0.5f - 0.05f), new Vector3(0.9f, 0.14f, 0.1f), new Vector2(4f, 4f), 0f);
                // Sign gantries over the lanes.
                foreach (float gx in new[] { -150f, -40f, 75f })
                {
                    hwMetal.Box(new Vector3(gx, hwTop + 3.5f, -hwW * 0.5f), new Vector3(0.35f, 7f, 0.35f), new Vector2(4f, 4f), 0f);
                    hwMetal.Box(new Vector3(gx, hwTop + 3.5f, hwW * 0.5f), new Vector3(0.35f, 7f, 0.35f), new Vector2(4f, 4f), 0f);
                    hwMetal.Box(new Vector3(gx, hwTop + 6.8f, 0f), new Vector3(0.5f, 0.6f, hwW + 0.6f), new Vector2(4f, 4f), 0f);
                    hwMetal.Box(new Vector3(gx, hwTop + 6f, -1.5f), new Vector3(5f, 1.8f, 0.15f), new Vector2(4f, 4f), 0f);
                }
                hwRoad.Make(highway, "Highway deck", roofM);
                hwMetal.Make(highway, "Highway steel", metalM);
                hwLamps.Make(highway, "Highway lamps", lampM);
                hwHalo.Make(highway, "Lamp glow", halo);

                // ---- rows of low buildings behind the highway. Heights are set by how high they look from the fight
                // camera (a few degrees over the eye line), so they make a skyline instead of a wall.
                for (int i = 0; i < 120; i++)
                {
                    float z = R(46f, 230f), spread = 70f + z * 1.1f, x = R(-spread, spread);
                    float top = Above(x, z, R(-2f, 3.5f));
                    bool isBrick = top < 22f && rng.NextDouble() < 0.65;
                    float w = R(10f, 22f) * (1f + z / 300f), d = R(10f, 20f);
                    if (OnHighway(x, z, Mathf.Max(w, d) * 0.75f) || OnRiver(x, z, Mathf.Max(w, d) * 0.6f)) continue;
                    if (isBrick) Building(brick, brickF, roofs, x, z, w, d, top, -60f, z < 120f);
                    else Building(office, officeF, roofs, x, z, w, d, top);
                    if (isBrick && rng.NextDouble() < 0.3) WaterTower(x + R(-w, w) * 0.25f, z + R(-d, d) * 0.2f, top, 0.9f);
                    if (i % 13 == 0) Billboard(x, top + 5f, z - d * 0.5f, R(9f, 13f), i % 4);
                }

                // ---- downtown: tall towers far off, tallest in the middle, most of them inside the frame.
                var tallest = new List<Vector3>();
                for (int i = 0; i < 80; i++)
                {
                    float z = R(220f, 480f), spread = z * 1.2f, x = R(-spread, spread);
                    float center = Mathf.Exp(-(x * x) / (2f * (0.3f * z) * (0.3f * z)));
                    float top = Above(x, z, R(2.5f, 6f) + R(3f, 9.5f) * center);
                    bool isGlass = rng.NextDouble() < 0.6;
                    var p = isGlass ? glass : office; var f = isGlass ? glassF : officeF;
                    float scale = z / 300f, w = R(16f, 30f) * scale, d = R(16f, 30f) * scale;
                    if (OnHighway(x, z, Mathf.Max(w, d) * 0.75f) || OnRiver(x, z, Mathf.Max(w, d) * 0.6f)) continue;
                    if (top > 90f && rng.NextDouble() < 0.75)
                    {
                        // Set back near the top, the way real towers step in.
                        float step = top * R(0.6f, 0.75f);
                        Building(p, f, roofs, x, z, w, d, step);
                        Building(p, f, roofs, x, z, w * 0.7f, d * 0.7f, top, step);
                    }
                    else Building(p, f, roofs, x, z, w, d, top);
                    tallest.Add(new Vector3(x, top, z));
                }
                tallest.Sort((a, b) => b.y.CompareTo(a.y));
                for (int i = 0; i < 7 && i < tallest.Count; i++)
                {
                    var t = tallest[i];
                    float mast = R(14f, 34f);
                    metal.Box(new Vector3(t.x, t.y + mast * 0.5f, t.z), new Vector3(1f, mast, 1f), new Vector2(4f, 4f), 0f);
                    beacons.Box(new Vector3(t.x, t.y + mast + 0.8f, t.z), new Vector3(2.2f, 1.6f, 2.2f), new Vector2(4f, 4f), 0f);
                }

                // ---- a suspension bridge over the river, off to the left behind the first rows, lights strung along its cables.
                {
                    const float deck = 1f, towerTop = 62f, zc = RiverZ;
                    float[] towers = { -250f, -70f };
                    float x0 = RiverX0 + 10f, x1 = RiverX1 - 10f;
                    roofs.Box(new Vector3((x0 + x1) * 0.5f, deck - 0.8f, zc), new Vector3(x1 - x0, 1.6f, 14f), new Vector2(4f, 4f), 0f);
                    foreach (float tx in towers)
                    {
                        for (int side = -1; side <= 1; side += 2)
                            roofs.Box(new Vector3(tx, (towerTop - 40f) * 0.5f, zc + side * 6.5f), new Vector3(3f, towerTop + 40f, 3f), new Vector2(4f, 4f), 0f);
                        roofs.Box(new Vector3(tx, towerTop - 4f, zc), new Vector3(2.6f, 2.5f, 16f), new Vector2(4f, 4f), 0f);
                        roofs.Box(new Vector3(tx, towerTop * 0.55f, zc), new Vector3(2.6f, 2.5f, 16f), new Vector2(4f, 4f), 0f);
                        beacons.Box(new Vector3(tx, towerTop + 1f, zc), new Vector3(2f, 1.4f, 2f), new Vector2(4f, 4f), 0f);
                    }
                    // Main cables: down from each tower top to the deck ends and sagging between the towers.
                    Vector3 Cable(float x, float side)
                    {
                        float t0 = towers[0], t1 = towers[1], y;
                        if (x < t0) y = Mathf.Lerp(deck + 2f, towerTop, Mathf.Pow((x - x0) / (t0 - x0), 1.6f));
                        else if (x > t1) y = Mathf.Lerp(towerTop, deck + 2f, 1f - Mathf.Pow(1f - (x - t1) / (x1 - t1), 1.6f));
                        else { float k = (x - (t0 + t1) * 0.5f) / ((t1 - t0) * 0.5f); y = deck + 4f + (towerTop - deck - 4f) * k * k; }
                        return new Vector3(x, y, zc + side * 6.5f);
                    }
                    for (int side = -1; side <= 1; side += 2)
                    {
                        const int segs = 44;
                        for (int i = 0; i < segs; i++)
                        {
                            float xa = Mathf.Lerp(x0, x1, (float)i / segs), xb = Mathf.Lerp(x0, x1, (float)(i + 1) / segs);
                            Vector3 a = Cable(xa, side), b = Cable(xb, side);
                            metal.Beam(a, b, 0.7f);
                            if (i % 2 == 0) lamps.Box(a + Vector3.up * 0.5f, Vector3.one * 0.9f, new Vector2(4f, 4f), 0f);
                            if (a.y > deck + 3f) metal.Box(new Vector3(xa, (a.y + deck) * 0.5f, a.z), new Vector3(0.15f, a.y - deck, 0.15f), new Vector2(4f, 4f), 0f);
                        }
                        for (float x = x0; x < x1; x += 14f) lamps.Box(new Vector3(x, deck + 0.6f, zc + side * 7.2f), new Vector3(0.6f, 0.6f, 0.3f), new Vector2(4f, 4f), 0f);
                    }
                }

                // ---- the rest of the city all round, for the replays and finishers that look the other way.
                for (int i = 0; i < 70; i++)
                {
                    float a = R(0f, Mathf.PI * 2f), r = R(90f, 320f);
                    float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                    if (z > 40f && Mathf.Abs(x) < 70f + z) continue; // the view ahead is already full
                    if (Mathf.Abs(x) < 48f && z > -60f) continue;    // keep clear of our roof and the next-door ones
                    if (OnHighway(x, z, 22f)) continue;
                    float top = Above(x, z, R(1f, 8f));
                    bool isBrick = top < 28f;
                    if (isBrick) Building(brick, brickF, roofs, x, z, R(12f, 24f), R(12f, 24f), top);
                    else Building(office, officeF, roofs, x, z, R(14f, 28f), R(14f, 28f), top);
                }

            }
            else Alley();

            // Streets far below (mostly lost in the haze).
            ground.Quad(new Vector3(-1000f, -40f, -1000f), new Vector3(1000f, -40f, -1000f), new Vector3(1000f, -40f, 1000f), new Vector3(-1000f, -40f, 1000f), Vector3.up,
                        Vector2.zero, Vector2.right, Vector2.one, Vector2.up);

            nearOffice.Make(transform, "Next door (office)", officeM);
            nearBrick.Make(transform, "Next door (brick)", brickM);
            nearRoofs.Make(transform, "Parapet and roofs nearby", roofM);
            glass.Make(transform, "Glass towers", glassM);
            office.Make(transform, "Office buildings", officeM);
            brick.Make(transform, "Brick buildings", brickM);
            roofs.Make(transform, "Roofs and highway", roofM);
            metal.Make(transform, "Steel", metalM);
            rust.Make(transform, "Water tanks", rustM);
            lamps.Make(transform, "Street lamps", lampM);
            beacons.Make(transform, "Aircraft lights", beacon);
            boards.Make(transform, "Billboards", boardM);
            ground.Make(transform, "Streets below", groundM);

            if (highway != null) Traffic(highway, hwTop);
            Sky(fog);
        }

        /// Car lights streaking along the highway: white headlights one way, red tail lights the other.
        private void Traffic(Transform road, float deck)
        {
            for (int lane = 0; lane < 2; lane++)
            {
                bool toward = lane == 0;
                var ps = GorillaStage.Particles(road, new Vector3(0f, deck + 0.75f, toward ? -1.8f : 1.8f), GorillaStage.Soft(), true);
                ps.transform.localRotation = Quaternion.identity;
                var m = ps.main;
                m.loop = true; m.prewarm = true;
                m.simulationSpace = ParticleSystemSimulationSpace.Local;
                m.startLifetime = 34f; m.startSpeed = 0f;
                m.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1f);
                m.startColor = toward ? new Color(1f, 0.93f, 0.8f, 1f) : new Color(1f, 0.15f, 0.08f, 1f);
                m.maxParticles = 300;
                var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.Local;
                float speed = toward ? -30f : 27f;
                v.x = new ParticleSystem.MinMaxCurve(speed * 0.85f, speed * 1.15f);
                v.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(10f, 0.1f, 1.5f);
                sh.position = new Vector3(toward ? 500f : -500f, 0f, 0f);
                var em = ps.emission; em.rateOverTime = 7f;
                var look = ps.GetComponent<ParticleSystemRenderer>();
                look.renderMode = ParticleSystemRenderMode.Stretch; look.lengthScale = 3f; look.velocityScale = 0.15f;
                ps.Play();
            }
        }

        private void Sky(Color fog)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = "Night sky";
            Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(transform, false);
            s.transform.localScale = Vector3.one * 80f;
            var r = s.GetComponent<MeshRenderer>();
            var m = new Material(Resources.Load<Shader>("Stages/StageSky"));
            m.SetColor("_Horizon", new Color(0.32f, 0.21f, 0.2f)); // city light glowing on the haze
            m.SetColor("_Below", fog);
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            sky = s.transform;
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Follow(cam);
            if (beacon != null)
            {
                float blink = Mathf.Repeat(Time.time, 1.8f) < 0.3f ? 1.6f : 0.12f;
                beacon.SetColor("_Glow", new Color(1f, 0.1f, 0.08f) * blink);
            }
        }

        /// Keeps the sky round the camera and the far towers inside its view distance.
        public void Follow(Camera cam)
        {
            if (sky != null) sky.position = cam.transform.position;
            if (cam != lastCam) { RestoreFar(); lastCam = cam; lastFar = cam.farClipPlane; }
            if (cam.farClipPlane < 1100f) cam.farClipPlane = 1100f;
        }

        private void RestoreFar()
        {
            if (lastCam != null) lastCam.farClipPlane = lastFar;
        }

        private void OnDestroy() => RestoreFar();
    }
}
