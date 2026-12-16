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
            public readonly List<int> t = new List<int>();

            public void Quad(Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Vector3 normal, Vector2 ubl, Vector2 ubr, Vector2 utr, Vector2 utl)
            {
                int i = v.Count;
                v.Add(bl); v.Add(br); v.Add(tr); v.Add(tl);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(ubl); uv.Add(ubr); uv.Add(utr); uv.Add(utl);
                t.Add(i); t.Add(i + 3); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 1);
            }

            /// The four walls of a box (and its top, into <paramref name="roof"/> if given, else into this pack).
            /// Wall UVs are in metres / tile, with v from the world height so window rows line up.
            public void Box(Vector3 center, Vector3 size, Vector2 tile, float uOffset, Pack roof = null, bool top = true)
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
                    float u0 = along / tile.x, u1 = (along + hw * 2f) / tile.x, v0 = y0 / tile.y, v1 = y1 / tile.y;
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
                        for (int j = 0; j < 3; j++) { n.Add(Vector3.up); uv.Add(Vector2.zero); }
                        t.Add(k); t.Add(k + 1); t.Add(k + 2);
                    }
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
                    for (int j = 0; j < 3; j++) n.Add(nrm);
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
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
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

        private const int Cells = 8, Px = 256;

        /// A facade tile of 8 x 8 windows: the wall colour (albedo) and the lit windows (glow), from the same random draw.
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
            const int W = 256;
            var px = new Color32[W * W];
            Color[][] sets =
            {
                new[] { new Color(1f, 0.25f, 0.7f), new Color(0.3f, 0.6f, 1f), new Color(1f, 0.85f, 0.4f) },
                new[] { new Color(0.2f, 0.9f, 0.9f), new Color(0.6f, 0.3f, 1f), new Color(1f, 0.5f, 0.3f) },
                new[] { new Color(1f, 0.55f, 0.15f), new Color(1f, 0.2f, 0.35f), new Color(0.9f, 0.9f, 1f) },
                new[] { new Color(0.4f, 1f, 0.5f), new Color(0.2f, 0.5f, 1f), new Color(1f, 0.3f, 0.8f) },
            };
            for (int y = 0; y < W; y++)
                for (int x = 0; x < W; x++)
                {
                    int q = (x * 2 / W) + (y * 2 / W) * 2;
                    float u = (x % (W / 2)) / (W / 2f), v = (y % (W / 2)) / (W / 2f);
                    var s = sets[q];
                    float w1 = 0.5f + 0.5f * Mathf.Sin(u * 7f + Mathf.Sin(v * 5f + q) * 2.2f + q * 1.7f);
                    float w2 = 0.5f + 0.5f * Mathf.Sin(v * 9f - u * 4f + q * 2.3f);
                    Color c = Color.Lerp(Color.Lerp(s[0], s[1], w1), s[2], w2 * w2 * 0.8f);
                    bool border = u < 0.03f || u > 0.97f || v < 0.05f || v > 0.95f;
                    px[y * W + x] = (Color32)(border ? c * 0.2f : c);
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

        public static GorillaCity Build(Transform parent, Color fog)
        {
            var city = new GameObject("City").AddComponent<GorillaCity>();
            city.transform.SetParent(parent, false);
            city.Make(fog);
            return city;
        }

        private void Make(Color fog)
        {
            var rng = new System.Random(20261216);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // Three kinds of building, each its own window pattern.
            var glassF = new Facade { key = "glass", frame = new Color(0.16f, 0.2f, 0.26f), glass = new Color(0.1f, 0.13f, 0.2f), warm = new Color(1f, 0.85f, 0.6f), cool = new Color(0.75f, 0.88f, 1f), insetX = 0.06f, insetY = 0.14f, lit = 0.42f, coolShare = 0.7f, darkFloors = 0.15f, cell = new Vector2(3f, 3.8f) };
            var officeF = new Facade { key = "office", frame = new Color(0.42f, 0.4f, 0.38f), glass = new Color(0.12f, 0.12f, 0.14f), warm = new Color(1f, 0.82f, 0.52f), cool = new Color(0.85f, 0.92f, 1f), insetX = 0.2f, insetY = 0.22f, lit = 0.38f, coolShare = 0.35f, darkFloors = 0.12f, cell = new Vector2(3.2f, 3.6f) };
            var brickF = new Facade { key = "brick", frame = new Color(0.42f, 0.24f, 0.18f), glass = new Color(0.1f, 0.09f, 0.09f), warm = new Color(1f, 0.72f, 0.38f), cool = new Color(0.7f, 0.85f, 1f), insetX = 0.28f, insetY = 0.2f, lit = 0.32f, coolShare = 0.2f, darkFloors = 0.05f, cell = new Vector2(3.4f, 3.2f) };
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
            var boardM = CityMat(Solid("black", Color.black), Billboards(), Color.black, Color.white * 1.15f);
            var groundM = CityMat(Solid("ground", new Color(0.3f, 0.3f, 0.32f)), Solid("black", Color.black), Color.white, Color.black);

            // Near things (inside about 40 m) and far things go in separate packs, so the far meshes' bounds stay small enough to be skipped when the camera turns away.
            Pack glass = new Pack(), office = new Pack(), brick = new Pack(), roofs = new Pack(), metal = new Pack(), rust = new Pack(), lamps = new Pack(), beacons = new Pack(), boards = new Pack(), ground = new Pack();
            Pack nearOffice = new Pack(), nearBrick = new Pack(), nearRoofs = new Pack();

            void Building(Pack p, Facade f, Pack roof, float x, float z, float w, float d, float top, float bottom = -60f)
            {
                p.Box(new Vector3(x, (top + bottom) * 0.5f, z), new Vector3(w, top - bottom, d), Tile(f), R(0f, 40f), roof);
                // A little parapet lip and a box or two on the roof, so the tops aren't flat slabs.
                if (top - bottom > 8f)
                {
                    roof.Box(new Vector3(x, top + 0.4f, z - d * 0.5f + 0.2f), new Vector3(w, 0.8f, 0.4f), new Vector2(4f, 4f), 0f);
                    if (rng.NextDouble() < 0.6) roof.Box(new Vector3(x + R(-w, w) * 0.25f, top + 1.2f, z + R(-d, d) * 0.25f), new Vector3(R(2f, 4f), 2.4f, R(2f, 4f)), new Vector2(4f, 4f), 0f);
                }
            }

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

            // ---- the roof you fight on: the building under it and a concrete parapet along the front and sides.
            nearOffice.Box(new Vector3(0f, -30.15f, (RoofFront + RoofBack) * 0.5f), new Vector3(RoofHalf * 2f, 60f, RoofFront - RoofBack), Tile(officeF), 0f, null, false);
            nearRoofs.Box(new Vector3(0f, 0.55f, RoofFront + 0.2f), new Vector3(RoofHalf * 2f + 0.8f, 1.1f, 0.4f), new Vector2(4f, 4f), 0f);
            nearRoofs.Box(new Vector3(0f, 1.16f, RoofFront + 0.2f), new Vector3(RoofHalf * 2f + 1f, 0.12f, 0.6f), new Vector2(4f, 4f), 0f); // coping
            nearRoofs.Box(new Vector3(-RoofHalf - 0.2f, 0.55f, (RoofFront + RoofBack) * 0.5f), new Vector3(0.4f, 1.1f, RoofFront - RoofBack), new Vector2(4f, 4f), 0f);
            nearRoofs.Box(new Vector3(RoofHalf + 0.2f, 0.55f, (RoofFront + RoofBack) * 0.5f), new Vector3(0.4f, 1.1f, RoofFront - RoofBack), new Vector2(4f, 4f), 0f);
            // A safety rail on the parapet and a roof-access ladder hoop, like the picture.
            for (float x = -RoofHalf; x <= RoofHalf; x += 3f) metal.Box(new Vector3(x, 1.75f, RoofFront + 0.2f), new Vector3(0.07f, 1.1f, 0.07f), new Vector2(4f, 4f), 0f);
            metal.Box(new Vector3(0f, 2.3f, RoofFront + 0.2f), new Vector3(RoofHalf * 2f, 0.07f, 0.07f), new Vector2(4f, 4f), 0f);
            metal.Box(new Vector3(0f, 1.75f, RoofFront + 0.2f), new Vector3(RoofHalf * 2f, 0.05f, 0.05f), new Vector2(4f, 4f), 0f);

            // ---- next-door roofs, just past the parapet: the closest layer, so they slide the most.
            Building(nearBrick, brickF, nearRoofs, -20f, 18f, 16f, 10f, 3.2f);
            Building(nearOffice, officeF, nearRoofs, -4f, 17.5f, 12f, 9f, -2.5f);
            Building(nearBrick, brickF, nearRoofs, 9f, 19f, 13f, 10f, 0.8f);
            Building(nearOffice, officeF, nearRoofs, 23f, 17f, 12f, 9f, 5.5f);
            Building(nearBrick, brickF, nearRoofs, -42f, -4f, 18f, 30f, 7f);
            Building(nearOffice, officeF, nearRoofs, 44f, -8f, 20f, 28f, -3f);
            Building(nearOffice, officeF, nearRoofs, -40f, 22f, 12f, 14f, 14f);
            Building(nearBrick, brickF, nearRoofs, 41f, 20f, 14f, 12f, 9f);
            WaterTower(-22f, 18.5f, 3.2f, 1f);
            WaterTower(25f, 16.5f, 5.5f, 1f);
            WaterTower(-38f, 20f, 14f, 0.9f);
            Billboard(-4f, 5.5f, 19.5f, 9f, 0);
            Billboard(40f, 16f, 18f, 11f, 1, -10f);

            // ---- the elevated highway, running left to right behind the next-door roofs.
            const float hwZ = 31f, hwTop = 2f, hwW = 9f, hwLen = 900f;
            roofs.Box(new Vector3(0f, hwTop - 0.9f, hwZ), new Vector3(hwLen, 1.8f, hwW), new Vector2(4f, 4f), 0f);
            roofs.Box(new Vector3(0f, hwTop + 0.45f, hwZ - hwW * 0.5f + 0.2f), new Vector3(hwLen, 0.9f, 0.4f), new Vector2(4f, 4f), 0f);
            roofs.Box(new Vector3(0f, hwTop + 0.45f, hwZ + hwW * 0.5f - 0.2f), new Vector3(hwLen, 0.9f, 0.4f), new Vector2(4f, 4f), 0f);
            for (float x = -hwLen * 0.5f + 15f; x < hwLen * 0.5f; x += 30f)
            {
                roofs.Box(new Vector3(x, (hwTop - 1.8f - 60f) * 0.5f, hwZ), new Vector3(2.2f, hwTop - 1.8f + 60f, 3f), new Vector2(4f, 4f), 0f, null, false);
                // Street lamps on the far side, leaning over the lanes.
                float lx = x + 15f;
                metal.Box(new Vector3(lx, hwTop + 4f, hwZ + hwW * 0.5f - 0.3f), new Vector3(0.18f, 8f, 0.18f), new Vector2(4f, 4f), 0f);
                metal.Box(new Vector3(lx, hwTop + 7.9f, hwZ + hwW * 0.5f - 1.2f), new Vector3(0.14f, 0.14f, 1.9f), new Vector2(4f, 4f), 0f);
                lamps.Box(new Vector3(lx, hwTop + 7.75f, hwZ + hwW * 0.5f - 2.1f), new Vector3(0.5f, 0.18f, 0.7f), new Vector2(4f, 4f), 0f);
            }
            // Sign gantries over the lanes.
            foreach (float gx in new[] { -70f, 55f, 190f })
            {
                metal.Box(new Vector3(gx, hwTop + 3.5f, hwZ - hwW * 0.5f), new Vector3(0.35f, 7f, 0.35f), new Vector2(4f, 4f), 0f);
                metal.Box(new Vector3(gx, hwTop + 3.5f, hwZ + hwW * 0.5f), new Vector3(0.35f, 7f, 0.35f), new Vector2(4f, 4f), 0f);
                metal.Box(new Vector3(gx, hwTop + 6.8f, hwZ), new Vector3(0.5f, 0.6f, hwW + 0.6f), new Vector2(4f, 4f), 0f);
                metal.Box(new Vector3(gx, hwTop + 6f, hwZ - 1.5f), new Vector3(5f, 1.8f, 0.15f), new Vector2(4f, 4f), 0f);
            }

            // ---- rows of buildings behind the highway, getting taller further back.
            for (int i = 0; i < 80; i++)
            {
                float z = R(46f, 140f), spread = 70f + z * 1.1f, x = R(-spread, spread);
                float top = R(6f, 16f + z * 0.32f);
                bool isBrick = top < 26f && rng.NextDouble() < 0.6;
                float w = R(10f, 22f), d = R(10f, 20f);
                if (isBrick) Building(brick, brickF, roofs, x, z, w, d, top); else Building(office, officeF, roofs, x, z, w, d, top);
                if (isBrick && rng.NextDouble() < 0.25) WaterTower(x + R(-w, w) * 0.25f, z + R(-d, d) * 0.2f, top, 0.9f);
                if (i % 9 == 0) Billboard(x, top + 5f, z - d * 0.5f, R(9f, 13f), i % 4);
            }

            // ---- downtown: tall towers far off, tallest in the middle.
            var tallest = new List<Vector3>();
            for (int i = 0; i < 75; i++)
            {
                float z = R(150f, 360f), spread = z * 1.25f, x = R(-spread, spread);
                float center = Mathf.Exp(-(x * x) / (2f * 140f * 140f));
                float top = R(45f, 70f) + R(40f, 190f) * center;
                bool isGlass = rng.NextDouble() < 0.6;
                var p = isGlass ? glass : office; var f = isGlass ? glassF : officeF;
                float w = R(18f, 34f), d = R(18f, 32f);
                if (top > 110f && rng.NextDouble() < 0.75)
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
                float mast = R(12f, 30f);
                metal.Box(new Vector3(t.x, t.y + mast * 0.5f, t.z), new Vector3(0.8f, mast, 0.8f), new Vector2(4f, 4f), 0f);
                beacons.Box(new Vector3(t.x, t.y + mast + 0.6f, t.z), new Vector3(1.6f, 1.2f, 1.6f), new Vector2(4f, 4f), 0f);
            }

            // ---- the rest of the city all round, for the replays and finishers that look the other way.
            for (int i = 0; i < 70; i++)
            {
                float a = R(0f, Mathf.PI * 2f), r = R(90f, 320f);
                float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                if (z > 40f && Mathf.Abs(x) < 70f + z) continue; // the view ahead is already full
                if (Mathf.Abs(x) < 48f && z > -60f) continue;    // keep clear of our roof and the next-door ones
                float top = R(10f, 35f) + R(0f, 70f) * Mathf.Clamp01(r / 300f);
                bool isBrick = top < 28f;
                if (isBrick) Building(brick, brickF, roofs, x, z, R(12f, 24f), R(12f, 24f), top);
                else Building(office, officeF, roofs, x, z, R(14f, 28f), R(14f, 28f), top);
            }

            // Streets far below (mostly lost in the haze).
            ground.Quad(new Vector3(-700f, -40f, -700f), new Vector3(700f, -40f, -700f), new Vector3(700f, -40f, 700f), new Vector3(-700f, -40f, 700f), Vector3.up,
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

            Traffic(hwZ, hwTop);
            Sky(fog);
        }

        /// Car lights streaking along the highway: white headlights one way, red tail lights the other.
        private void Traffic(float z, float deck)
        {
            for (int lane = 0; lane < 2; lane++)
            {
                bool toward = lane == 0;
                var ps = GorillaStage.Particles(transform, new Vector3(0f, deck + 0.7f, z + (toward ? -1.8f : 1.8f)), GorillaStage.Soft(), true);
                var m = ps.main;
                m.loop = true; m.prewarm = true;
                m.startLifetime = 26f; m.startSpeed = 0f;
                m.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.5f);
                m.startColor = toward ? new Color(1f, 0.95f, 0.85f, 0.9f) : new Color(1f, 0.15f, 0.1f, 0.9f);
                m.maxParticles = 160;
                var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
                float speed = toward ? -26f : 24f;
                v.x = new ParticleSystem.MinMaxCurve(speed * 0.85f, speed * 1.15f);
                v.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(10f, 0.1f, 1.2f);
                sh.position = new Vector3(toward ? 330f : -330f, 0f, 0f);
                var em = ps.emission; em.rateOverTime = 4.5f;
                var look = ps.GetComponent<ParticleSystemRenderer>();
                look.renderMode = ParticleSystemRenderMode.Stretch; look.lengthScale = 2f; look.velocityScale = 0.12f;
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
            m.SetColor("_Horizon", fog * 1.25f);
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
            if (cam.farClipPlane < 700f) cam.farClipPlane = 700f;
        }

        private void RestoreFar()
        {
            if (lastCam != null) lastCam.farClipPlane = lastFar;
        }

        private void OnDestroy() => RestoreFar();
    }
}
