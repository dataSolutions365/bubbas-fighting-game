using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Megaton's factory: the set his SUPER! cuts away to. A big dim steel hall built from shapes: a conveyor belt
    /// running across it, a giant yellow hydraulic press over the belt, pipes, girders and work lights, and a patch
    /// of floor past the end of the belt that cracks and falls away. While it's up the arena is hidden (not
    /// destroyed); Hide brings it back. Laid out in its own frame: +Z is the way Megaton faced when it began, the
    /// belt runs along X at z = BeltZ. Nothing in it collides or moves the fighters: the super moves them.
    public class GorillaFactory : MonoBehaviour
    {
        public const float BeltZ = 2.5f, BeltTop = 0.95f, BeltFrom = -7f, BeltTo = 5f, PressX = 0f, HoleX = 8.0f, HoleZ = 2.5f, HoleSize = 5.2f;
        public const float PressUp = 4.1f;
        public static GorillaFactory Current { get; private set; }
        public static readonly Color Sky = new Color(0.05f, 0.05f, 0.06f);

        /// Where the press head's underside is (metres above the floor), how fast the belt runs (m/s, + toward +X),
        /// how far the cracks have spread (0..1) and how far the broken floor has fallen (0..1).
        public float pressY = PressUp, beltSpeed, crack, drop;

        private Transform press, rod, belt;
        private readonly List<Transform> gears = new List<Transform>();
        private readonly List<Transform> slats = new List<Transform>();
        private readonly List<Transform> rollers = new List<Transform>();
        private readonly List<Transform> cracks = new List<Transform>();
        private readonly List<Transform> tiles = new List<Transform>();     // broken slabs: the inner ones fall, the outer ones tip in
        private readonly List<Vector3> tileSpin = new List<Vector3>();
        private readonly List<Vector3> tileHome = new List<Vector3>();
        private readonly List<Vector3> tileTip = new List<Vector3>();      // (outer slabs) the axis they tip about; zero for falling ones
        private readonly List<float> crackLen = new List<float>();
        private float slide;
        // The old line at the back: crates riding a long belt past three robot arms.
        private readonly List<Transform> lineCrates = new List<Transform>();
        private readonly List<Transform> armShoulders = new List<Transform>(), armElbows = new List<Transform>();
        private float lineSlide;
        private readonly List<Texture2D> texs = new List<Texture2D>();
        private const float LineZ = 10.2f, LineFrom = -10f, LineTo = 10f, LineTop = 0.85f;
        private readonly List<Material> mats = new List<Material>();
        private readonly List<Mesh> meshes = new List<Mesh>();

        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<bool> wasOn = new List<bool>();
        private readonly List<Light> dimmed = new List<Light>();
        private bool fog; private Color fogColor, amSky, amEq, amGround; private float fogStart, fogEnd; private FogMode fogMode;
        private UnityEngine.Rendering.AmbientMode amMode;

        public static GorillaFactory Show(Vector3 centre, Vector3 forward, Transform arena)
        {
            if (Current != null) return Current;
            var f = new GameObject("Megaton's factory").AddComponent<GorillaFactory>();
            forward.y = 0f;
            f.transform.SetPositionAndRotation(new Vector3(centre.x, 0f, centre.z), Quaternion.LookRotation(forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward));
            if (arena != null)
            {
                foreach (var r in arena.GetComponentsInChildren<Renderer>(true)) { f.hidden.Add(r); f.wasOn.Add(r.enabled); r.enabled = false; }
                foreach (var l in arena.GetComponentsInChildren<Light>()) if (l.enabled) { l.enabled = false; f.dimmed.Add(l); }
            }
            f.fog = RenderSettings.fog; f.fogColor = RenderSettings.fogColor; f.fogStart = RenderSettings.fogStartDistance;
            f.fogEnd = RenderSettings.fogEndDistance; f.fogMode = RenderSettings.fogMode;
            f.amMode = RenderSettings.ambientMode; f.amSky = RenderSettings.ambientSkyColor;
            f.amEq = RenderSettings.ambientEquatorColor; f.amGround = RenderSettings.ambientGroundColor;
            f.Build();
            f.Weather();
            Current = f;
            return f;
        }

        /// A point in the factory's own frame, in the world.
        public static Vector3 At(Vector3 centre, Vector3 forward, Vector3 local)
        {
            forward.y = 0f;
            var rot = Quaternion.LookRotation(forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward);
            return new Vector3(centre.x, 0f, centre.z) + rot * local;
        }

        /// Every frame while it's up (the arena sets its own fog and ambient each frame).
        public void Weather()
        {
            foreach (var r in hidden) if (r != null) r.enabled = false;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.3f, 0.24f, 0.2f);
            RenderSettings.fogStartDistance = 14f; RenderSettings.fogEndDistance = 60f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.58f, 0.54f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.46f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.27f, 0.22f);
        }

        public void Hide()
        {
            for (int i = 0; i < hidden.Count; i++) if (hidden[i] != null) hidden[i].enabled = wasOn[i];
            foreach (var l in dimmed) if (l != null) l.enabled = true;
            RenderSettings.fog = fog; RenderSettings.fogColor = fogColor; RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd; RenderSettings.fogMode = fogMode;
            RenderSettings.ambientMode = amMode; RenderSettings.ambientSkyColor = amSky;
            RenderSettings.ambientEquatorColor = amEq; RenderSettings.ambientGroundColor = amGround;
            if (Current == this) Current = null;
            // Rubble thrown up in here mustn't rain into the arena after.
            foreach (var r in FindObjectsOfType<GorillaSuperRubble>()) if (r != null) Destroy(r.gameObject);
            foreach (var m in mats) if (m != null) Destroy(m);
            foreach (var m in meshes) if (m != null) Destroy(m);
            foreach (var x in texs) if (x != null) Destroy(x);
            Destroy(gameObject);
        }

        private void OnDestroy() { if (Current == this) Current = null; }

        private void Update()
        {
            if (GorillaClock.Frozen) return;
            float dt = Time.deltaTime;
            // The press head and its piston.
            if (press != null)
            {
                press.localPosition = new Vector3(PressX, pressY + 0.45f, BeltZ);
                if (rod != null)
                {
                    float top = 6.2f, bottom = pressY + 0.9f;
                    rod.localPosition = new Vector3(PressX, (top + bottom) * 0.5f, BeltZ);
                    rod.localScale = new Vector3(0.45f, Mathf.Max(0.05f, (top - bottom) * 0.5f), 0.45f);
                }
            }
            for (int g = 0; g < gears.Count; g++) gears[g].Rotate(0f, (g % 2 == 0 ? 25f : -40f) * dt, 0f, Space.Self);
            // The back line keeps working the whole time: crates ride along, the arms dip and swing over them.
            lineSlide += 1.3f * dt;
            float llen = LineTo - LineFrom;
            for (int i = 0; i < lineCrates.Count; i++)
            {
                float x = Mathf.Repeat(i * llen / lineCrates.Count + lineSlide, llen) + LineFrom;
                lineCrates[i].localPosition = new Vector3(x, LineTop + lineCrates[i].localScale.y * 0.5f, LineZ);
            }
            float tm = GorillaClock.time;
            for (int i = 0; i < armShoulders.Count; i++)
            {
                float ph = tm * 1.7f + i * 2.1f;
                armShoulders[i].localRotation = Quaternion.Euler(0f, Mathf.Sin(ph * 0.5f) * 50f, 0f) * Quaternion.Euler(-35f + Mathf.Sin(ph) * 22f, 0f, 0f);
                armElbows[i].localRotation = Quaternion.Euler(70f + Mathf.Sin(ph + 1.2f) * 25f, 0f, 0f);
            }
            // The belt: slats slide along and wrap round; the rollers turn.
            slide += beltSpeed * dt;
            float len = BeltTo - BeltFrom, gap = len / Mathf.Max(1, slats.Count);
            for (int i = 0; i < slats.Count; i++)
            {
                float x = Mathf.Repeat(i * gap + slide, len) + BeltFrom;
                slats[i].localPosition = new Vector3(x, BeltTop + 0.005f, BeltZ);
            }
            foreach (var r in rollers) r.localRotation = Quaternion.Euler(0f, 0f, -slide * 180f / (Mathf.PI * 0.12f)) * Quaternion.Euler(90f, 0f, 0f);
            // Cracks spread out from the middle of the hole.
            for (int i = 0; i < cracks.Count; i++)
            {
                var c = cracks[i];
                int run = i % 4; // (4 runs a crack, in order out from the middle)
                float k = Mathf.Clamp01(crack * 4.4f - run - (i / 4) * 0.05f);
                c.gameObject.SetActive(k > 0.01f);
                c.localScale = new Vector3(1f, 1f, Mathf.Max(0.01f, k * crackLen[i]));
            }
            // The broken middle drops away into the dark, tumbling; the jagged slabs round it tip in and sag.
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tileTip[i] == Vector3.zero)
                {
                    float k = Mathf.Clamp01(drop * 1.3f - (i % 5) * 0.05f);
                    float shake = crack > 0.3f && drop <= 0f ? Mathf.Sin(GorillaClock.time * 60f + i) * 0.012f * crack : 0f;
                    tiles[i].localPosition = tileHome[i] + Vector3.down * (k * k * 14f - shake);
                    tiles[i].localRotation = Quaternion.Euler(tileSpin[i] * k);
                }
                else
                {
                    float k = Mathf.Clamp01(drop * 2.2f - (i % 3) * 0.1f);
                    float e = 1f - (1f - k) * (1f - k);
                    tiles[i].localRotation = Quaternion.AngleAxis(e * tileSpin[i].x, tileTip[i]);
                    tiles[i].localPosition = tileHome[i] + Vector3.down * (e * tileSpin[i].y);
                }
            }
        }

        private Material Mat(Color c, float metal = 0f, float gloss = 0.15f, Color? glow = null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", gloss);
            if (glow.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", glow.Value); }
            mats.Add(m);
            return m;
        }

        /// Where a line out from the middle at angle a meets a square of half-size h.
        private static Vector2 ToSquare(float a, float h)
        {
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float k = h / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y));
            return d * k;
        }

        /// A broken concrete slab (0.22 m thick) from a ring of points round `centre` (factory floor, x/z), its pivot at
        /// its own middle. centroid = that middle, relative to centre.
        private Transform Shard(Transform parent, List<Vector2> poly, Vector2 centre, Material m, out Vector2 centroid)
        {
            centroid = Vector2.zero;
            foreach (var q in poly) centroid += q;
            centroid /= poly.Count;
            int n = poly.Count;
            // One winding throughout (clockwise seen from above = facing up in Unity); both-way faces had cancelled
            // each other's normals and lit the slabs flat white.
            float area = 0f;
            for (int i = 0; i < n; i++) { var p0 = poly[i]; var p1 = poly[(i + 1) % n]; area += p0.x * p1.y - p1.x * p0.y; }
            if (area > 0f) { poly = new List<Vector2>(poly); poly.Reverse(); }
            var v = new List<Vector3>(); var tri = new List<int>();
            const float th = 0.22f;
            for (int i = 0; i < n; i++)
            {
                // Top: its own vertices (flat normal up).
                int j = (i + 1) % n, k0 = v.Count;
                v.Add(Vector3.zero); v.Add(new Vector3(poly[i].x - centroid.x, 0f, poly[i].y - centroid.y)); v.Add(new Vector3(poly[j].x - centroid.x, 0f, poly[j].y - centroid.y));
                tri.Add(k0); tri.Add(k0 + 1); tri.Add(k0 + 2);
                // Bottom.
                int b0 = v.Count;
                v.Add(Vector3.down * th); v.Add(new Vector3(poly[i].x - centroid.x, -th, poly[i].y - centroid.y)); v.Add(new Vector3(poly[j].x - centroid.x, -th, poly[j].y - centroid.y));
                tri.Add(b0); tri.Add(b0 + 2); tri.Add(b0 + 1);
                // Side.
                int s0 = v.Count;
                v.Add(v[k0 + 1]); v.Add(v[k0 + 2]); v.Add(v[b0 + 2]); v.Add(v[b0 + 1]);
                tri.Add(s0); tri.Add(s0 + 2); tri.Add(s0 + 1); tri.Add(s0); tri.Add(s0 + 3); tri.Add(s0 + 2);
            }
            var mesh = new Mesh();
            mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var g = new GameObject("Floor slab");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = new Vector3(centre.x + centroid.x, 0f, centre.y + centroid.y);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = m;
            meshes.Add(mesh);
            return g.transform;
        }

        /// A worn red-brown brick pattern (staggered rows, dark mortar, a little soot toward the top of each tile).
        private Texture2D Bricks()
        {
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            var rnd = new System.Random(7);
            int rowH = N / 8, brickW = N / 4;
            var shade = new float[8 * 5];
            for (int i = 0; i < shade.Length; i++) shade[i] = 0.75f + (float)rnd.NextDouble() * 0.4f;
            for (int y = 0; y < N; y++)
            {
                int row = y / rowH, off = row % 2 == 0 ? 0 : brickW / 2;
                for (int x = 0; x < N; x++)
                {
                    int bx = (x + off) % N, col = bx / brickW;
                    bool mortar = y % rowH < 3 || bx % brickW < 3;
                    float n = 0.9f + 0.1f * Mathf.PerlinNoise(x * 0.11f, y * 0.11f);
                    float soot = 1f - 0.25f * (y / (float)N);
                    Color c = mortar ? new Color(0.28f, 0.25f, 0.22f) : new Color(0.55f, 0.27f, 0.18f) * shade[row * 5 + col] * n;
                    c *= soot;
                    px[y * N + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            texs.Add(tex);
            return tex;
        }

        private Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 size, Material m, Vector3 euler = default)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(euler);
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g.transform;
        }

        private void Build()
        {
            var t = transform;
            var concrete = Mat(new Color(0.5f, 0.48f, 0.45f), 0f, 0.12f);
            // Old brick, sooty: the walls of a works that's been running for a hundred years.
            var wall = Mat(new Color(0.78f, 0.62f, 0.52f), 0f, 0.08f);
            var brick = Bricks();
            wall.mainTexture = brick; wall.mainTextureScale = new Vector2(14f, 5f);
            if (wall.HasProperty("_BaseMap")) { wall.SetTexture("_BaseMap", brick); wall.SetTextureScale("_BaseMap", new Vector2(14f, 5f)); }
            var steel = Mat(new Color(0.42f, 0.44f, 0.47f), 0.7f, 0.5f);
            var dark = Mat(new Color(0.12f, 0.12f, 0.13f), 0.4f, 0.3f);
            var rubber = Mat(new Color(0.07f, 0.07f, 0.075f), 0f, 0.2f);
            var yellow = Mat(new Color(0.95f, 0.72f, 0.08f), 0.2f, 0.4f);
            var black = Mat(new Color(0.05f, 0.05f, 0.05f), 0f, 0.2f);
            var rust = Mat(new Color(0.5f, 0.26f, 0.12f), 0.3f, 0.2f);
            var lamp = Mat(new Color(1f, 0.85f, 0.6f), 0f, 0.5f, new Color(2.2f, 1.7f, 1.1f));
            var redGlow = Mat(new Color(1f, 0.25f, 0.1f), 0f, 0.5f, new Color(2f, 0.4f, 0.1f));
            var crackMat = Mat(new Color(0.2f, 0.17f, 0.14f), 0f, 0.05f);

            // Floor: concrete all round, with a square left open where the broken tiles sit (past the end of the belt).
            float half = 16f, hx0 = HoleX - HoleSize * 0.5f, hx1 = HoleX + HoleSize * 0.5f, hz0 = HoleZ - HoleSize * 0.5f, hz1 = HoleZ + HoleSize * 0.5f;
            void Slab(float x0, float x1, float z0, float z1) { if (x1 - x0 > 0.01f && z1 - z0 > 0.01f) Part(PrimitiveType.Cube, t, new Vector3((x0 + x1) * 0.5f, -0.1f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.2f, z1 - z0), concrete); }
            Slab(-half, hx0, -half, half); Slab(hx1, half, -half, half); Slab(hx0, hx1, -half, hz0); Slab(hx0, hx1, hz1, half);
            // The patch that breaks: a jagged ring of slabs that only tip in (so the hole isn't a neat square), and
            // broken pieces inside it that fall. Built as wedges round the middle with a ragged inner edge.
            {
                const int n = 11;
                var ring = new Vector2[n]; var edge = new Vector2[n]; var ang = new float[n];
                var rnd = new System.Random(7);
                for (int i = 0; i < n; i++)
                {
                    ang[i] = (i + (float)rnd.NextDouble() * 0.5f - 0.25f) * Mathf.PI * 2f / n;
                    float r = 1.55f + (float)rnd.NextDouble() * 0.75f;
                    ring[i] = new Vector2(Mathf.Cos(ang[i]), Mathf.Sin(ang[i])) * r;
                    edge[i] = ToSquare(ang[i], HoleSize * 0.5f);
                }
                var centre = new Vector2(HoleX, HoleZ);
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    // Outer slab: from the ragged edge out to the square cut in the floor (with the corner if one falls between).
                    var outer = new List<Vector2> { ring[i], ring[j], edge[j] };
                    float c0 = ang[i], c1 = ang[j] < ang[i] ? ang[j] + Mathf.PI * 2f : ang[j];
                    var corners = new List<float>();
                    for (int q = 0; q < 4; q++)
                    {
                        float ca = Mathf.PI * 0.25f + q * Mathf.PI * 0.5f;
                        while (ca < c0) ca += Mathf.PI * 2f;
                        if (ca < c1) corners.Add(ca);
                    }
                    corners.Sort((x, y) => y.CompareTo(x)); // back from edge[j] toward edge[i]
                    foreach (var ca in corners) outer.Add(new Vector2(Mathf.Sign(Mathf.Cos(ca)), Mathf.Sign(Mathf.Sin(ca))) * HoleSize * 0.5f);
                    outer.Add(edge[i]);
                    var o = Shard(t, outer, centre, concrete, out Vector2 oc);
                    Vector2 rim = (ring[i] + ring[j]) * 0.5f;
                    Vector2 tangent = new Vector2(-rim.y, rim.x).normalized;
                    tiles.Add(o); tileHome.Add(o.localPosition);
                    tileTip.Add(new Vector3(tangent.x, 0f, tangent.y) * 1f);
                    float tip = 8f + (float)rnd.NextDouble() * 10f;
                    float reach = Mathf.Max(0.2f, ((edge[i] + edge[j]) * 0.5f - oc).magnitude); // centroid to the square's edge: that edge stays level
                    tileSpin.Add(new Vector3(tip, reach * Mathf.Sin(tip * Mathf.Deg2Rad), 0f));
                    // Inner pieces: each wedge broken in two, near and far.
                    Vector2 inA = ring[i] * 0.45f, inB = ring[j] * 0.5f;
                    foreach (var poly in new[] { new List<Vector2> { Vector2.zero, inA, inB }, new List<Vector2> { inA, ring[i], ring[j], inB } })
                    {
                        var p = Shard(t, poly, centre, concrete, out _);
                        tiles.Add(p); tileHome.Add(p.localPosition); tileTip.Add(Vector3.zero);
                        tileSpin.Add(new Vector3((float)rnd.NextDouble() * 160f - 80f, (float)rnd.NextDouble() * 120f - 60f, (float)rnd.NextDouble() * 160f - 80f));
                    }
                }
            }
            // The dark pit under it (only seen once the floor goes).
            Part(PrimitiveType.Cube, t, new Vector3(HoleX, -9f, HoleZ), new Vector3(HoleSize + 0.2f, 0.2f, HoleSize + 0.2f), black);
            for (int s = 0; s < 4; s++)
            {
                float a = s * 90f;
                // (tops kept under the floor: flush with it they showed as a dark square round the patch)
                Vector3 off = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, -4.8f, HoleSize * 0.5f + 0.1f);
                Part(PrimitiveType.Cube, t, new Vector3(HoleX, 0f, HoleZ) + off, new Vector3(HoleSize + 0.2f, 9f, 0.2f), dark, new Vector3(0f, a, 0f));
            }
            // Cracks: dark lines from the middle of the hole outward.
            // Each crack zigzags out from the middle in a few short runs, each one growing from where the last ended.
            var crnd = new System.Random(3);
            for (int i = 0; i < 12; i++)
            {
                float heading = i * 30f + (float)crnd.NextDouble() * 14f;
                Vector3 at = new Vector3(HoleX, 0.012f, HoleZ);
                float width = 0.025f + (float)crnd.NextDouble() * 0.03f;
                int runs = 4;
                for (int r = 0; r < runs; r++)
                {
                    float run = 0.6f + (float)crnd.NextDouble() * 0.9f;
                    float yaw = heading + ((float)crnd.NextDouble() * 50f - 25f);
                    var pivot = new GameObject("Crack").transform;
                    pivot.SetParent(t, false);
                    pivot.localPosition = at; pivot.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    Part(PrimitiveType.Cube, pivot, new Vector3(0f, 0f, 0.5f), new Vector3(width * (1f - r * 0.18f), 0.01f, 1f), crackMat);
                    pivot.localScale = new Vector3(1f, 1f, 0.01f);
                    pivot.gameObject.SetActive(false);
                    cracks.Add(pivot); crackLen.Add(run);
                    at += Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * run;
                }
            }
            // Hazard stripes round the hole and down the walkway.
            for (int i = 0; i < 12; i++)
                Part(PrimitiveType.Cube, t, new Vector3(-6f + i * 1.1f, 0.006f, -1.2f), new Vector3(0.55f, 0.01f, 0.18f), i % 2 == 0 ? yellow : black);

            // Walls, roof and girders.
            float wallH = 11f;
            Part(PrimitiveType.Cube, t, new Vector3(0f, wallH * 0.5f, half), new Vector3(half * 2f, wallH, 0.4f), wall);
            Part(PrimitiveType.Cube, t, new Vector3(0f, wallH * 0.5f, -half), new Vector3(half * 2f, wallH, 0.4f), wall);
            Part(PrimitiveType.Cube, t, new Vector3(half, wallH * 0.5f, 0f), new Vector3(0.4f, wallH, half * 2f), wall);
            Part(PrimitiveType.Cube, t, new Vector3(-half, wallH * 0.5f, 0f), new Vector3(0.4f, wallH, half * 2f), wall);
            Part(PrimitiveType.Cube, t, new Vector3(0f, wallH, 0f), new Vector3(half * 2f, 0.3f, half * 2f), dark);
            for (int i = -3; i <= 3; i++)
            {
                Part(PrimitiveType.Cube, t, new Vector3(i * 4.5f, wallH - 0.6f, 0f), new Vector3(0.35f, 0.7f, half * 2f), rust);
                // Wall ribs (corrugated look) and pillars.
                Part(PrimitiveType.Cube, t, new Vector3(i * 4.5f, wallH * 0.5f, half - 0.35f), new Vector3(0.5f, wallH, 0.5f), rust);
                Part(PrimitiveType.Cube, t, new Vector3(i * 4.5f, wallH * 0.5f, -half + 0.35f), new Vector3(0.5f, wallH, 0.5f), rust);
            }
            // Pipes along the back wall, and a row of high windows glowing with daylight.
            for (int i = 0; i < 3; i++)
                Part(PrimitiveType.Cylinder, t, new Vector3(0f, 3.2f + i * 1.1f, half - 0.8f - i * 0.25f), new Vector3(0.35f - i * 0.06f, half, 0.35f - i * 0.06f), i == 1 ? rust : steel, new Vector3(0f, 0f, 90f));
            var window = Mat(new Color(0.7f, 0.78f, 0.85f), 0f, 0.8f, new Color(0.9f, 1.0f, 1.1f));
            for (int i = -3; i <= 3; i++)
                Part(PrimitiveType.Cube, t, new Vector3(i * 4.5f + 2.25f, 8.3f, half - 0.25f), new Vector3(3.2f, 1.6f, 0.1f), window);
            // Megaton's works: two furnaces glowing in the back wall with stacks of hot steel by them, a big gear wall,
            // an overhead crane with its hook and chain, yellow railings along the walkway, and his name over it all.
            var molten = Mat(new Color(1f, 0.55f, 0.15f), 0f, 0.6f, new Color(3.2f, 1.4f, 0.3f));
            var hotSteel = Mat(new Color(0.9f, 0.4f, 0.1f), 0.5f, 0.5f, new Color(1.6f, 0.55f, 0.1f));
            foreach (float fx in new[] { -11f, 11.5f })
            {
                Part(PrimitiveType.Cube, t, new Vector3(fx, 2.6f, half - 1.6f), new Vector3(4f, 5.2f, 2.6f), dark);
                Part(PrimitiveType.Cube, t, new Vector3(fx, 1.5f, half - 2.92f), new Vector3(2.2f, 1.6f, 0.05f), molten);
                Part(PrimitiveType.Cylinder, t, new Vector3(fx, 7.6f, half - 1.6f), new Vector3(1.1f, 2.6f, 1.1f), rust);
                for (int k = 0; k < 6; k++)
                    Part(PrimitiveType.Cube, t, new Vector3(fx + (fx < 0 ? 3.2f : -3.2f) + (k % 3) * 0.45f, 0.15f + (k / 3) * 0.3f, half - 3.6f), new Vector3(0.4f, 0.28f, 1.4f), hotSteel);
                var glowL = new GameObject("Furnace glow").AddComponent<Light>();
                glowL.transform.SetParent(t, false);
                glowL.transform.localPosition = new Vector3(fx, 1.6f, half - 4f);
                glowL.type = LightType.Point; glowL.range = 11f; glowL.intensity = 3.5f; glowL.color = new Color(1f, 0.5f, 0.15f);
            }
            for (int g = 0; g < 3; g++)
                gears.Add(Part(PrimitiveType.Cylinder, t, new Vector3(-3f + g * 2.6f, 4.6f + (g % 2) * 1.1f, half - 0.45f), new Vector3(2.4f - g * 0.5f, 0.12f, 2.4f - g * 0.5f), g == 1 ? yellow : steel, new Vector3(90f, 0f, 0f)));
            foreach (var g in gears)
                for (int k = 0; k < 8; k++)
                    Part(PrimitiveType.Cube, g, Quaternion.Euler(0f, k * 45f, 0f) * new Vector3(0f, 0f, 0.53f), new Vector3(0.12f, 1.2f, 0.12f), g == gears[1] ? yellow : steel);
            // Crane rails, bridge, trolley, chain and hook over the start of the belt.
            for (int side = 0; side < 2; side++)
                Part(PrimitiveType.Cube, t, new Vector3(0f, 8.6f, side == 0 ? -1.5f : 6.5f), new Vector3(half * 2f, 0.5f, 0.4f), yellow);
            Part(PrimitiveType.Cube, t, new Vector3(-5.5f, 8.9f, 2.5f), new Vector3(0.6f, 0.6f, 8.6f), yellow);
            Part(PrimitiveType.Cube, t, new Vector3(-5.5f, 8.4f, 2.5f), new Vector3(1.0f, 0.6f, 1.0f), dark);
            Part(PrimitiveType.Cylinder, t, new Vector3(-5.5f, 6.3f, 2.5f), new Vector3(0.06f, 2.0f, 0.06f), steel);
            Part(PrimitiveType.Cube, t, new Vector3(-5.5f, 4.15f, 2.5f), new Vector3(0.5f, 0.35f, 0.25f), yellow);
            Part(PrimitiveType.Capsule, t, new Vector3(-5.5f, 3.75f, 2.5f), new Vector3(0.12f, 0.3f, 0.12f), steel, new Vector3(0f, 0f, 30f));
            // Walkway railings.
            for (int k = 0; k < 9; k++)
                Part(PrimitiveType.Cylinder, t, new Vector3(-7f + k * 1.6f, 0.55f, -2.2f), new Vector3(0.07f, 0.55f, 0.07f), yellow);
            Part(PrimitiveType.Cube, t, new Vector3(-0.6f, 1.08f, -2.2f), new Vector3(12.8f, 0.07f, 0.07f), yellow);
            Part(PrimitiveType.Cube, t, new Vector3(-0.6f, 0.6f, -2.2f), new Vector3(12.8f, 0.05f, 0.05f), yellow);
            // His name across the back wall, lit gold.
            var sign = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (sign != null)
            {
                Part(PrimitiveType.Cube, t, new Vector3(0f, 7.7f, half - 0.35f), new Vector3(9.5f, 1.9f, 0.1f), black);
                var tm = new GameObject("MEGATON INDUSTRIES").AddComponent<TextMesh>();
                tm.transform.SetParent(t, false);
                tm.transform.localPosition = new Vector3(0f, 7.7f, half - 0.42f);
                tm.text = "MEGATON WORKS"; tm.font = sign; tm.fontSize = 96; tm.characterSize = 0.1f;
                tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontStyle = FontStyle.Bold;
                tm.color = new Color(1f, 0.78f, 0.25f);
                tm.GetComponent<MeshRenderer>().sharedMaterial = sign.material;
                var smf = tm.GetComponent<MeshFilter>();
                float sw = smf != null && smf.sharedMesh != null ? smf.sharedMesh.bounds.size.x : 0f;
                if (sw < 1e-3f) sw = 7f;
                tm.transform.localScale = Vector3.one * (8.6f / sw);
            }

            // Roof trusses (an old saw-tooth roof): a diagonal brace each side of every rafter, and chains hanging down.
            for (int i = -3; i <= 3; i++)
            {
                Part(PrimitiveType.Cube, t, new Vector3(i * 4.5f, wallH - 1.6f, -6f), new Vector3(0.22f, 0.22f, 9f), rust, new Vector3(-14f, 0f, 0f));
                Part(PrimitiveType.Cube, t, new Vector3(i * 4.5f, wallH - 1.6f, 6f), new Vector3(0.22f, 0.22f, 9f), rust, new Vector3(14f, 0f, 0f));
                if (i % 2 != 0) Part(PrimitiveType.Cylinder, t, new Vector3(i * 4.5f + 1.2f, wallH - 2.6f, 9f + (i % 3)), new Vector3(0.04f, 1.8f, 0.04f), steel);
            }
            // The old assembly line at the back: a long belt on legs, crates riding it past three robot arms, and a
            // hanging lamp over each arm.
            Part(PrimitiveType.Cube, t, new Vector3(0f, LineTop - 0.08f, LineZ), new Vector3(LineTo - LineFrom + 0.6f, 0.16f, 1.3f), rubber);
            Part(PrimitiveType.Cube, t, new Vector3(0f, LineTop - 0.22f, LineZ - 0.7f), new Vector3(LineTo - LineFrom + 0.6f, 0.2f, 0.1f), yellow);
            Part(PrimitiveType.Cube, t, new Vector3(0f, LineTop - 0.22f, LineZ + 0.7f), new Vector3(LineTo - LineFrom + 0.6f, 0.2f, 0.1f), yellow);
            for (float lx = LineFrom; lx <= LineTo + 0.01f; lx += 2.5f)
            {
                Part(PrimitiveType.Cube, t, new Vector3(lx, (LineTop - 0.3f) * 0.5f, LineZ - 0.55f), new Vector3(0.12f, LineTop - 0.3f, 0.12f), steel);
                Part(PrimitiveType.Cube, t, new Vector3(lx, (LineTop - 0.3f) * 0.5f, LineZ + 0.55f), new Vector3(0.12f, LineTop - 0.3f, 0.12f), steel);
            }
            for (int i = 0; i < 9; i++)
            {
                float sz = 0.55f + (i % 3) * 0.12f;
                lineCrates.Add(Part(PrimitiveType.Cube, t, new Vector3(LineFrom + i * 2.2f, LineTop + sz * 0.5f, LineZ), new Vector3(sz * 1.2f, sz, sz), i % 3 == 1 ? steel : rust));
            }
            foreach (float ax in new[] { -5.5f, 0.5f, 6f })
            {
                Part(PrimitiveType.Cylinder, t, new Vector3(ax, 0.35f, LineZ + 1.5f), new Vector3(0.8f, 0.35f, 0.8f), dark);
                var sh = new GameObject("Arm").transform; sh.SetParent(t, false); sh.localPosition = new Vector3(ax, 0.9f, LineZ + 1.5f);
                Part(PrimitiveType.Sphere, sh, Vector3.zero, Vector3.one * 0.42f, yellow);
                Part(PrimitiveType.Cube, sh, new Vector3(0f, 0f, -0.75f), new Vector3(0.24f, 0.24f, 1.5f), yellow);
                var el = new GameObject("Elbow").transform; el.SetParent(sh, false); el.localPosition = new Vector3(0f, 0f, -1.5f);
                Part(PrimitiveType.Sphere, el, Vector3.zero, Vector3.one * 0.3f, dark);
                Part(PrimitiveType.Cube, el, new Vector3(0f, 0f, -0.6f), new Vector3(0.18f, 0.18f, 1.2f), yellow);
                Part(PrimitiveType.Cube, el, new Vector3(0.1f, 0f, -1.28f), new Vector3(0.05f, 0.08f, 0.25f), steel);
                Part(PrimitiveType.Cube, el, new Vector3(-0.1f, 0f, -1.28f), new Vector3(0.05f, 0.08f, 0.25f), steel);
                armShoulders.Add(sh); armElbows.Add(el);
                Part(PrimitiveType.Cylinder, t, new Vector3(ax, 6.2f, LineZ + 0.4f), new Vector3(0.03f, 1.6f, 0.03f), dark);
                Part(PrimitiveType.Cylinder, t, new Vector3(ax, 4.5f, LineZ + 0.4f), new Vector3(0.7f, 0.12f, 0.7f), dark);
                Part(PrimitiveType.Sphere, t, new Vector3(ax, 4.38f, LineZ + 0.4f), Vector3.one * 0.28f, lamp);
                var ll = new GameObject("Line lamp").AddComponent<Light>();
                ll.transform.SetParent(t, false); ll.transform.localPosition = new Vector3(ax, 4.1f, LineZ + 0.4f);
                ll.type = LightType.Point; ll.range = 7f; ll.intensity = 1.6f; ll.color = new Color(1f, 0.85f, 0.6f);
            }

            // Crates and drums by the walls.
            for (int i = 0; i < 6; i++)
            {
                Part(PrimitiveType.Cube, t, new Vector3(-12f + i * 1.3f, 0.6f, half - 2.4f + (i % 2) * 0.3f), Vector3.one * 1.2f, rust, new Vector3(0f, i * 13f, 0f));
                Part(PrimitiveType.Cylinder, t, new Vector3(9f + (i % 3) * 1.1f, 0.6f, -half + 2.2f + (i / 3) * 1.1f), new Vector3(0.8f, 0.6f, 0.8f), i % 2 == 0 ? redGlow : yellow);
            }

            // The conveyor belt.
            belt = new GameObject("Belt").transform; belt.SetParent(t, false);
            float len = BeltTo - BeltFrom, mid = (BeltTo + BeltFrom) * 0.5f;
            Part(PrimitiveType.Cube, belt, new Vector3(mid, BeltTop - 0.25f, BeltZ), new Vector3(len + 0.4f, 0.45f, 1.9f), dark);
            Part(PrimitiveType.Cube, belt, new Vector3(mid, BeltTop - 0.02f, BeltZ), new Vector3(len, 0.04f, 1.6f), rubber);
            for (int side = -1; side <= 1; side += 2)
                Part(PrimitiveType.Cube, belt, new Vector3(mid, BeltTop + 0.08f, BeltZ + side * 0.95f), new Vector3(len + 0.4f, 0.22f, 0.12f), yellow);
            for (float x = BeltFrom; x <= BeltTo + 0.01f; x += 2f)
                for (int side = -1; side <= 1; side += 2)
                    Part(PrimitiveType.Cube, belt, new Vector3(x, (BeltTop - 0.45f) * 0.5f, BeltZ + side * 0.8f), new Vector3(0.15f, BeltTop - 0.45f, 0.15f), steel);
            for (int i = 0; i < 24; i++)
                slats.Add(Part(PrimitiveType.Cube, belt, new Vector3(BeltFrom + i * 0.5f, BeltTop, BeltZ), new Vector3(0.06f, 0.012f, 1.55f), steel));
            rollers.Add(Part(PrimitiveType.Cylinder, belt, new Vector3(BeltFrom - 0.1f, BeltTop - 0.12f, BeltZ), new Vector3(0.24f, 0.85f, 0.24f), steel, new Vector3(90f, 0f, 0f)));
            rollers.Add(Part(PrimitiveType.Cylinder, belt, new Vector3(BeltTo + 0.1f, BeltTop - 0.12f, BeltZ), new Vector3(0.24f, 0.85f, 0.24f), steel, new Vector3(90f, 0f, 0f)));
            // A chute off the end of the belt, toward the hole.
            Part(PrimitiveType.Cube, belt, new Vector3(BeltTo + 0.6f, BeltTop - 0.35f, BeltZ), new Vector3(1.2f, 0.06f, 1.5f), steel, new Vector3(0f, 0f, -28f));

            // The start button: a yellow console by the start of the belt with a big red button on top.
            Part(PrimitiveType.Cube, t, new Vector3(-7.3f, 0.5f, 0.7f), new Vector3(0.6f, 1.0f, 0.6f), yellow);
            Part(PrimitiveType.Cube, t, new Vector3(-7.3f, 1.02f, 0.7f), new Vector3(0.64f, 0.06f, 0.64f), black);
            Part(PrimitiveType.Cylinder, t, new Vector3(-7.3f, 1.1f, 0.7f), new Vector3(0.32f, 0.06f, 0.32f), redGlow);

            if (GorillaFighter.FactoryPressOn) // Preston (12-28): "take out the stamp": no press
            {
                // The hydraulic press: two yellow columns, a crossbeam, the piston and a heavy head with hazard stripes.
                for (int side = -1; side <= 1; side += 2)
                {
                    Part(PrimitiveType.Cube, t, new Vector3(PressX, 3.3f, BeltZ + side * 1.45f), new Vector3(0.7f, 6.6f, 0.7f), yellow);
                    for (int k = 0; k < 6; k++)
                        Part(PrimitiveType.Cube, t, new Vector3(PressX - 0.36f, 0.5f + k * 1.0f, BeltZ + side * 1.45f), new Vector3(0.02f, 0.35f, 0.72f), black, new Vector3(0f, 0f, 0f));
                }
                Part(PrimitiveType.Cube, t, new Vector3(PressX, 6.8f, BeltZ), new Vector3(1.4f, 0.9f, 3.8f), yellow);
                Part(PrimitiveType.Cube, t, new Vector3(PressX, 6.8f, BeltZ - 1.95f), new Vector3(1.0f, 0.4f, 0.02f), redGlow);
                rod = Part(PrimitiveType.Cylinder, t, new Vector3(PressX, 5f, BeltZ), new Vector3(0.45f, 1f, 0.45f), steel);
                press = new GameObject("Press head").transform; press.SetParent(t, false);
                Part(PrimitiveType.Cube, press, Vector3.zero, new Vector3(1.8f, 0.9f, 2.4f), steel);
                Part(PrimitiveType.Cube, press, new Vector3(0f, -0.42f, 0f), new Vector3(1.9f, 0.08f, 2.5f), dark);
                for (int k = 0; k < 6; k++)
                    Part(PrimitiveType.Cube, press, new Vector3(-0.92f, 0f, -1.0f + k * 0.4f), new Vector3(0.02f, 0.7f, 0.18f), k % 2 == 0 ? yellow : black, new Vector3(30f, 0f, 0f));
                // The press's maker's mark on its face: MEGATON, in gold.
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (font != null)
                {
                    var label = new GameObject("MEGATON").AddComponent<TextMesh>();
                    label.transform.SetParent(press, false);
                    label.transform.localPosition = new Vector3(-0.92f, 0.05f, 0f);
                    label.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    label.text = "MEGATON"; label.font = font; label.fontSize = 96; label.characterSize = 0.035f;
                    label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center; label.fontStyle = FontStyle.Bold;
                    label.color = new Color(1f, 0.8f, 0.25f);
                    label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                    var mf = label.GetComponent<MeshFilter>();
                    float have = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.size.x : 0f;
                    if (have < 1e-3f) have = 1.6f;
                    label.transform.localScale = Vector3.one * (1.9f / have) / 1f; // across the head's 2.4 m face

                }
            }

            // Lights: hanging work lamps (warm), a cool fill from the windows, and a red warning lamp on the press.
            var sun = new GameObject("Window light").AddComponent<Light>();
            sun.transform.SetParent(t, false);
            sun.transform.localRotation = Quaternion.Euler(52f, 200f, 0f);
            sun.type = LightType.Directional; sun.color = new Color(0.8f, 0.86f, 1f); sun.intensity = 1.1f; sun.shadows = LightShadows.Soft;
            Vector3[] lamps = { new Vector3(-4f, 7.5f, 1f), new Vector3(PressX, 8.5f, BeltZ - 2.5f), new Vector3(HoleX, 7.5f, 0.5f), new Vector3(-9f, 7.5f, 5f) };
            foreach (var p in lamps)
            {
                Part(PrimitiveType.Cylinder, t, p + Vector3.up * 1.6f, new Vector3(0.03f, 1.6f, 0.03f), dark);
                Part(PrimitiveType.Sphere, t, p, new Vector3(0.6f, 0.3f, 0.6f), lamp);
                var l = new GameObject("Lamp").AddComponent<Light>();
                l.transform.SetParent(t, false);
                l.transform.localPosition = p + Vector3.down * 0.3f;
                l.type = LightType.Point; l.range = 15f; l.intensity = 3.2f; l.color = new Color(1f, 0.82f, 0.6f);
            }
            if (!GorillaFighter.FactoryPressOn) return;
            var warn = new GameObject("Press warning light").AddComponent<Light>();
            warn.transform.SetParent(t, false);
            warn.transform.localPosition = new Vector3(PressX, 6.8f, BeltZ - 2.4f);
            warn.type = LightType.Point; warn.range = 6f; warn.intensity = 1.6f; warn.color = new Color(1f, 0.3f, 0.12f);
        }
    }
}
