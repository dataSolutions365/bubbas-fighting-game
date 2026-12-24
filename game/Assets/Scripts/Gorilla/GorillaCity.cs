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
    public partial class GorillaCity : MonoBehaviour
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
        private Material skyMat;
        private Transform lighthouseBeam;
        private Material beacon;
        private Camera lastCam;
        private Layout builtLayout;
        /// The film look for the 3D arenas (the intro's post-processing, gentler): bloom on lamps and windows, a grade, a vignette.
        private Bubba.Intro.IntroPost post;
        private bool addedPost;
        /// Off for a quick comparison or on a weak phone.
        public static bool FilmLook = true;
        /// Leaves the camera's colour grade alone (a second city shown for a moment, like the Polar Bear's Ice Lake).
        [System.NonSerialized] public bool NoGrade;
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

            /// A quad turned so its front faces <paramref name="facing"/>, whatever order the corners came in.
            public void QuadTo(Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Vector3 facing, Vector2 uvScale = default)
            {
                Vector3 nrm = Vector3.Cross(tl - bl, br - bl).normalized;
                if (Vector3.Dot(nrm, facing) < 0f) { (bl, br) = (br, bl); (tl, tr) = (tr, tl); nrm = -nrm; }
                Vector2 s = uvScale == default ? Vector2.one : uvScale;
                Quad(bl, br, tr, tl, nrm, Vector2.zero, new Vector2(s.x, 0f), s, new Vector2(0f, s.y));
            }

            /// A triangle seen from both sides (flags, bunting, cloth).
            public void Tri2(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 nrm = Vector3.Cross(b - a, c - a).normalized;
                int k = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(a); v.Add(c); v.Add(b);
                for (int j = 0; j < 3; j++) n.Add(nrm);
                for (int j = 0; j < 3; j++) n.Add(-nrm);
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up); uv.Add(Vector2.zero); uv.Add(Vector2.up); uv.Add(Vector2.right);
                for (int j = 0; j < 6; j++) col.Add(tint);
                for (int j = 0; j < 6; j++) t.Add(k + j);
            }

            /// A squashed low-poly sphere: tree canopies, bushes, boulders, statue parts.
            public void Blob(Vector3 c, Vector3 radius, int lat = 5, int lon = 8, float tileU = 1f)
            {
                for (int i = 0; i < lat; i++)
                    for (int j = 0; j < lon; j++)
                    {
                        Vector3 P(int a, int b)
                        {
                            float th = Mathf.PI * a / lat, ph = Mathf.PI * 2f * b / lon;
                            return new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), -Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                        }
                        Vector3 p00 = P(i, j), p01 = P(i, j + 1), p10 = P(i + 1, j), p11 = P(i + 1, j + 1);
                        Vector3 mid = (p00 + p01 + p10 + p11).normalized;
                        Vector3 S(Vector3 q) => c + Vector3.Scale(q, radius);
                        Vector3 nrm = new Vector3(mid.x / radius.x, mid.y / radius.y, mid.z / radius.z).normalized;
                        int k = v.Count;
                        v.Add(S(p00)); v.Add(S(p01)); v.Add(S(p11)); v.Add(S(p10));
                        for (int q = 0; q < 4; q++) { n.Add(nrm); col.Add(tint); }
                        float u0 = (float)j / lon * tileU, u1 = (float)(j + 1) / lon * tileU, v0 = (float)i / lat, v1 = (float)(i + 1) / lat;
                        uv.Add(new Vector2(u0, v0)); uv.Add(new Vector2(u1, v0)); uv.Add(new Vector2(u1, v1)); uv.Add(new Vector2(u0, v1));
                        // Outward: seen from outside, p00 -> p10 -> p11 runs clockwise.
                        t.Add(k); t.Add(k + 3); t.Add(k + 2); t.Add(k); t.Add(k + 2); t.Add(k + 1);
                    }
            }

            /// A hipped roof over a w x d base at height y: ridge along x, eaves sticking out, a flat underside.
            public void Roof(Vector3 baseC, float w, float d, float h, float ridge = 0.45f)
            {
                float hw = w * 0.5f, hd = d * 0.5f, hr = w * ridge * 0.5f;
                Vector3 a = baseC + new Vector3(-hw, 0f, -hd), b = baseC + new Vector3(hw, 0f, -hd), c = baseC + new Vector3(hw, 0f, hd), e = baseC + new Vector3(-hw, 0f, hd);
                Vector3 r0 = baseC + new Vector3(-hr, h, 0f), r1 = baseC + new Vector3(hr, h, 0f);
                QuadTo(a, b, r1, r0, new Vector3(0f, 1f, -1f), new Vector2(w * 0.5f, d * 0.4f));
                QuadTo(c, e, r0, r1, new Vector3(0f, 1f, 1f), new Vector2(w * 0.5f, d * 0.4f));
                QuadTo(b, c, r1, r1, new Vector3(1f, 1f, 0f), new Vector2(d * 0.5f, d * 0.4f));
                QuadTo(e, a, r0, r0, new Vector3(-1f, 1f, 0f), new Vector2(d * 0.5f, d * 0.4f));
                QuadTo(a, b, c, e, Vector3.down);
            }

            /// A cone of light hanging down from <paramref name="apex"/>: bright at the top, fading to nothing at the floor (for an additive material).
            public void LightCone(Vector3 apex, float radius, float height, Color c, int seg = 14)
            {
                Vector3 baseC = apex + Vector3.down * height;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, -Mathf.Cos(a0)) * radius, d1 = new Vector3(Mathf.Sin(a1), 0f, -Mathf.Cos(a1)) * radius;
                    int k = v.Count;
                    v.Add(apex); v.Add(baseC + d0); v.Add(baseC + d1);
                    for (int j = 0; j < 3; j++) { n.Add(Vector3.up); uv.Add(new Vector2(0.5f, 0.5f)); }
                    col.Add(c); col.Add(Color.clear); col.Add(Color.clear);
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
            public bool bricks;  // brick courses drawn in the wall between the windows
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
                                Color wall = f.frame * grain;
                                if (f.bricks)
                                {
                                    // Courses of brick: 8 per floor, each staggered half a brick, with lighter mortar.
                                    int gy = cy * per + py, gx = cx * per + px, course = gy / 4;
                                    bool mortar = gy % 4 == 0 || (gx + (course % 2) * 4) % 8 == 0;
                                    wall = mortar ? f.frame * 0.62f + new Color(0.12f, 0.11f, 0.1f) : wall * (0.85f + 0.3f * Hash(gx / 8, course, seed + 9));
                                }
                                a[idx] = (Color32)wall;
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

        /// Chain-link: a diamond mesh of wire, see-through between (one diamond per tile).
        private static Texture2D ChainLink() => GorillaStage.Make("chainlink", 64, (u, v) =>
        {
            float a = Mathf.Abs(Mathf.Repeat(u + v, 1f) - 0.5f), b = Mathf.Abs(Mathf.Repeat(u - v, 1f) - 0.5f);
            float wire = Mathf.Clamp01(1f - Mathf.Min(0.5f - a, 0.5f - b) / 0.06f);
            return new Color(1f, 1f, 1f, wire);
        });

        /// A crowd seen from behind a fence: heads and shoulders, some arms up, dark against the lights (one tile = 6 m).
        private static Texture2D Crowd()
        {
            const int W = 512, Hh = 128;
            var px = new Color32[W * Hh];
            var rng = new System.Random(7);
            int x = 0;
            while (x < W)
            {
                int w = rng.Next(18, 28), head = rng.Next(5, 8), top = rng.Next(84, 104);
                bool armUp = rng.NextDouble() < 0.25;
                float shade = 0.08f + 0.1f * (float)rng.NextDouble();
                for (int yy = 0; yy < Hh; yy++)
                    for (int xx = x; xx < x + w && xx < W; xx++)
                    {
                        float cx = x + w * 0.5f, dx = xx - cx;
                        float headY = top - head;
                        bool inHead = dx * dx + (yy - headY) * (yy - headY) < head * head;
                        bool inBody = yy < top - head * 2 + 2 && Mathf.Abs(dx) < w * 0.5f - Mathf.Max(0f, (yy - (top - head * 3)) * 0.6f);
                        bool inArm = armUp && yy > top - head * 2 && yy < top + 14 && Mathf.Abs(dx - w * 0.32f) < 2.2f;
                        if (!(inHead || inBody || inArm)) continue;
                        // A little rim light along the tops, from the lamps over the pit.
                        float rim = inHead && yy > headY + head * 0.4f ? 0.12f : 0f;
                        float c = shade + rim;
                        px[yy * W + xx] = new Color32((byte)(c * 255), (byte)(c * 240), (byte)(c * 225), 255);
                    }
                x += w - rng.Next(2, 7);
            }
            var t = new Texture2D(W, Hh, TextureFormat.RGBA32, true) { name = "crowd", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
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

        public enum Layout { Rooftop, Alley, Pit, Foundry, Factory, Harbor, Castle, Temple, Shrine, Fire, Cliff, IceLake, Palace, Dino, Boxing }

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
            builtLayout = layout;
            if (layout >= Layout.Fire) { Wild(fog, layout); return; }
            if (layout >= Layout.Castle) { Outdoor(fog, layout); return; }
            var rng = new System.Random(20261216);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // Three kinds of building, each its own window pattern.
            var glassF = new Facade { key = "glass", frame = new Color(0.16f, 0.2f, 0.26f), glass = new Color(0.1f, 0.13f, 0.2f), warm = new Color(1f, 0.85f, 0.6f), cool = new Color(0.75f, 0.88f, 1f), insetX = 0.06f, insetY = 0.14f, lit = 0.42f, coolShare = 0.7f, darkFloors = 0.15f, cell = new Vector2(2.4f, 3.6f) };
            var officeF = new Facade { key = "office", frame = new Color(0.42f, 0.4f, 0.38f), glass = new Color(0.12f, 0.12f, 0.14f), warm = new Color(1f, 0.82f, 0.52f), cool = new Color(0.85f, 0.92f, 1f), insetX = 0.2f, insetY = 0.22f, lit = 0.38f, coolShare = 0.35f, darkFloors = 0.12f, cell = new Vector2(2.6f, 3.4f) };
            var brickF = new Facade { key = "brick", frame = new Color(0.42f, 0.24f, 0.18f), glass = new Color(0.1f, 0.09f, 0.09f), warm = new Color(1f, 0.72f, 0.38f), cool = new Color(0.7f, 0.85f, 1f), insetX = 0.28f, insetY = 0.2f, lit = 0.32f, coolShare = 0.2f, darkFloors = 0.05f, cell = new Vector2(2.8f, 3.1f), bricks = true };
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
            Pack glowCones = new Pack(), fence = new Pack(), crowd = new Pack(), purple = new Pack();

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
                var neonWash = new Pack[neonColors.Length];
                var neonPuddle = new Pack[neonColors.Length];
                for (int i = 0; i < neon.Length; i++) { neon[i] = new Pack(); neonHalo[i] = new Pack(); neonWash[i] = new Pack(); neonPuddle[i] = new Pack(); }
                // Brighter walls than the far-off city: they're close, and lit by the signs and lamps in the alley.
                foreach (var m in new[] { brickM, officeM, roofM, metalM }) m.SetColor("_Ambient", new Color(0.42f, 0.36f, 0.48f));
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
                        // Neon signs sticking out from the wall, facing down the alley, with their glow on the wall and in the wet street.
                        int signs = z < 70f ? 2 : rng.NextDouble() < 0.6 ? 1 : 0;
                        for (int k = 0; k < signs; k++)
                        {
                            if (z + len < -6f) break;
                            int ci = rng.Next(neonColors.Length);
                            bool tall = rng.NextDouble() < 0.6;
                            float sy = R(3.6f, 8f), sh = tall ? R(2.4f, 4.4f) : R(0.9f, 1.4f), sw = tall ? R(0.8f, 1.2f) : R(2.4f, 3.6f);
                            float sz = cz + R(-len, len) * 0.32f, sx = face - side * (tall ? 1f : 0.25f);
                            if (tall)
                            {
                                metal.Box(new Vector3(face - side * 0.5f, sy + sh * 0.5f - 0.2f, sz), new Vector3(1f, 0.1f, 0.1f), new Vector2(4f, 4f), 0f);
                                metal.Box(new Vector3(sx, sy, sz), new Vector3(sw * 0.9f, sh + 0.3f, 0.12f), new Vector2(4f, 4f), 0f);
                                neon[ci].Box(new Vector3(sx, sy, sz - 0.08f), new Vector3(sw * 0.7f, sh, 0.06f), new Vector2(4f, 4f), 0f);
                                neon[ci].Box(new Vector3(sx, sy, sz + 0.08f), new Vector3(sw * 0.7f, sh, 0.06f), new Vector2(4f, 4f), 0f);
                            }
                            else neon[ci].Box(new Vector3(sx, sy, sz), new Vector3(0.1f, sh, sw), new Vector2(4f, 4f), 0f);
                            float g = Mathf.Max(sh, sw) * 0.9f; Vector3 c = new Vector3(sx, sy, sz - 0.3f);
                            neonHalo[ci].Quad(c + new Vector3(-g, -g, 0f), c + new Vector3(g, -g, 0f), c + new Vector3(g, g, 0f), c + new Vector3(-g, g, 0f), Vector3.back,
                                              Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                            // The colour washing over the bricks round it.
                            float wx = face - side * 0.04f, wh = sh + 4f, wl = sw + 5f;
                            Vector3 w0 = new Vector3(wx, sy - wh * 0.5f, sz - wl * 0.5f), w1 = new Vector3(wx, sy - wh * 0.5f, sz + wl * 0.5f);
                            if (side < 0) { var tmp = w0; w0 = w1; w1 = tmp; }
                            neonWash[ci].Quad(w0, w1, w1 + Vector3.up * wh, w0 + Vector3.up * wh, Vector3.left * side, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                            // And its reflection, a long streak in the wet street toward the camera.
                            float rx = face - side * R(1.2f, 2.6f), rz = sz - 1f;
                            neonPuddle[ci].Quad(new Vector3(rx - 0.8f, 0.012f, rz - 7f), new Vector3(rx + 0.8f, 0.012f, rz - 7f), new Vector3(rx + 0.8f, 0.012f, rz + 1f), new Vector3(rx - 0.8f, 0.012f, rz + 1f), Vector3.up,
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

                // Steam rising from the manholes.
                foreach (var at in new[] { new Vector3(4.5f, 0f, 7f), new Vector3(-5f, 0f, 19f), new Vector3(3f, 0f, 36f), new Vector3(-2f, 0f, 60f) })
                {
                    metal.Cylinder(at + Vector3.down * 0.02f, 0.6f, 0.04f, 14, new Vector2(4f, 4f));
                    var ps = GorillaStage.Particles(transform, at + Vector3.up * 0.2f, GorillaStage.Soft(), false);
                    var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                    m.startSize = new ParticleSystem.MinMaxCurve(1f, 2f); m.startColor = new Color(0.6f, 0.58f, 0.68f, 0.18f); m.maxParticles = 60;
                    var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 12f; sh.radius = 0.3f; sh.rotation = new Vector3(-90f, 0f, 0f);
                    var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
                    var col = ps.colorOverLifetime; col.enabled = true;
                    var gr = new Gradient();
                    gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
                    col.color = gr;
                    var em = ps.emission; em.rateOverTime = 9f;
                    ps.Play();
                }

                var asphalt = GorillaBackdrop.FloorTexture(GorillaBackdrop.Ground.Asphalt).albedo;
                street.Make(transform, "Alley street", CityMat(asphalt, Solid("black", Color.black), new Color(0.3f, 0.29f, 0.34f), Color.black));
                var halo = new Material(Shader.Find("Legacy Shaders/Particles/Additive")) { mainTexture = GorillaStage.Soft() };
                halo.SetColor("_TintColor", new Color(1f, 0.75f, 0.45f, 0.3f));
                doorGlow.Make(transform, "Door lamp glow", halo);
                for (int i = 0; i < neon.Length; i++)
                {
                    neon[i].Make(transform, "Neon " + i, CityMat(Solid("black", Color.black), Solid("white", Color.white), Color.black, neonColors[i] * 1.6f));
                    var h = new Material(Shader.Find("Legacy Shaders/Particles/Additive")) { mainTexture = GorillaStage.Soft() };
                    h.SetColor("_TintColor", new Color(neonColors[i].r, neonColors[i].g, neonColors[i].b, 0.35f));
                    neonHalo[i].Make(transform, "Neon glow " + i, h);
                    var wash = new Material(h);
                    wash.SetColor("_TintColor", new Color(neonColors[i].r, neonColors[i].g, neonColors[i].b, 0.22f));
                    neonWash[i].Make(transform, "Neon on the wall " + i, wash);
                    var puddle = new Material(h);
                    puddle.SetColor("_TintColor", new Color(neonColors[i].r, neonColors[i].g, neonColors[i].b, 0.3f));
                    neonPuddle[i].Make(transform, "Neon in the puddles " + i, puddle);
                }
            }

            // ---- indoor arenas: a big steel hall with trusses, hanging work lights and their beams, then what makes each one:
            // the Fight Pit's fence and crowd, the Foundry's molten steel and crane, the Robot Factory's arms and purple strip lights.
            void Hall(Layout kind)
            {
                const float HX = 26f, Z0 = -40f, Z1 = 27f, H = 13f;
                bool pit = kind == Layout.Pit, foundry = kind == Layout.Foundry, factory = kind == Layout.Factory;
                Pack floor = new Pack(), glowLine = new Pack(), beams = new Pack(), halos = new Pack(), molten = new Pack(), pools = new Pack(), green = new Pack();
                foreach (var m in new[] { roofM, metalM, rustM }) m.SetColor("_Ambient", foundry ? new Color(0.42f, 0.34f, 0.28f) : factory ? new Color(0.32f, 0.33f, 0.42f) : new Color(0.38f, 0.36f, 0.34f));
                // Clutter along the walls so the hall feels used: crates, oil drums, pallets, pipes, a big roller door, an exit sign.
                // Kept in a band just behind the fight where the side-on camera actually sees it (the walls are off screen).
                float cz0 = pit ? 6.5f : foundry ? 12.5f : 8f, cz1 = pit ? 9.5f : foundry ? 15f : 11f;
                for (int side = -1; side <= 1; side += 2)
                    for (float ax = 8.5f; ax < 21f; ax += R(2.6f, 4f))
                    {
                        float x = side * ax, z = R(cz0, cz1);
                        if (rng.NextDouble() < 0.55)
                        {
                            float sz = R(1.2f, 1.9f);
                            rust.tint = new Color(0.75f, 0.58f, 0.4f);
                            rust.Box(new Vector3(x, sz * 0.5f, z), Vector3.one * sz, new Vector2(1f, 1f), 0f);
                            if (rng.NextDouble() < 0.5) rust.Box(new Vector3(x + R(-0.2f, 0.2f), sz + sz * 0.4f, z), Vector3.one * sz * 0.8f, new Vector2(1f, 1f), 0f);
                        }
                        else
                        {
                            metal.tint = new[] { new Color(0.25f, 0.4f, 0.7f), new Color(0.7f, 0.25f, 0.2f), new Color(0.3f, 0.5f, 0.3f) }[rng.Next(3)];
                            for (int b = 0; b < rng.Next(2, 4); b++) metal.Cylinder(new Vector3(x + R(-0.8f, 0.8f), 0f, z + R(-0.6f, 0.6f)), 0.35f, 1.05f, 10, new Vector2(1f, 1f));
                        }
                        rust.tint = Color.white; metal.tint = Color.white;
                    }
                for (int k = 0; k < 3; k++) metal.Beam(new Vector3(-HX + 0.5f, 3f + k * 0.7f, Z0), new Vector3(-HX + 0.5f, 3f + k * 0.7f, Z1), 0.25f + k * 0.08f);
                metal.Beam(new Vector3(-HX, 9f, Z1 - 0.6f), new Vector3(HX, 9f, Z1 - 0.6f), 0.5f);
                roofs.tint = new Color(0.4f, 0.42f, 0.45f);
                roofs.Box(new Vector3(-12f, 3.5f, Z1 - 0.1f), new Vector3(8f, 7f, 0.3f), new Vector2(4f, 4f), 0f);
                for (float y = 0.5f; y < 7f; y += 0.5f) metal.Box(new Vector3(-12f, y, Z1 - 0.3f), new Vector3(8f, 0.06f, 0.08f), new Vector2(4f, 4f), 0f);
                roofs.tint = Color.white;
                green.Box(new Vector3(12f, 4.2f, Z1 - 0.2f), new Vector3(1.4f, 0.6f, 0.12f), new Vector2(4f, 4f), 0f);
                roofs.Box(new Vector3(12f, 1.6f, Z1 - 0.1f), new Vector3(2f, 3.2f, 0.25f), new Vector2(4f, 4f), 0f);
                var wallTint = foundry ? new Color(0.55f, 0.45f, 0.38f) : factory ? new Color(0.42f, 0.44f, 0.5f) : new Color(0.5f, 0.47f, 0.44f);

                // The floor beyond the round 3D one, and the walls, ceiling and columns.
                floor.Quad(new Vector3(-HX, -0.03f, Z0), new Vector3(HX, -0.03f, Z0), new Vector3(HX, -0.03f, Z1), new Vector3(-HX, -0.03f, Z1), Vector3.up,
                           new Vector2(-HX, Z0) * 0.25f, new Vector2(HX, Z0) * 0.25f, new Vector2(HX, Z1) * 0.25f, new Vector2(-HX, Z1) * 0.25f);
                roofs.tint = wallTint;
                roofs.Box(new Vector3(0f, H * 0.5f, Z1 + 0.5f), new Vector3(HX * 2f + 2f, H + 4f, 1f), new Vector2(4f, 4f), 0f);
                roofs.Box(new Vector3(0f, H * 0.5f, Z0 - 0.5f), new Vector3(HX * 2f + 2f, H + 4f, 1f), new Vector2(4f, 4f), 0f);
                for (int side = -1; side <= 1; side += 2) roofs.Box(new Vector3(side * (HX + 0.5f), H * 0.5f, (Z0 + Z1) * 0.5f), new Vector3(1f, H + 4f, Z1 - Z0), new Vector2(4f, 4f), 0f);
                roofs.tint = wallTint * 0.5f;
                roofs.Quad(new Vector3(-HX, H + 2.5f, Z1), new Vector3(HX, H + 2.5f, Z1), new Vector3(HX, H + 2.5f, Z0), new Vector3(-HX, H + 2.5f, Z0), Vector3.down,
                           Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                roofs.tint = Color.white;
                // High windows along the back wall, the night sky blue through dirty glass.
                for (float x = -HX + 4f; x < HX - 3f; x += 6f)
                    glowLine.Box(new Vector3(x, H - 3f, Z1 - 0.05f), new Vector3(4.6f, 2.6f, 0.1f), new Vector2(4f, 4f), 0f);
                // Columns along the walls, and the trusses across.
                metal.tint = foundry ? new Color(0.55f, 0.42f, 0.2f) : new Color(0.45f, 0.45f, 0.5f);
                for (float z = Z0 + 4f; z < Z1; z += 8f)
                    for (int side = -1; side <= 1; side += 2) metal.Box(new Vector3(side * (HX - 0.6f), H * 0.5f, z), new Vector3(0.8f, H, 0.8f), new Vector2(4f, 4f), 0f);
                for (float x = -HX + 4f; x < HX; x += 8f) metal.Box(new Vector3(x, H * 0.5f, Z1 - 0.6f), new Vector3(0.8f, H, 0.8f), new Vector2(4f, 4f), 0f);
                metal.tint = Color.white;
                for (float z = Z0 + 4f; z < Z1; z += 7f)
                {
                    beams.Beam(new Vector3(-HX, H - 1f, z), new Vector3(HX, H - 1f, z), 0.4f);
                    beams.Beam(new Vector3(-HX, H - 0.6f, z), new Vector3(0f, H + 2.3f, z), 0.35f);
                    beams.Beam(new Vector3(HX, H - 0.6f, z), new Vector3(0f, H + 2.3f, z), 0.35f);
                    for (float x = -HX + 4f; x < HX - 1f; x += 4f)
                    {
                        float yTop = H - 0.6f + (2.9f) * (1f - Mathf.Abs(x) / HX);
                        float xn = x + 4f, yTopN = H - 0.6f + 2.9f * (1f - Mathf.Abs(xn) / HX);
                        beams.Beam(new Vector3(x, H - 1f, z), new Vector3(x, yTop, z), 0.15f);
                        if (xn < HX) beams.Beam(new Vector3(x, H - 1f, z), new Vector3(xn, yTopN, z), 0.12f);
                    }
                }
                // Hanging work lights with their beams through the dusty air.
                var beamC = foundry ? new Color(1f, 0.75f, 0.45f, 0.11f) : factory ? new Color(0.75f, 0.8f, 1f, 0.09f) : new Color(1f, 0.92f, 0.75f, 0.12f);
                for (float z = -4f; z < Z1 - 3f; z += 8f)
                    for (float x = -16f; x <= 16f; x += 16f)
                    {
                        float hang = H - R(3.5f, 5f);
                        if (Mathf.Abs(x) < 1f && z < 8f) continue; // none right over the fight's camera line
                        metal.Beam(new Vector3(x, H - 1f, z), new Vector3(x, hang + 0.6f, z), 0.04f);
                        metal.Cylinder(new Vector3(x, hang, z), 0.6f, 0.6f, 10, new Vector2(4f, 4f));
                        lamps.Box(new Vector3(x, hang - 0.02f, z), new Vector3(0.7f, 0.06f, 0.7f), new Vector2(4f, 4f), 0f);
                        halos.Quad(new Vector3(x - 1.6f, hang - 1.4f, z - 0.8f), new Vector3(x + 1.6f, hang - 1.4f, z - 0.8f), new Vector3(x + 1.6f, hang + 1.4f, z - 0.8f), new Vector3(x - 1.6f, hang + 1.4f, z - 0.8f), Vector3.back,
                                   Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                        glowCones.LightCone(new Vector3(x, hang, z), 4.5f, hang, beamC);
                        // The pool of light it throws on the floor.
                        pools.Quad(new Vector3(x - 5f, 0.015f, z - 5f), new Vector3(x + 5f, 0.015f, z - 5f), new Vector3(x + 5f, 0.015f, z + 5f), new Vector3(x - 5f, 0.015f, z + 5f), Vector3.up,
                                   Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    }

                if (pit)
                {
                    // A chain-link fence round the pit with the crowd packed in behind it.
                    float fz = 11f, fx = 22f;
                    void FenceRun(Vector3 a, Vector3 b)
                    {
                        float len = Vector3.Distance(a, b);
                        Vector3 nrm = Vector3.Cross(Vector3.up, b - a).normalized;
                        fence.Quad(a, b, b + Vector3.up * 3f, a + Vector3.up * 3f, nrm, Vector2.zero, new Vector2(len * 2f, 0f), new Vector2(len * 2f, 6f), new Vector2(0f, 6f));
                        for (float k = 0f; k <= len; k += 3f) metal.Box(Vector3.Lerp(a, b, k / len) + Vector3.up * 1.55f, new Vector3(0.1f, 3.1f, 0.1f), new Vector2(4f, 4f), 0f);
                        metal.Beam(a + Vector3.up * 3f, b + Vector3.up * 3f, 0.07f);
                    }
                    FenceRun(new Vector3(-fx, 0f, fz), new Vector3(fx, 0f, fz));
                    FenceRun(new Vector3(-fx, 0f, -14f), new Vector3(-fx, 0f, fz));
                    FenceRun(new Vector3(fx, 0f, fz), new Vector3(fx, 0f, -14f));
                    for (int row = 0; row < 4; row++)
                    {
                        float z = fz + 1.2f + row * 1.3f, y = row * 0.35f, hgt = 2f;
                        float u0 = R(0f, 10f);
                        crowd.Quad(new Vector3(-fx - 4f, y, z), new Vector3(fx + 4f, y, z), new Vector3(fx + 4f, y + hgt, z), new Vector3(-fx - 4f, y + hgt, z), Vector3.back,
                                   new Vector2(u0, 0f), new Vector2(u0 + (fx * 2f + 8f) / 6f, 0f), new Vector2(u0 + (fx * 2f + 8f) / 6f, 1f), new Vector2(u0, 1f));
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float x = side * (fx + 1.2f + row * 1.3f);
                            Vector3 a = new Vector3(x, y, -14f), b = new Vector3(x, y, fz + 1f);
                            if (side > 0) { var tmp = a; a = b; b = tmp; }
                            crowd.Quad(a, b, b + Vector3.up * hgt, a + Vector3.up * hgt, Vector3.left * side, new Vector2(u0, 0f), new Vector2(u0 + 25f / 6f, 0f), new Vector2(u0 + 25f / 6f, 1f), new Vector2(u0, 1f));
                        }
                    }
                }
                if (foundry)
                {
                    // The furnace at the back with its glowing mouth, the ladle pouring a stream of molten steel into a mould.
                    roofs.tint = new Color(0.35f, 0.3f, 0.28f);
                    roofs.Box(new Vector3(15f, 5f, 22f), new Vector3(12f, 10f, 8f), new Vector2(4f, 4f), 0f);
                    roofs.Box(new Vector3(15f, 11.5f, 22f), new Vector3(4f, 3f, 4f), new Vector2(4f, 4f), 0f);
                    roofs.tint = Color.white;
                    // The furnace mouth: a heavy dark frame with the fire set back inside it, hottest at the bottom, and its glow spilling out.
                    metal.tint = new Color(0.22f, 0.2f, 0.2f);
                    metal.Box(new Vector3(15f, 4.75f, 17.7f), new Vector3(5.4f, 0.7f, 0.7f), new Vector2(4f, 4f), 0f);
                    metal.Box(new Vector3(15f, 1.05f, 17.7f), new Vector3(5.4f, 0.5f, 0.7f), new Vector2(4f, 4f), 0f);
                    for (int side = -1; side <= 1; side += 2) metal.Box(new Vector3(15f + side * 2.4f, 2.9f, 17.7f), new Vector3(0.6f, 4.4f, 0.7f), new Vector2(4f, 4f), 0f);
                    for (float x = 13.4f; x < 17f; x += 0.8f) metal.Box(new Vector3(x, 2.9f, 17.4f), new Vector3(0.12f, 3.2f, 0.12f), new Vector2(4f, 4f), 0f); // grate bars
                    metal.tint = Color.white;
                    molten.tint = new Color(1f, 1f, 1f, 0.55f);
                    molten.Box(new Vector3(15f, 3.1f, 17.98f), new Vector3(4.2f, 3f, 0.05f), new Vector2(4f, 4f), 0f);
                    molten.tint = new Color(1f, 1f, 1f, 1f);
                    molten.Box(new Vector3(15f, 1.9f, 17.93f), new Vector3(4.2f, 0.6f, 0.05f), new Vector2(4f, 4f), 0f);
                    halos.Quad(new Vector3(11f, 0.2f, 17f), new Vector3(19f, 0.2f, 17f), new Vector3(19f, 6f, 17f), new Vector3(11f, 6f, 17f), Vector3.back,
                               Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    for (int k = 0; k < 2; k++)
                        pools.Quad(new Vector3(9f, 0.02f, 10f), new Vector3(21f, 0.02f, 10f), new Vector3(21f, 0.02f, 19f), new Vector3(9f, 0.02f, 19f), Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    // Overhead crane: rails along the side walls and a bridge across, with the ladle hanging off it.
                    metal.tint = new Color(0.75f, 0.6f, 0.15f);
                    for (int side = -1; side <= 1; side += 2) metal.Box(new Vector3(side * (HX - 1.5f), 11f, 0f), new Vector3(0.6f, 0.8f, Z1 - Z0 - 4f), new Vector2(4f, 4f), 0f);
                    metal.Box(new Vector3(0f, 10.6f, 16f), new Vector3(HX * 2f - 3f, 1f, 1.4f), new Vector2(4f, 4f), 0f);
                    metal.tint = Color.white;
                    // The ladle off to the left, well clear of the fighters, pouring into a mould.
                    metal.Beam(new Vector3(-14.7f, 10.2f, 16f), new Vector3(-14.7f, 7.2f, 16f), 0.08f);
                    metal.Beam(new Vector3(-13.3f, 10.2f, 16f), new Vector3(-13.3f, 7.2f, 16f), 0.08f);
                    rust.Cylinder(new Vector3(-14f, 4.6f, 16f), 1.6f, 2.6f, 14, new Vector2(4f, 4f));
                    molten.Beam(new Vector3(-12.5f, 6.2f, 16f), new Vector3(-11.9f, 0.9f, 16f), 0.35f);
                    molten.Box(new Vector3(-11.9f, 0.45f, 16f), new Vector3(2.4f, 0.12f, 2.4f), new Vector2(4f, 4f), 0f);
                    roofs.Box(new Vector3(-11.9f, 0.2f, 16f), new Vector3(2.8f, 0.4f, 2.8f), new Vector2(4f, 4f), 0f);
                    pools.Quad(new Vector3(-17f, 0.02f, 11f), new Vector3(-7f, 0.02f, 11f), new Vector3(-7f, 0.02f, 21f), new Vector3(-17f, 0.02f, 21f), Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    // Yellow safety rails on the walkways.
                    metal.tint = new Color(0.85f, 0.7f, 0.1f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        metal.Beam(new Vector3(side * 9f, 1.1f, 11f), new Vector3(side * 24f, 1.1f, 11f), 0.07f);
                        metal.Beam(new Vector3(side * 9f, 0.6f, 11f), new Vector3(side * 24f, 0.6f, 11f), 0.05f);
                        for (float x = 9f; x <= 24f; x += 2f) metal.Box(new Vector3(side * x, 0.55f, 11f), new Vector3(0.07f, 1.1f, 0.07f), new Vector2(4f, 4f), 0f);
                    }
                    metal.tint = Color.white;
                }
                if (factory)
                {
                    // The assembly line along the back with robot arms bent over it, a walkway above with purple strip lights.
                    roofs.tint = new Color(0.3f, 0.3f, 0.34f);
                    roofs.Box(new Vector3(0f, 0.6f, 15f), new Vector3(40f, 1.2f, 3f), new Vector2(4f, 4f), 0f);
                    roofs.Box(new Vector3(0f, 6f, Z1 - 2.5f), new Vector3(HX * 2f, 0.3f, 4f), new Vector2(4f, 4f), 0f);
                    roofs.tint = Color.white;
                    for (float x = -18f; x <= 18f; x += 7.2f)
                    {
                        Vector3 b0 = new Vector3(x, 1.2f, 18.5f), shoulder = b0 + new Vector3(R(-0.6f, 0.6f), 5f, 0.4f), elbow = shoulder + new Vector3(R(-1.2f, 1.2f), 0.8f, -3f), hand = elbow + new Vector3(0f, -3f, -0.6f);
                        metal.tint = new Color(0.85f, 0.6f, 0.15f);
                        metal.Cylinder(b0, 0.8f, 0.8f, 10, new Vector2(4f, 4f));
                        metal.Beam(b0 + Vector3.up * 0.8f, shoulder, 0.55f);
                        metal.Beam(shoulder, elbow, 0.45f);
                        metal.Beam(elbow, hand, 0.35f);
                        beacons.Box(shoulder, Vector3.one * 0.35f, new Vector2(4f, 4f), 0f);
                        metal.tint = Color.white;
                        metal.Box(new Vector3(x + 2.5f, 1.6f, 15f), new Vector3(2.4f, 0.8f, 1.4f), new Vector2(4f, 4f), 0f); // a robot body on the line
                        purple.Box(new Vector3(x, 0.02f, 13f), new Vector3(0.12f, 0.03f, 0.12f), new Vector2(4f, 4f), 0f);
                        pools.Quad(new Vector3(x - 2.5f, 0.02f, 13f), new Vector3(x + 2.5f, 0.02f, 13f), new Vector3(x + 2.5f, 0.02f, 18f), new Vector3(x - 2.5f, 0.02f, 18f), Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    }
                    for (float x = -HX + 3f; x < HX - 2f; x += 6f)
                    {
                        glowLine.Box(new Vector3(x, 6.4f, Z1 - 4.4f), new Vector3(4f, 0.12f, 0.12f), new Vector2(4f, 4f), 0f);
                        purple.Box(new Vector3(x, 8.6f, Z1 - 1.2f), new Vector3(4.2f, 0.15f, 0.15f), new Vector2(4f, 4f), 0f);
                        purple.Box(new Vector3(x, 3.2f, Z1 - 1.2f), new Vector3(4.2f, 0.15f, 0.15f), new Vector2(4f, 4f), 0f);
                    }
                    for (float z = -10f; z < Z1; z += 8f)
                        for (int side = -1; side <= 1; side += 2)
                        {
                            purple.Box(new Vector3(side * (HX - 1.2f), 7f, z), new Vector3(0.15f, 0.15f, 4.2f), new Vector2(4f, 4f), 0f);
                            beacons.Box(new Vector3(side * (HX - 1.1f), 4f, z + 4f), Vector3.one * 0.3f, new Vector2(4f, 4f), 0f);
                        }
                    for (float x = -12f; x <= 12f; x += 6f) beacons.Box(new Vector3(x, 0.03f, 13f), new Vector3(2.4f, 0.04f, 0.25f), new Vector2(4f, 4f), 0f); // red floor strips
                }

                var concrete = GorillaBackdrop.FloorTexture(GorillaBackdrop.Ground.Concrete).albedo;
                floor.Make(transform, "Hall floor", CityMat(concrete, Solid("black", Color.black), foundry ? new Color(0.3f, 0.27f, 0.24f) : new Color(0.24f, 0.24f, 0.26f), Color.black));
                glowLine.Make(transform, "High windows", CityMat(Solid("black", Color.black), Solid("white", Color.white), Color.black, factory ? new Color(0.7f, 0.75f, 1f) : new Color(0.25f, 0.32f, 0.45f)));
                beams.Make(transform, "Trusses", metalM);
                var halo = new Material(Shader.Find("Legacy Shaders/Particles/Additive")) { mainTexture = GorillaStage.Soft() };
                halo.SetColor("_TintColor", new Color(beamC.r, beamC.g, beamC.b, 0.5f));
                halos.Make(transform, "Lamp glow", halo);
                var pool = new Material(Shader.Find("Legacy Shaders/Particles/Additive")) { mainTexture = GorillaStage.Soft() };
                pool.SetColor("_TintColor", new Color(beamC.r, beamC.g, beamC.b, 0.12f));
                pools.Make(transform, "Light on the floor", pool);
                green.Make(transform, "Exit sign", CityMat(Solid("black", Color.black), Solid("white", Color.white), Color.black, new Color(0.2f, 1f, 0.4f) * 1.4f));
                molten.Make(transform, "Molten steel", CityMat(Solid("black", Color.black), Solid("white", Color.white), Color.black, new Color(1f, 0.55f, 0.12f) * 2f));
            }

            // ---- the Harbor: a wet stone dock on a stormy sea, a breakwater on the left with waves bursting over it,
            // a lighthouse sweeping its beam, container cranes and a ship riding it out further off.
            void Harbor()
            {
                Pack dock = new Pack(), rocks = new Pack(), white = new Pack(), red = new Pack(), sea = new Pack();
                const float edge = 14f;
                // The dock: concrete beyond the round 3D floor, its stone face down to the water, bollards and old tyres.
                dock.Quad(new Vector3(-60f, -0.03f, -40f), new Vector3(60f, -0.03f, -40f), new Vector3(60f, -0.03f, edge), new Vector3(-60f, -0.03f, edge), Vector3.up,
                          new Vector2(-60f, -40f) * 0.25f, new Vector2(60f, -40f) * 0.25f, new Vector2(60f, edge) * 0.25f, new Vector2(-60f, edge) * 0.25f);
                roofs.tint = new Color(0.55f, 0.55f, 0.58f);
                roofs.Box(new Vector3(0f, -3f, edge - 1f), new Vector3(120f, 6f, 2f), new Vector2(4f, 4f), 0f, null, false);
                roofs.tint = Color.white;
                for (float x = -26f; x <= 26f; x += 9f)
                {
                    rust.Cylinder(new Vector3(x, 0f, edge - 1f), 0.35f, 0.7f, 12, new Vector2(1f, 1f));
                    rust.Cylinder(new Vector3(x, 0.7f, edge - 1f), 0.5f, 0.15f, 12, new Vector2(1f, 1f));
                    metal.Cylinder(new Vector3(x - 0.2f, -1.6f, edge + 0.05f), 0.55f, 0.35f, 12, new Vector2(1f, 1f)); // a tyre hung on the wall
                }
                // The breakwater on the left: a stone wall running out to sea with a heap of rocks along its foot.
                // Kept low and pale so it reads as stone against the sea, not a black wall at the edge of the picture.
                roofs.tint = new Color(0.72f, 0.72f, 0.74f);
                roofs.Box(new Vector3(-31f, -0.6f, 56f), new Vector3(10f, 4.4f, 70f), new Vector2(4f, 4f), 0f);
                roofs.tint = Color.white;
                for (float z = 26f; z < 90f; z += 16f)
                {
                    metal.Beam(new Vector3(-27f, 1.6f, z), new Vector3(-27f, 6f, z), 0.12f);
                    lamps.Box(new Vector3(-27f, 6.1f, z), new Vector3(0.5f, 0.3f, 0.5f), new Vector2(4f, 4f), 0f);
                }
                for (int i = 0; i < 60; i++)
                {
                    float z = R(22f, 90f), x = -25.5f + R(-1f, 3f), size = R(1.2f, 2.6f);
                    Vector3 c = new Vector3(x, R(-2.5f, 0.6f), z);
                    Vector3 axis = new Vector3(R(-1f, 1f), R(-0.6f, 0.6f), R(-1f, 1f)).normalized * size * 0.5f;
                    rocks.Beam(c - axis, c + axis, size * R(0.8f, 1.2f));
                }
                // The sea: a grid, finer close in, out to the horizon.
                const int nx = 72, nz = 64;
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        float z0 = edge + 900f * Mathf.Pow((float)j / nz, 2.2f), z1 = edge + 900f * Mathf.Pow((float)(j + 1) / nz, 2.2f);
                        float x0 = -900f + 1800f * i / nx, x1 = -900f + 1800f * (i + 1) / nx;
                        sea.Quad(new Vector3(x0, -1.6f, z0), new Vector3(x1, -1.6f, z0), new Vector3(x1, -1.6f, z1), new Vector3(x0, -1.6f, z1), Vector3.up,
                                 Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    }
                // Lighthouse on its own jetty out to the right, banded red and white, its light turning.
                Vector3 lh = new Vector3(70f, 0f, 190f);
                roofs.Box(lh + new Vector3(-20f, -1f, 0f), new Vector3(50f, 4f, 8f), new Vector2(4f, 4f), 0f);
                for (int k = 0; k < 6; k++)
                {
                    float r = Mathf.Lerp(3.4f, 2.3f, k / 6f);
                    (k % 2 == 0 ? white : red).Cylinder(lh + Vector3.up * (1f + k * 4f), r, 4f, 16, new Vector2(4f, 4f));
                }
                metal.Cylinder(lh + Vector3.up * 25f, 2.8f, 0.4f, 16, new Vector2(4f, 4f));
                lamps.Cylinder(lh + Vector3.up * 25.4f, 1.6f, 2.4f, 12, new Vector2(4f, 4f));
                red.Cone(lh + Vector3.up * 27.8f, 2f, 2f, 12);
                var beamGo = new GameObject("Lighthouse beam").transform;
                beamGo.SetParent(transform, false);
                beamGo.localPosition = lh + Vector3.up * 26.6f;
                Pack beam = new Pack();
                for (int sideB = -1; sideB <= 1; sideB += 2)
                {
                    // Two long fans of light, crossed, so it reads from any angle as it turns.
                    beam.col.Clear();
                    Vector3 o = Vector3.zero, far = new Vector3(sideB * 160f, -6f, 0f);
                    int k0 = beam.v.Count;
                    beam.v.Add(o); beam.v.Add(far + Vector3.forward * 14f); beam.v.Add(far - Vector3.forward * 14f);
                    beam.v.Add(o); beam.v.Add(far + Vector3.up * 12f); beam.v.Add(far - Vector3.up * 12f);
                    for (int q = 0; q < 6; q++) { beam.n.Add(Vector3.up); beam.uv.Add(new Vector2(0.5f, 0.5f)); }
                    beam.t.Add(k0); beam.t.Add(k0 + 1); beam.t.Add(k0 + 2); beam.t.Add(k0 + 3); beam.t.Add(k0 + 4); beam.t.Add(k0 + 5);
                }
                beam.col.Clear();
                for (int q = 0; q < beam.v.Count; q++) beam.col.Add(q % 3 == 0 ? new Color(1f, 0.95f, 0.8f, 1f) : Color.clear);
                var beamMat = new Material(Shader.Find("Legacy Shaders/Particles/Additive")) { mainTexture = GorillaStage.Soft() };
                beamMat.SetColor("_TintColor", new Color(0.5f, 0.48f, 0.4f, 0.5f));
                beam.Make(beamGo, "Beam", beamMat);
                lighthouseBeam = beamGo;
                // Container cranes and stacks across the bay on the left, a ship out on the right.
                foreach (float cx in new[] { -190f, -140f, -95f })
                {
                    Vector3 b = new Vector3(cx, 0f, 260f);
                    red.tint = Color.white;
                    for (int a = -1; a <= 1; a += 2) for (int c2 = -1; c2 <= 1; c2 += 2) red.Box(b + new Vector3(a * 8f, 17f, c2 * 6f), new Vector3(1.4f, 34f, 1.4f), new Vector2(4f, 4f), 0f);
                    red.Box(b + new Vector3(0f, 34f, 0f), new Vector3(18f, 2f, 14f), new Vector2(4f, 4f), 0f);
                    red.Box(b + new Vector3(0f, 36f, -28f), new Vector3(3f, 2f, 70f), new Vector2(4f, 4f), 0f); // the boom out over the water
                    metal.Beam(b + new Vector3(0f, 44f, 0f), b + new Vector3(0f, 37f, -60f), 0.4f);
                    metal.Box(b + new Vector3(0f, 40f, 0f), new Vector3(2f, 8f, 2f), new Vector2(4f, 4f), 0f);
                    beacons.Box(b + new Vector3(0f, 44.6f, 0f), Vector3.one * 1.4f, new Vector2(4f, 4f), 0f);
                }
                for (int i = 0; i < 40; i++)
                {
                    var tint = new[] { new Color(0.6f, 0.2f, 0.15f), new Color(0.2f, 0.35f, 0.55f), new Color(0.3f, 0.45f, 0.3f), new Color(0.7f, 0.55f, 0.2f) }[i % 4];
                    rust.tint = tint * 1.6f;
                    rust.Box(new Vector3(R(-230f, -70f), 1.3f + 2.6f * rng.Next(0, 3), R(275f, 300f)), new Vector3(12f, 2.6f, 2.5f), new Vector2(4f, 4f), 0f);
                }
                rust.tint = Color.white;
                Vector3 ship = new Vector3(150f, 0f, 330f);
                rust.tint = new Color(0.55f, 0.3f, 0.22f);
                rust.Box(ship + new Vector3(0f, 2f, 0f), new Vector3(90f, 10f, 14f), new Vector2(4f, 4f), 0f);
                rust.tint = Color.white;
                white.Box(ship + new Vector3(32f, 12f, 0f), new Vector3(14f, 10f, 12f), new Vector2(4f, 4f), 0f);
                metal.Box(ship + new Vector3(30f, 20f, 0f), new Vector3(2f, 6f, 2f), new Vector2(4f, 4f), 0f);
                lamps.Box(ship + new Vector3(25f, 12f, -6.1f), new Vector3(6f, 0.8f, 0.1f), new Vector2(4f, 4f), 0f);
                beacons.Box(ship + new Vector3(30f, 23.4f, 0f), Vector3.one, new Vector2(4f, 4f), 0f);

                // Waves bursting over the breakwater and against the dock wall, every few seconds.
                foreach (var (at, size) in new[] { (new Vector3(-25f, 1f, 30f), 1.4f), (new Vector3(-25f, 1f, 60f), 1.6f), (new Vector3(-12f, -1f, edge + 0.5f), 0.9f), (new Vector3(14f, -1f, edge + 0.5f), 0.9f) })
                {
                    var ps = GorillaStage.Particles(transform, at, GorillaStage.Soft(), false);
                    var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f); m.startSpeed = new ParticleSystem.MinMaxCurve(5f * size, 11f * size);
                    m.startSize = new ParticleSystem.MinMaxCurve(1.5f * size, 3.5f * size); m.startColor = new Color(0.85f, 0.9f, 0.95f, 0.55f); m.gravityModifier = 0.9f; m.maxParticles = 300;
                    var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 28f; sh.radius = 3f * size; sh.rotation = new Vector3(-90f, 0f, 0f);
                    var col = ps.colorOverLifetime; col.enabled = true;
                    var gr = new Gradient();
                    gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
                    col.color = gr;
                    var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 2f));
                    var em = ps.emission; em.rateOverTime = 0f;
                    em.SetBursts(new[] { new ParticleSystem.Burst(R(0f, 2f), (short)60, (short)90, 999, R(3.2f, 4.8f)) });
                    ps.Play();
                }

                var concrete = GorillaBackdrop.FloorTexture(GorillaBackdrop.Ground.Concrete).albedo;
                dock.Make(transform, "Dock", CityMat(concrete, Solid("black", Color.black), new Color(0.36f, 0.37f, 0.4f), Color.black));
                rocks.Make(transform, "Breakwater rocks", CityMat(GorillaBackdrop.FloorTexture(GorillaBackdrop.Ground.Rock).albedo, Solid("black", Color.black), new Color(0.4f, 0.4f, 0.42f), Color.black));
                white.Make(transform, "Painted white", CityMat(Solid("white", Color.white), Solid("black", Color.black), new Color(0.85f, 0.85f, 0.85f), Color.black));
                red.Make(transform, "Painted red", CityMat(Solid("white", Color.white), Solid("black", Color.black), new Color(0.7f, 0.16f, 0.12f), Color.black));
                var seaMat = new Material(Resources.Load<Shader>("Stages/StageSea"));
                sea.Make(transform, "Sea", seaMat);
                foreach (var m in new[] { roofM, metalM, rustM }) m.SetColor("_Ambient", new Color(0.36f, 0.4f, 0.46f));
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
            else if (layout == Layout.Alley) Alley();
            else if (layout == Layout.Harbor) Harbor();
            else Hall(layout);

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
            if (glowCones.v.Count > 0)
            {
                var cone = new Material(Shader.Find("Legacy Shaders/Particles/Additive")) { mainTexture = GorillaStage.Soft() };
                cone.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
                glowCones.Make(transform, "Light beams", cone);
            }
            if (fence.v.Count > 0) fence.Make(transform, "Chain-link fence", new Material(Shader.Find("Sprites/Default")) { mainTexture = ChainLink(), color = new Color(0.55f, 0.56f, 0.58f) });
            if (crowd.v.Count > 0) crowd.Make(transform, "Crowd", new Material(Shader.Find("Sprites/Default")) { mainTexture = Crowd(), color = new Color(0.5f, 0.48f, 0.46f) });
            if (purple.v.Count > 0) purple.Make(transform, "Strip lights", CityMat(Solid("black", Color.black), Solid("white", Color.white), Color.black, new Color(0.75f, 0.4f, 1f) * 1.8f));

            if (highway != null) Traffic(highway, hwTop);
            Sky(fog);
            if (layout == Layout.Harbor)
            {
                // A storm: no moon or stars, low grey clouds, a pale band where the light breaks through.
                skyMat.SetFloat("_Moon", 0f);
                skyMat.SetFloat("_Clouds", 1f);
                skyMat.SetColor("_Zenith", new Color(0.12f, 0.15f, 0.19f));
                skyMat.SetColor("_Horizon", new Color(0.42f, 0.48f, 0.53f));
                skyMat.SetColor("_CloudColor", new Color(0.3f, 0.34f, 0.38f));
            }
            else if (layout != Layout.Rooftop && layout != Layout.Alley) skyMat.SetFloat("_Moon", 0f);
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
            var m = skyMat = new Material(Resources.Load<Shader>("Stages/StageSky"));
            m.SetColor("_Horizon", new Color(0.32f, 0.21f, 0.2f)); // city light glowing on the haze
            m.SetColor("_Below", fog);
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            sky = s.transform;
        }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            var cam = Camera.main;
            if (cam == null) return;
            Follow(cam);
            if (lighthouseBeam != null) lighthouseBeam.localRotation = Quaternion.Euler(0f, GorillaClock.time * 40f, 0f);
            if (beacon != null)
            {
                float blink = Mathf.Repeat(GorillaClock.time, 1.8f) < 0.3f ? 1.6f : 0.12f;
                beacon.SetColor("_Glow", new Color(1f, 0.1f, 0.08f) * blink);
            }
        }

        /// Keeps the sky round the camera and the far towers inside its view distance.
        public void Follow(Camera cam)
        {
            if (sky != null) sky.position = cam.transform.position;
            if (cam != lastCam) { RestoreFar(); lastCam = cam; lastFar = cam.farClipPlane; }
            if (cam.farClipPlane < 1100f) cam.farClipPlane = 1100f;
            if (FilmLook && !NoGrade && post == null)
            {
                post = cam.GetComponent<Bubba.Intro.IntroPost>();
                if (post == null) { post = cam.gameObject.AddComponent<Bubba.Intro.IntroPost>(); addedPost = true; }
                Grade(post, builtLayout);
            }
        }

        private static void Grade(Bubba.Intro.IntroPost p, Layout l)
        {
            p.motion = 0f; p.dof = 0f; p.chroma = 0f; p.grain = 0.012f;
            p.bloomThreshold = 0.85f; p.bloomKnee = 0.5f; p.bloomIntensity = 0.55f;
            p.exposure = 1.05f; p.contrast = 1.07f; p.saturation = 1.06f; p.vignette = 0.24f;
            bool warm = l == Layout.Castle || l == Layout.Temple || l == Layout.Foundry || l == Layout.Fire || l == Layout.Cliff || l == Layout.Dino || l == Layout.Boxing;
            p.shadowTint = warm ? new Color(0.45f, 0.45f, 0.6f, 0.25f) : new Color(0.36f, 0.5f, 0.72f, 0.3f);
            p.highlightTint = warm ? new Color(0.7f, 0.55f, 0.38f, 0.3f) : new Color(0.62f, 0.5f, 0.4f, 0.22f);
            if (l == Layout.Castle || l == Layout.Temple) { p.bloomThreshold = 0.92f; p.bloomIntensity = 0.4f; }
        }

        private void RestoreFar()
        {
            if (lastCam != null) lastCam.farClipPlane = lastFar;
        }

        private void OnDestroy()
        {
            RestoreFar();
            if (addedPost && post != null) Destroy(post);
        }
    }
}
