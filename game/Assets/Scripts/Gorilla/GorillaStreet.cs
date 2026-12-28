using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Jacke's 1920s city street at night: the set his SUPER! and LIGHTS OUT cut away to. Wet cobblestones shining
    /// under gas lamps, brick shopfronts with awnings and neon signs (a speakeasy, a diner, a hotel), fire escapes,
    /// a water tower on a roof, a skyline of dark towers with lit windows, a big moon, steam from a manhole and fog.
    /// A black 1920s sedan is parked at the kerb (built from shapes; a real model replaces it when there is one in
    /// Resources/Street/GangsterCar). Laid out in its own frame: +Z is the way the camera looked when it began
    /// (the far row of shops faces it), the street runs along X. Nothing collides: the moves place the fighters.
    public class GorillaStreet : MonoBehaviour
    {
        public static GorillaStreet Current { get; private set; }
        public static readonly Color Sky = new Color(0.03f, 0.04f, 0.09f);

        /// The lamp post Jacke tears out (on the far kerb) and the parked car (on the far side of the street).
        public Transform Lamp { get; private set; }
        public Transform Car { get; private set; }
        public readonly List<Transform> CarWheels = new List<Transform>();
        public const float LampX = -2.2f, LampZ = 4.6f, LampHeight = 4.6f;
        public const float CarX = 6.5f, CarZ = 3.0f, CarLength = 4.8f, CarHeight = 1.8f;
        /// Where the hole gets smashed through the far row of shops (the way in from the arena, and back out).
        public const float HoleX = 0.8f, HoleY = 1.7f, HoleZ = 7.45f;
        private Transform hole;

        private readonly List<Material> mats = new List<Material>();
        private readonly List<Texture2D> texs = new List<Texture2D>();
        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<bool> wasOn = new List<bool>();
        private readonly List<Light> dimmed = new List<Light>();
        private readonly List<Light> flicker = new List<Light>();
        private ParticleSystem steam;
        private bool fog; private Color fogColor, amSky, amEq, amGround; private float fogStart, fogEnd; private FogMode fogMode;
        private UnityEngine.Rendering.AmbientMode amMode;

        public static GorillaStreet Show(Vector3 centre, Vector3 forward, Transform arena)
        {
            if (Current != null) return Current;
            var s = new GameObject("1920s street").AddComponent<GorillaStreet>();
            forward.y = 0f;
            s.transform.SetPositionAndRotation(new Vector3(centre.x, 0f, centre.z), Quaternion.LookRotation(forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward));
            if (arena != null)
            {
                foreach (var r in arena.GetComponentsInChildren<Renderer>(true)) { s.hidden.Add(r); s.wasOn.Add(r.enabled); r.enabled = false; }
                foreach (var l in arena.GetComponentsInChildren<Light>()) if (l.enabled) { l.enabled = false; s.dimmed.Add(l); }
            }
            s.fog = RenderSettings.fog; s.fogColor = RenderSettings.fogColor; s.fogStart = RenderSettings.fogStartDistance;
            s.fogEnd = RenderSettings.fogEndDistance; s.fogMode = RenderSettings.fogMode;
            s.amMode = RenderSettings.ambientMode; s.amSky = RenderSettings.ambientSkyColor;
            s.amEq = RenderSettings.ambientEquatorColor; s.amGround = RenderSettings.ambientGroundColor;
            Current = s;
            s.Build();
            return s;
        }

        /// A point in the street's own frame, in the world.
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
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.09f, 0.1f, 0.16f);
            RenderSettings.fogStartDistance = 12f; RenderSettings.fogEndDistance = 75f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.36f, 0.52f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.26f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.14f);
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
            foreach (var r in FindObjectsOfType<GorillaSuperRubble>()) if (r != null) Destroy(r.gameObject);
            foreach (var m in mats) if (m != null) Destroy(m);
            foreach (var x in texs) if (x != null) Destroy(x);
            Destroy(gameObject);
        }

        private void OnDestroy() { if (Current == this) Current = null; }

        private void Update()
        {
            if (GorillaClock.Frozen) return;
            // One neon sign buzzes on and off now and then.
            float t = GorillaClock.time;
            for (int i = 0; i < flicker.Count; i++)
                if (flicker[i] != null) flicker[i].intensity = (Mathf.PerlinNoise(t * 6f, i * 3.1f) > 0.28f ? 1f : 0.15f) * 2.2f;
        }

        private Material Mat(Color c, float gloss = 0.15f, Color? glow = null, float metal = 0f)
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

        private void Textured(Material m, Texture2D tex, Vector2 tiles)
        {
            m.mainTexture = tex; m.mainTextureScale = tiles;
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tiles); }
        }

        private Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 size, Material m, Vector3 euler = default)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.GetComponent<Renderer>().sharedMaterial = m;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(euler);
            g.transform.localScale = size;
            return g.transform;
        }

        private Light PointLight(Transform parent, Vector3 pos, Color c, float range, float intensity)
        {
            var l = new GameObject("Street light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = pos;
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity;
            return l;
        }

        /// A pattern texture: bricks (rows of staggered blocks with mortar) or cobbles (rounded stones).
        private Texture2D Pattern(bool cobbles, Color stone, Color mortar, int seed)
        {
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[N * N];
            var rnd = new System.Random(seed);
            var shade = new float[64];
            for (int i = 0; i < shade.Length; i++) shade[i] = 0.72f + (float)rnd.NextDouble() * 0.45f;
            int rows = cobbles ? 8 : 8, cols = cobbles ? 8 : 4, rowH = N / rows, w = N / cols;
            for (int y = 0; y < N; y++)
            {
                int row = y / rowH, off = row % 2 == 0 ? 0 : w / 2;
                for (int x = 0; x < N; x++)
                {
                    int bx = (x + off) % N, col = bx / w;
                    float fx = (bx % w) / (float)w - 0.5f, fy = (y % rowH) / (float)rowH - 0.5f;
                    bool gap;
                    if (cobbles) gap = fx * fx * 3.2f + fy * fy * 3.2f > 0.62f; // rounded stones
                    else gap = y % rowH < 3 || bx % w < 3;
                    float n = 0.88f + 0.12f * Mathf.PerlinNoise(x * 0.13f + seed, y * 0.13f);
                    Color c = gap ? mortar : stone * shade[(row * cols + col) % shade.Length] * n;
                    px[y * N + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            texs.Add(tex);
            return tex;
        }

        private void Build()
        {
            var t = transform;
            var cobble = Mat(new Color(0.55f, 0.55f, 0.6f), 0.78f); // wet: shiny under the lamps
            Textured(cobble, Pattern(true, new Color(0.42f, 0.42f, 0.46f), new Color(0.12f, 0.12f, 0.14f), 3), new Vector2(30f, 6f));
            var pavement = Mat(new Color(0.5f, 0.49f, 0.48f), 0.55f);
            var kerb = Mat(new Color(0.38f, 0.37f, 0.36f), 0.4f);
            var black = Mat(new Color(0.03f, 0.03f, 0.035f), 0.5f, null, 0.6f);
            var iron = Mat(new Color(0.08f, 0.08f, 0.09f), 0.35f, null, 0.5f);
            var lampGlass = Mat(new Color(1f, 0.85f, 0.55f), 0.5f, new Color(3.2f, 2.2f, 1.1f));
            var windowLit = Mat(new Color(1f, 0.8f, 0.5f), 0.6f, new Color(1.6f, 1.05f, 0.5f));
            var windowDark = Mat(new Color(0.05f, 0.06f, 0.09f), 0.85f);
            var shopGlow = Mat(new Color(1f, 0.75f, 0.45f), 0.6f, new Color(1.2f, 0.75f, 0.35f));
            var wood = Mat(new Color(0.3f, 0.18f, 0.1f), 0.3f);
            Material[] bricks =
            {
                Brick(new Color(0.5f, 0.22f, 0.14f), 11), Brick(new Color(0.38f, 0.24f, 0.18f), 12),
                Brick(new Color(0.56f, 0.38f, 0.28f), 13), Brick(new Color(0.3f, 0.2f, 0.18f), 14),
            };
            Color[] awn = { new Color(0.55f, 0.08f, 0.08f), new Color(0.08f, 0.3f, 0.15f), new Color(0.12f, 0.15f, 0.4f), new Color(0.5f, 0.32f, 0.05f) };

            // The street, the pavements and the kerbs.
            Part(PrimitiveType.Cube, t, new Vector3(0f, -0.05f, 0f), new Vector3(90f, 0.1f, 9f), cobble);
            foreach (float side in new[] { 1f, -1f })
            {
                Part(PrimitiveType.Cube, t, new Vector3(0f, 0.07f, side * 6f), new Vector3(90f, 0.14f, 3f), pavement);
                Part(PrimitiveType.Cube, t, new Vector3(0f, 0.08f, side * 4.55f), new Vector3(90f, 0.16f, 0.2f), kerb);
            }
            // A manhole with steam rising out of it.
            Part(PrimitiveType.Cylinder, t, new Vector3(-6f, 0.005f, -1.2f), new Vector3(0.9f, 0.01f, 0.9f), iron);
            steam = GorillaStage.Particles(t, Vector3.zero, GorillaStage.Soft(), false);
            steam.transform.localPosition = new Vector3(-6f, 0.05f, -1.2f);
            var sm = steam.main; sm.loop = true; sm.startLifetime = 3f; sm.startSpeed = 0.7f; sm.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            sm.startColor = new Color(0.75f, 0.78f, 0.85f, 0.18f); sm.maxParticles = 60; sm.gravityModifier = -0.04f;
            var se = steam.emission; se.rateOverTime = 9f;
            var ss = steam.shape; ss.shapeType = ParticleSystemShapeType.Circle; ss.radius = 0.35f; ss.rotation = new Vector3(-90f, 0f, 0f);
            steam.Play();

            // Rows of old brick buildings on both sides of the street.
            string[] signs = { "SPEAKEASY", "DINER", "HOTEL", "CLUB 21", "PAWN", "BARBER", "THEATER", "CIGARS" };
            Color[] neon = { new Color(1f, 0.2f, 0.45f), new Color(0.3f, 0.9f, 1f), new Color(1f, 0.75f, 0.2f), new Color(0.5f, 1f, 0.4f) };
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var rnd = new System.Random(21);
            int n = 0;
            foreach (float side in new[] { 1f, -1f })
            {
                float x = -36f;
                while (x < 36f)
                {
                    float w = 6f + (float)rnd.NextDouble() * 4f, h = 8f + (float)rnd.NextDouble() * 10f, d = 8f;
                    float cx = x + w * 0.5f, cz = side * (7.5f + d * 0.5f);
                    var bm = bricks[n % bricks.Length];
                    Part(PrimitiveType.Cube, t, new Vector3(cx, h * 0.5f, cz), new Vector3(w, h, d), bm);
                    float face = side * 7.48f; // the front wall, on the pavement's side
                    // A cornice along the top and a band over the shopfront.
                    Part(PrimitiveType.Cube, t, new Vector3(cx, h - 0.2f, face - side * 0.15f), new Vector3(w + 0.3f, 0.4f, 0.5f), kerb);
                    Part(PrimitiveType.Cube, t, new Vector3(cx, 3.6f, face - side * 0.1f), new Vector3(w, 0.3f, 0.3f), kerb);
                    // Shopfront: a big glowing window, a door, an awning.
                    Part(PrimitiveType.Cube, t, new Vector3(cx - w * 0.12f, 1.55f, face - side * 0.02f), new Vector3(w * 0.55f, 2.2f, 0.06f), n % 3 == 1 ? windowDark : shopGlow);
                    Part(PrimitiveType.Cube, t, new Vector3(cx + w * 0.32f, 1.2f, face - side * 0.03f), new Vector3(1f, 2.3f, 0.08f), wood);
                    var aw = Part(PrimitiveType.Cube, t, new Vector3(cx - w * 0.12f, 3.0f, face - side * 0.7f), new Vector3(w * 0.62f, 0.06f, 1.5f), Mat(awn[n % awn.Length], 0.2f), new Vector3(side * 18f, 0f, 0f));
                    // Rows of windows above, some lit.
                    for (float wy = 5f; wy < h - 1.2f; wy += 2.6f)
                        for (float wx = -w * 0.5f + 1.1f; wx < w * 0.5f - 0.6f; wx += 1.8f)
                            Part(PrimitiveType.Cube, t, new Vector3(cx + wx, wy, face - side * 0.02f), new Vector3(0.9f, 1.4f, 0.05f), rnd.NextDouble() < 0.4 ? windowLit : windowDark);
                    // A fire escape on every other building: landings and a zigzag stair.
                    if (n % 2 == 0 && h > 10f)
                        for (float fy = 4.6f; fy < h - 2f; fy += 2.6f)
                        {
                            Part(PrimitiveType.Cube, t, new Vector3(cx + w * 0.1f, fy, face - side * 0.6f), new Vector3(2.6f, 0.06f, 1.1f), iron);
                            Part(PrimitiveType.Cube, t, new Vector3(cx + w * 0.1f, fy + 0.5f, face - side * 1.13f), new Vector3(2.6f, 0.04f, 0.04f), iron);
                            Part(PrimitiveType.Cube, t, new Vector3(cx + w * 0.1f, fy + 1.3f, face - side * 0.6f), new Vector3(0.06f, 0.06f, 2.9f), iron, new Vector3(-62f * side, 90f, 0f));
                        }
                    // Neon sign sticking out over the pavement.
                    if (font != null && rnd.NextDouble() < 0.75)
                    {
                        Color nc = neon[n % neon.Length];
                        var tm = new GameObject("Neon").AddComponent<TextMesh>();
                        tm.transform.SetParent(t, false);
                        tm.transform.localPosition = new Vector3(cx - w * 0.12f, 4.4f, face - side * 0.05f);
                        tm.transform.localRotation = Quaternion.Euler(0f, side > 0f ? 0f : 180f, 0f);
                        tm.text = signs[n % signs.Length]; tm.font = font; tm.fontSize = 80; tm.characterSize = 0.07f;
                        tm.anchor = TextAnchor.MiddleCenter; tm.fontStyle = FontStyle.Bold; tm.color = nc;
                        GorillaCutSet.DepthTested(tm);
                        var l = PointLight(t, new Vector3(cx - w * 0.12f, 4.4f, face - side * 1.2f), nc, 6f, 2.2f);
                        if (n % 4 == 1) flicker.Add(l);
                    }
                    // A water tower on a high roof.
                    if (h > 15f && n % 3 == 0)
                    {
                        Part(PrimitiveType.Cylinder, t, new Vector3(cx, h + 2.6f, cz), new Vector3(2.6f, 1.4f, 2.6f), wood);
                        Part(PrimitiveType.Cylinder, t, new Vector3(cx, h + 4.3f, cz), new Vector3(2.8f, 0.3f, 2.8f), iron);
                        for (int k = 0; k < 4; k++)
                            Part(PrimitiveType.Cube, t, new Vector3(cx + (k < 2 ? -1f : 1f), h + 0.6f, cz + (k % 2 == 0 ? -1f : 1f)), new Vector3(0.12f, 1.2f, 0.12f), iron);
                    }
                    x += w + 0.05f;
                    n++;
                }
            }

            // Gas lamps along both kerbs (the far one by the middle is the one Jacke takes).
            for (float lx = -28f; lx <= 28f; lx += 9f)
                foreach (float side in new[] { 1f, -1f })
                {
                    bool his = side > 0f && Mathf.Abs(lx - LampX + 0.8f) < 4.6f && Lamp == null;
                    Vector3 at = his ? new Vector3(LampX, 0f, LampZ) : new Vector3(lx, 0f, side * LampZ);
                    var post = MakeLamp(t, at, iron, lampGlass);
                    if (his) Lamp = post;
                }
            if (Lamp == null) Lamp = MakeLamp(t, new Vector3(LampX, 0f, LampZ), iron, lampGlass);

            // The skyline beyond: tall dark towers with a scatter of lit windows, a big moon and a few stars.
            var tower = Mat(new Color(0.05f, 0.055f, 0.08f), 0.2f);
            var far = Mat(new Color(0.9f, 0.75f, 0.45f), 0.2f, new Color(0.9f, 0.6f, 0.3f));
            for (int i = 0; i < 18; i++)
            {
                float tx = -60f + i * 7f + (float)rnd.NextDouble() * 3f, th = 20f + (float)rnd.NextDouble() * 30f, tz = 34f + (float)rnd.NextDouble() * 14f;
                Part(PrimitiveType.Cube, t, new Vector3(tx, th * 0.5f, tz), new Vector3(5f + (float)rnd.NextDouble() * 3f, th, 5f), tower);
                if (i % 4 == 2) Part(PrimitiveType.Cube, t, new Vector3(tx, th + 3f, tz), new Vector3(1.2f, 6f, 1.2f), tower); // a spire
                for (int k = 0; k < 6; k++)
                    Part(PrimitiveType.Cube, t, new Vector3(tx + ((float)rnd.NextDouble() - 0.5f) * 4f, (float)rnd.NextDouble() * th, tz - 2.55f), new Vector3(0.5f, 0.7f, 0.05f), far);
            }
            var moon = Part(PrimitiveType.Sphere, t, new Vector3(-18f, 42f, 70f), Vector3.one * 9f, Mat(new Color(0.95f, 0.93f, 0.85f), 0f, new Color(1.6f, 1.55f, 1.35f)));
            var moonLight = new GameObject("Moonlight").AddComponent<Light>();
            moonLight.transform.SetParent(t, false);
            moonLight.transform.localRotation = Quaternion.Euler(38f, 160f, 0f);
            moonLight.type = LightType.Directional; moonLight.color = new Color(0.55f, 0.62f, 0.9f); moonLight.intensity = 0.45f;
            moonLight.shadows = LightShadows.Soft;

            // The hole (hidden until something comes through it): a jagged dark opening with broken brick round it.
            hole = new GameObject("Hole in the wall").transform;
            hole.SetParent(t, false);
            hole.localPosition = new Vector3(HoleX, HoleY, HoleZ - 0.06f);
            var broken = Mat(new Color(0.42f, 0.2f, 0.13f), 0.1f);
            var hr = new System.Random(4);
            // The opening: one flat, ragged-edged shape in plain unlit black, so it reads as a dark hole into the shop.
            // (v18: overlapping lit plates read as an orange blob; v19: as a grey spiky star.)
            var shape = new Mesh { name = "Hole shape" };
            const int rim = 22;
            var hv = new Vector3[rim + 1]; var ht = new int[rim * 3];
            hv[0] = Vector3.zero;
            for (int i = 0; i < rim; i++)
            {
                float a = i * Mathf.PI * 2f / rim, rr = 1f + ((float)hr.NextDouble() - 0.5f) * 0.28f;
                hv[i + 1] = new Vector3(Mathf.Cos(a) * 1.05f * rr, Mathf.Sin(a) * 1.25f * rr, 0f);
                ht[i * 3] = 0; ht[i * 3 + 1] = 1 + (i + 1) % rim; ht[i * 3 + 2] = 1 + i;
            }
            shape.vertices = hv; shape.triangles = ht; shape.RecalculateBounds();
            var holeBlack = new Material(Shader.Find("Sprites/Default")) { color = Color.black };
            mats.Add(holeBlack);
            var opening = new GameObject("Opening");
            opening.transform.SetParent(hole, false);
            opening.transform.localPosition = new Vector3(0f, 0f, -0.02f);
            opening.AddComponent<MeshFilter>().sharedMesh = shape;
            opening.AddComponent<MeshRenderer>().sharedMaterial = holeBlack;
            // Broken bricks sticking out round the edge.
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f + (float)hr.NextDouble() * 10f;
                Vector3 at = Quaternion.Euler(0f, 0f, a) * new Vector3(1.12f + (float)hr.NextDouble() * 0.12f, 0f, 0f);
                at.y *= 1.18f;
                Part(PrimitiveType.Cube, hole, at + new Vector3(0f, 0f, -0.08f), new Vector3(0.32f, 0.16f, 0.2f), broken, new Vector3(0f, 0f, a + (float)hr.NextDouble() * 40f));
            }
            for (int i = 0; i < 7; i++)
                Part(PrimitiveType.Cube, t, new Vector3(HoleX - 1.2f + (float)hr.NextDouble() * 2.4f, 0.22f, HoleZ - 0.7f - (float)hr.NextDouble() * 0.9f), new Vector3(0.36f, 0.18f, 0.24f), broken, new Vector3((float)hr.NextDouble() * 40f, (float)hr.NextDouble() * 90f, 0f)).gameObject.SetActive(false);
            hole.gameObject.SetActive(false);

            Car = MakeCar(t);
            Car.localPosition = new Vector3(CarX, 0f, CarZ);
            Car.localRotation = Quaternion.identity; // nose toward +X, along the kerb
        }

        /// Smashes the hole open (bricks and dust flying out into the street); pile = the rubble on the pavement.
        public void BlowHole()
        {
            if (hole == null || hole.gameObject.activeSelf) return;
            hole.gameObject.SetActive(true);
            foreach (Transform c in transform) if (c.name == "Cube" && !c.gameObject.activeSelf && c.localPosition.z > HoleZ - 2f && Mathf.Abs(c.localPosition.x - HoleX) < 1.5f) c.gameObject.SetActive(true);
            Vector3 at = transform.TransformPoint(new Vector3(HoleX, HoleY, HoleZ - 0.2f));
            Vector3 outw = -transform.forward;
            for (int i = 0; i < 30; i++)
                GorillaSuperRubble.Throw(at + transform.right * Random.Range(-0.8f, 0.8f) + Vector3.up * Random.Range(-0.6f, 0.6f), Random.Range(0.18f, 0.32f), outw * Random.Range(3f, 7f) + Vector3.up * Random.Range(1f, 4f) + transform.right * Random.Range(-2.5f, 2.5f));
            GorillaSuperFx.Puff(at, new Color(0.5f, 0.42f, 0.36f, 0.6f), 2.2f, 1.2f);
            GorillaSuperFx.Puff(at + outw * 0.8f, new Color(0.45f, 0.4f, 0.36f, 0.5f), 1.6f, 1.4f);
        }

        private Material Brick(Color c, int seed)
        {
            var m = Mat(Color.white, 0.12f);
            Textured(m, Pattern(false, c, new Color(0.18f, 0.16f, 0.15f), seed), new Vector2(3f, 5f));
            return m;
        }

        /// A cast-iron gas lamp: a fluted post, a crossbar and a glowing lantern. Its pivot is at its foot.
        private Transform MakeLamp(Transform parent, Vector3 at, Material iron, Material glass)
        {
            var root = new GameObject("Gas lamp").transform;
            root.SetParent(parent, false);
            root.localPosition = at;
            Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.3f, 0f), new Vector3(0.36f, 0.3f, 0.36f), iron);
            Part(PrimitiveType.Cylinder, root, new Vector3(0f, LampHeight * 0.5f, 0f), new Vector3(0.14f, LampHeight * 0.5f, 0.14f), iron);
            Part(PrimitiveType.Cube, root, new Vector3(0f, LampHeight - 0.45f, 0f), new Vector3(0.7f, 0.05f, 0.05f), iron);
            Part(PrimitiveType.Cube, root, new Vector3(0f, LampHeight + 0.05f, 0f), new Vector3(0.42f, 0.55f, 0.42f), glass);
            Part(PrimitiveType.Cube, root, new Vector3(0f, LampHeight + 0.38f, 0f), new Vector3(0.55f, 0.1f, 0.55f), iron);
            Part(PrimitiveType.Sphere, root, new Vector3(0f, LampHeight + 0.5f, 0f), Vector3.one * 0.16f, iron);
            var l = PointLight(root, new Vector3(0f, LampHeight, 0f), new Color(1f, 0.78f, 0.45f), 11f, 2.4f);
            l.shadows = LightShadows.None;
            return root;
        }

        /// The parked gangster car (nose toward +X): a real model if there is one, else built from shapes: long hood
        /// with a tall chrome grille, a tall black cabin, round headlamps, running boards, spoked whitewall wheels and
        /// a spare on the back. Pivot on the ground under its middle.
        private Transform MakeCar(Transform parent)
        {
            var root = new GameObject("Gangster car").transform;
            root.SetParent(parent, false);
            var model = Resources.Load<GameObject>("Street/GangsterCar");
            if (model != null)
            {
                var m = Instantiate(model, root);
                // Fit it to the car's length, sitting on the ground.
                var rs = m.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    float k = CarLength / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
                    m.transform.localScale *= k;
                    if (b.size.z > b.size.x) m.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    m.transform.position += new Vector3(root.position.x - b.center.x, root.position.y - b.min.y, root.position.z - b.center.z);
                }
                return root;
            }
            // Preston's Hyper3D car (12-28, ArenaModels/gangster-car: 40k faces, its nose along +Z, so turned 90 to +X),
            // sized by its length (the model is 0.374 as tall as it is long).
            var glb = GorillaGlb.Place(root, "gangster-car", Vector3.zero, CarLength * 0.374f, 90f, shadows: true);
            if (glb != null) return root;
            var paint = Mat(new Color(0.04f, 0.04f, 0.05f), 0.9f, null, 0.4f);
            var chrome = Mat(new Color(0.85f, 0.85f, 0.88f), 0.95f, null, 1f);
            var glass = Mat(new Color(0.08f, 0.1f, 0.14f), 0.95f);
            var tyre = Mat(new Color(0.03f, 0.03f, 0.03f), 0.2f);
            var white = Mat(new Color(0.92f, 0.92f, 0.9f), 0.3f);
            var lamp = Mat(new Color(1f, 0.95f, 0.8f), 0.5f, new Color(1.6f, 1.5f, 1.1f));
            // Body: chassis, long hood, tall cabin with a roof, boot.
            Part(PrimitiveType.Cube, root, new Vector3(0f, 0.62f, 0f), new Vector3(4.4f, 0.32f, 1.6f), paint);
            Part(PrimitiveType.Cube, root, new Vector3(1.25f, 0.95f, 0f), new Vector3(1.9f, 0.5f, 1.15f), paint);         // hood
            Part(PrimitiveType.Cube, root, new Vector3(-0.55f, 1.25f, 0f), new Vector3(1.9f, 1.1f, 1.5f), paint);         // cabin
            Part(PrimitiveType.Cube, root, new Vector3(-0.55f, 1.84f, 0f), new Vector3(2.0f, 0.08f, 1.58f), paint);       // roof
            Part(PrimitiveType.Cube, root, new Vector3(-1.85f, 0.95f, 0f), new Vector3(0.8f, 0.55f, 1.45f), paint);       // boot
            // Windows (dark glass) on both sides and front.
            foreach (float side in new[] { 1f, -1f })
            {
                Part(PrimitiveType.Cube, root, new Vector3(-0.2f, 1.38f, side * 0.755f), new Vector3(0.8f, 0.55f, 0.02f), glass);
                Part(PrimitiveType.Cube, root, new Vector3(-1.05f, 1.38f, side * 0.755f), new Vector3(0.7f, 0.55f, 0.02f), glass);
                // Running board and the front wing curving down over the wheel.
                Part(PrimitiveType.Cube, root, new Vector3(0f, 0.42f, side * 0.98f), new Vector3(2.4f, 0.06f, 0.36f), paint);
                Part(PrimitiveType.Cube, root, new Vector3(1.55f, 0.72f, side * 0.86f), new Vector3(1.1f, 0.12f, 0.5f), paint, new Vector3(0f, 0f, -14f));
                Part(PrimitiveType.Cube, root, new Vector3(-1.55f, 0.72f, side * 0.86f), new Vector3(1.0f, 0.12f, 0.5f), paint, new Vector3(0f, 0f, 14f));
                // Headlamp on a stalk, chrome ring.
                Part(PrimitiveType.Cylinder, root, new Vector3(2.15f, 1.02f, side * 0.62f), new Vector3(0.32f, 0.07f, 0.32f), chrome, new Vector3(0f, 0f, 90f));
                Part(PrimitiveType.Cylinder, root, new Vector3(2.2f, 1.02f, side * 0.62f), new Vector3(0.26f, 0.02f, 0.26f), lamp, new Vector3(0f, 0f, 90f));
            }
            Part(PrimitiveType.Cube, root, new Vector3(0.38f, 1.38f, 0f), new Vector3(0.02f, 0.5f, 1.35f), glass); // windscreen
            // The tall chrome grille, the bumpers.
            Part(PrimitiveType.Cube, root, new Vector3(2.22f, 0.95f, 0f), new Vector3(0.08f, 0.62f, 0.8f), chrome);
            Part(PrimitiveType.Cube, root, new Vector3(2.4f, 0.48f, 0f), new Vector3(0.1f, 0.12f, 1.8f), chrome);
            Part(PrimitiveType.Cube, root, new Vector3(-2.3f, 0.48f, 0f), new Vector3(0.1f, 0.12f, 1.8f), chrome);
            // Spoked whitewall wheels and a spare on the back.
            foreach (float wx in new[] { 1.45f, -1.45f })
                foreach (float side in new[] { 1f, -1f })
                {
                    var wheel = new GameObject("Wheel").transform;
                    wheel.SetParent(root, false);
                    wheel.localPosition = new Vector3(wx, 0.42f, side * 0.78f);
                    Part(PrimitiveType.Cylinder, wheel, Vector3.zero, new Vector3(0.84f, 0.1f, 0.84f), tyre, new Vector3(90f, 0f, 0f));
                    Part(PrimitiveType.Cylinder, wheel, new Vector3(0f, 0f, side * 0.05f), new Vector3(0.6f, 0.02f, 0.6f), white, new Vector3(90f, 0f, 0f));
                    for (int k = 0; k < 6; k++)
                        Part(PrimitiveType.Cube, wheel, new Vector3(0f, 0f, side * 0.07f), new Vector3(0.04f, 0.5f, 0.03f), chrome, new Vector3(0f, 0f, k * 30f));
                    CarWheels.Add(wheel);
                }
            Part(PrimitiveType.Cylinder, root, new Vector3(-2.45f, 0.95f, 0f), new Vector3(0.7f, 0.08f, 0.7f), tyre, new Vector3(0f, 0f, 90f));
            return root;
        }
    }
}
