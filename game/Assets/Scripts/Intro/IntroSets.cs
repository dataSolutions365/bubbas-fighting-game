using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Intro
{
    /// The intro's sets: each is one of Preston's painted stage backdrops (Resources/Backdrops) far behind
    /// the fighters, with a real 3D floor under them that matches the picture's floor and fades into it,
    /// lights that match the picture's light, and weather: rain, splashes and mist in the alley, embers and
    /// lava glow at the volcano, falling petals at the moonlit shrine, sunlit dust in the jungle temple,
    /// sparks and dust in the fight pit. Wet floors get a real mirror reflection.
    ///
    /// The backdrop follows the camera's direction (it stays a vertical wall in front of the camera, its
    /// horizon at the camera's eye level) and slides a little as the camera turns, like a distant view.
    public class IntroSets : MonoBehaviour
    {
        public enum Kind { Alley, Volcano, Shrine, Temple, Pit, Factory, Castle }
        public const int FloorLayer = 30;
        private const float FloorSolid = 7f, FloorFade = 13f;

        public class Look
        {
            public string picture;
            public float horizon;        // where the horizon is in the picture, from the bottom (0 to 1)
            public Color floor;          // floor colour
            public int style;            // 0 asphalt, 1 lava rock, 2 stone tiles, 3 mossy stone, 4 concrete
            public float wet;            // how wet and shiny (0 to 1)
            public Color rimA, rimB, key, fill;
            public Color ambSky, ambEq, ambGround, sky;
            public Color fog; public float fogDensity;
            public Color tint = Color.white;
            /// Wet floors: how glossy the puddles are, how much sky glare and sky light they pick up (0 to 1)
            /// and how strong the mirror image is.
            public float gloss = 0.95f, envLight = 1f, reflection = 1.1f;
        }

        public static readonly Dictionary<Kind, Look> Looks = new Dictionary<Kind, Look>
        {
            [Kind.Alley] = new Look
            {
                picture = "alley", horizon = 0.52f, floor = new Color(0.075f, 0.07f, 0.09f), style = 0, wet = 1f, gloss = 0.78f, envLight = 0.25f, reflection = 0.8f,
                rimA = new Color(1f, 0.3f, 0.75f), rimB = new Color(0.3f, 0.7f, 1f), key = new Color(0.65f, 0.72f, 1f), fill = new Color(0.4f, 0.3f, 0.6f),
                ambSky = new Color(0.16f, 0.15f, 0.26f), ambEq = new Color(0.12f, 0.1f, 0.18f), ambGround = new Color(0.05f, 0.05f, 0.08f), sky = new Color(0.05f, 0.05f, 0.08f),
                fog = new Color(0.08f, 0.065f, 0.11f), fogDensity = 0.015f,
            },
            [Kind.Volcano] = new Look
            {
                picture = "volcano", horizon = 0.6f, floor = new Color(0.14f, 0.12f, 0.11f), style = 1, wet = 0f,
                rimA = new Color(1f, 0.45f, 0.12f), rimB = new Color(1f, 0.18f, 0.05f), key = new Color(1f, 0.75f, 0.6f), fill = new Color(0.6f, 0.2f, 0.1f),
                ambSky = new Color(0.3f, 0.14f, 0.1f), ambEq = new Color(0.22f, 0.1f, 0.07f), ambGround = new Color(0.12f, 0.05f, 0.03f), sky = new Color(0.2f, 0.07f, 0.04f),
                fog = new Color(0.3f, 0.13f, 0.08f), fogDensity = 0.015f,
            },
            [Kind.Shrine] = new Look
            {
                picture = "shrine", horizon = 0.34f, floor = new Color(0.26f, 0.27f, 0.3f), style = 2, wet = 0.55f,
                rimA = new Color(0.72f, 0.82f, 1f), rimB = new Color(1f, 0.62f, 0.3f), key = new Color(0.58f, 0.68f, 0.95f), fill = new Color(0.4f, 0.35f, 0.5f),
                ambSky = new Color(0.16f, 0.2f, 0.32f), ambEq = new Color(0.12f, 0.14f, 0.22f), ambGround = new Color(0.06f, 0.06f, 0.09f), sky = new Color(0.07f, 0.09f, 0.17f),
                fog = new Color(0.16f, 0.2f, 0.3f), fogDensity = 0.015f,
            },
            [Kind.Temple] = new Look
            {
                picture = "jungle_temple", horizon = 0.4f, floor = new Color(0.34f, 0.31f, 0.24f), style = 3, wet = 0f,
                rimA = new Color(1f, 0.76f, 0.42f), rimB = new Color(1f, 0.6f, 0.32f), key = new Color(1f, 0.82f, 0.6f), fill = new Color(0.45f, 0.55f, 0.35f),
                ambSky = new Color(0.4f, 0.38f, 0.3f), ambEq = new Color(0.3f, 0.28f, 0.2f), ambGround = new Color(0.14f, 0.13f, 0.09f), sky = new Color(0.5f, 0.42f, 0.3f),
                fog = new Color(0.36f, 0.31f, 0.22f), fogDensity = 0.005f, // (0.012 of a pale tan fog turned wide shots milky)
            },
            [Kind.Pit] = new Look
            {
                picture = "fight_pit", horizon = 0.38f, floor = new Color(0.27f, 0.25f, 0.22f), style = 4, wet = 0.1f,
                rimA = new Color(1f, 0.86f, 0.62f), rimB = new Color(0.6f, 0.7f, 0.95f), key = new Color(1f, 0.88f, 0.7f), fill = new Color(0.35f, 0.33f, 0.3f),
                ambSky = new Color(0.2f, 0.19f, 0.17f), ambEq = new Color(0.15f, 0.14f, 0.12f), ambGround = new Color(0.07f, 0.065f, 0.06f), sky = new Color(0.09f, 0.08f, 0.07f),
                fog = new Color(0.14f, 0.13f, 0.12f), fogDensity = 0.018f,
            },
            // Metal Zinc's robot factory: cold steel, red warning lights and purple strips, a wet concrete floor.
            [Kind.Factory] = new Look
            {
                picture = "robot_factory", horizon = 0.38f, floor = new Color(0.13f, 0.135f, 0.15f), style = 4, wet = 0.6f, gloss = 0.85f, envLight = 0.4f, reflection = 0.9f,
                rimA = new Color(1f, 0.22f, 0.18f), rimB = new Color(0.6f, 0.4f, 1f), key = new Color(0.75f, 0.82f, 1f), fill = new Color(0.3f, 0.3f, 0.45f),
                ambSky = new Color(0.16f, 0.17f, 0.22f), ambEq = new Color(0.12f, 0.12f, 0.16f), ambGround = new Color(0.05f, 0.05f, 0.06f), sky = new Color(0.06f, 0.06f, 0.08f),
                fog = new Color(0.09f, 0.09f, 0.12f), fogDensity = 0.012f,
            },
            // Sir Aurelius's castle tournament: low golden sun, packed dirt and straw.
            [Kind.Castle] = new Look
            {
                picture = "castle_tournament", horizon = 0.45f, floor = new Color(0.36f, 0.28f, 0.18f), style = 4, wet = 0f,
                rimA = new Color(1f, 0.8f, 0.5f), rimB = new Color(0.65f, 0.72f, 1f), key = new Color(1f, 0.88f, 0.68f), fill = new Color(0.5f, 0.45f, 0.38f),
                ambSky = new Color(0.26f, 0.26f, 0.3f), ambEq = new Color(0.22f, 0.19f, 0.15f), ambGround = new Color(0.1f, 0.08f, 0.05f), sky = new Color(0.4f, 0.36f, 0.3f),
                fog = new Color(0.3f, 0.27f, 0.22f), fogDensity = 0.0015f,
                tint = new Color(0.74f, 0.71f, 0.68f), // the sunny picture is far brighter than the other sets: toned down so it isn't milky
            },
        };

        public Kind Current { get; private set; }
        public Look Now => Looks[Current];

        private Camera main;
        private GameObject backdrop;
        private Material backdropMat;
        private readonly Dictionary<Kind, Texture2D> pictures = new Dictionary<Kind, Texture2D>();
        private readonly Dictionary<Kind, (Material solid, Material fade)> floors = new Dictionary<Kind, (Material, Material)>();
        private MeshRenderer floorSolid, floorFade;
        private readonly Dictionary<Kind, GameObject> extras = new Dictionary<Kind, GameObject>();
        private readonly Dictionary<Kind, List<(Light light, float power)>> practicals = new Dictionary<Kind, List<(Light, float)>>();
        private Camera reflCam;
        private RenderTexture reflRT;
        private bool rendering;
        private float level = 1f;
        private ParticleSystem rain, splash;
        private Light lavaGlow;

        public static IntroSets Build(Camera main, int reflWidth, int reflHeight)
        {
            var s = new GameObject("Intro sets").AddComponent<IntroSets>();
            s.main = main;
            s.BuildAll(reflWidth, reflHeight);
            return s;
        }

        /// Switches to a set: picture, floor, lights, weather, fog.
        public void Use(Kind kind)
        {
            Current = kind;
            var look = Looks[kind];
            backdropMat.mainTexture = pictures[kind];
            backdropMat.SetColor("_Tint", look.tint);
            floorSolid.sharedMaterial = floors[kind].solid;
            floorFade.sharedMaterial = floors[kind].fade;
            foreach (var kv in extras) kv.Value.SetActive(kv.Key == kind);
            RenderSettings.fog = look.fogDensity > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = look.fog;
            RenderSettings.fogDensity = look.fogDensity;
            main.backgroundColor = look.sky;
            main.clearFlags = CameraClearFlags.SolidColor;
            SetLevel(1f);
        }

        /// Turns the drifting mist of the current set on or off (off for very low close-ups, where it reads as smoke blobs).
        public void Mist(bool on)
        {
            foreach (var kv in extras)
                foreach (var ps in kv.Value.GetComponentsInChildren<ParticleSystem>(true))
                    if (ps.name == "Mist") ps.GetComponent<ParticleSystemRenderer>().enabled = on;
        }

        /// How lit the set is (0 = dark, 1 = full): the picture and the set's own lights.
        public void SetLevel(float k)
        {
            level = k;
            backdropMat.SetFloat("_Exposure", Mathf.Lerp(0.04f, 1f, k));
            foreach (var kv in practicals)
                foreach (var (l, p) in kv.Value) if (l != null) l.intensity = p * k;
        }

        public void Tick(float time)
        {
            if (main == null) return;
            PlaceBackdrop();
            Vector3 c = main.transform.position, fwd = main.transform.forward;
            fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            if (rain != null) rain.transform.position = c + fwd * 6f + Vector3.up * 7f;
            if (splash != null) splash.transform.position = new Vector3(c.x + fwd.x * 5f, 0.02f, c.z + fwd.z * 5f);
            floors[Current].solid.SetFloat("_RainTime", time);
            floors[Current].fade.SetFloat("_RainTime", time);
            if (lavaGlow != null && Current == Kind.Volcano)
                lavaGlow.intensity = 3.2f * level * (0.85f + 0.15f * Mathf.PerlinNoise(time * 3f, 0.5f));
        }

        /// The picture: a tall wall straight ahead of the camera, its horizon at eye level, big enough to fill the view.
        private void PlaceBackdrop()
        {
            var look = Now;
            Vector3 cpos = main.transform.position;
            Vector3 fwd = main.transform.forward;
            float pitch = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 flat = new Vector3(fwd.x, 0f, fwd.z);
            flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.forward;
            float yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            float flatDist = new Vector2(cpos.x, cpos.z).magnitude;
            float d = Mathf.Max(24f, flatDist + FloorFade + 4f);
            float vfov = main.fieldOfView, hfov = Camera.VerticalToHorizontalFieldOfView(vfov, Mathf.Max(1f, main.aspect));
            float down = d * Mathf.Tan(Mathf.Clamp(vfov * 0.5f - pitch, 1f, 85f) * Mathf.Deg2Rad);
            float up = d * Mathf.Tan(Mathf.Clamp(vfov * 0.5f + pitch, 1f, 85f) * Mathf.Deg2Rad);
            const float window = 0.84f; // how much of the picture's width is shown; the rest is room to slide
            float h = Mathf.Max(down / Mathf.Max(0.05f, look.horizon), up / Mathf.Max(0.05f, 1f - look.horizon)) * 1.12f;
            float wNeed = 2f * d * Mathf.Tan(hfov * 0.5f * Mathf.Deg2Rad) * 1.08f;
            float w = h * (16f / 9f) * window;
            if (w < wNeed) { h *= wNeed / w; w = wNeed; }
            backdrop.transform.position = new Vector3(cpos.x, cpos.y, cpos.z) + flat * d + Vector3.up * (h * (0.5f - look.horizon));
            backdrop.transform.rotation = Quaternion.LookRotation(flat);
            backdrop.transform.localScale = new Vector3(w, h, 1f);
            // Turning the camera slides the picture across, as a far view would.
            float u0 = Mathf.Clamp((1f - window) * 0.5f + Mathf.DeltaAngle(0f, yaw) / 70f * window, 0f, 1f - window);
            backdropMat.mainTextureScale = new Vector2(window, 1f);
            backdropMat.mainTextureOffset = new Vector2(u0, 0f);
        }

        // ------------------------------------------------------------------ building

        private void BuildAll(int rw, int rh)
        {
            foreach (Kind k in System.Enum.GetValues(typeof(Kind)))
            {
                var tex = Resources.Load<Texture2D>("Backdrops/" + Looks[k].picture);
                if (tex == null) Debug.LogWarning("Intro: backdrop picture missing: " + Looks[k].picture);
                pictures[k] = tex;
                practicals[k] = new List<(Light, float)>();
                var go = new GameObject("Set extras " + k);
                go.transform.SetParent(transform, false);
                extras[k] = go;
            }

            backdropMat = new Material(Resources.Load<Shader>("IntroFx/IntroBackdrop"));
            backdrop = GameObject.CreatePrimitive(PrimitiveType.Quad);
            backdrop.name = "Backdrop";
            Destroy(backdrop.GetComponent<Collider>());
            backdrop.transform.SetParent(transform, false);
            var br = backdrop.GetComponent<MeshRenderer>();
            br.sharedMaterial = backdropMat;
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            br.receiveShadows = false;

            reflRT = new RenderTexture(rw, rh, 24, RenderTextureFormat.DefaultHDR) { antiAliasing = 2, name = "Intro floor reflection" };
            reflCam = new GameObject("Intro reflection camera").AddComponent<Camera>();
            reflCam.transform.SetParent(transform, false);
            reflCam.enabled = false;

            var solidShader = Resources.Load<Shader>("IntroFx/IntroWetFloor");
            var fadeShader = Resources.Load<Shader>("IntroFx/IntroWetFloorFade");
            foreach (Kind k in System.Enum.GetValues(typeof(Kind)))
            {
                var look = Looks[k];
                var (albedo, normal, glow) = FloorTextures(look.style, look.floor, look.wet);
                Material Make(Shader sh)
                {
                    var m = new Material(sh);
                    m.mainTexture = albedo;
                    m.mainTextureScale = Vector2.one / 4f; // the floor's UVs are in metres: one texture every 4 m
                    m.SetTexture("_BumpMap", normal);
                    m.SetTextureScale("_BumpMap", m.mainTextureScale);
                    m.SetTexture("_ReflTex", reflRT);
                    m.SetFloat("_ReflStrength", look.wet > 0f ? look.reflection * look.wet : 0f);
                    m.SetFloat("_Gloss", look.gloss);
                    m.SetFloat("_EnvLight", look.envLight);
                    if (glow != null) { m.SetTexture("_EmissionMap", glow); m.SetColor("_EmissionColor", new Color(1f, 0.38f, 0.08f) * 2.2f); }
                    m.SetVector("_Fade", new Vector4(FloorSolid, FloorFade, 0f, 0f));
                    return m;
                }
                floors[k] = (Make(solidShader), Make(fadeShader));
            }
            floorSolid = FloorMesh("Floor", DiskMesh(FloorSolid, 96));
            floorFade = FloorMesh("Floor edge", RingMesh(FloorSolid, FloorFade, 96));
            floorFade.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            floorFade.receiveShadows = false;

            BuildAlley();
            BuildVolcano();
            BuildShrine();
            BuildTemple();
            BuildPit();
            BuildFactory();
            BuildCastle();
            Camera.onPreCull += BeforeCull;
            Use(Kind.Alley);
        }

        private void OnDestroy()
        {
            Camera.onPreCull -= BeforeCull;
            if (reflRT != null) reflRT.Release();
        }

        private MeshRenderer FloorMesh(string name, Mesh mesh)
        {
            var go = new GameObject(name) { layer = FloorLayer };
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            return go.AddComponent<MeshRenderer>();
        }

        private static Mesh DiskMesh(float r, int seg)
        {
            var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { Vector2.zero }; var tri = new List<int>();
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                v.Add(p); uv.Add(new Vector2(p.x, p.z));
                tri.AddRange(new[] { 0, 1 + (i + 1) % seg, 1 + i });
            }
            return Finish(v, uv, tri);
        }

        private static Mesh RingMesh(float r0, float r1, int seg)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * r0); uv.Add(new Vector2(d.x * r0, d.z * r0));
                v.Add(d * r1); uv.Add(new Vector2(d.x * r1, d.z * r1));
                int j = (i + 1) % seg;
                tri.AddRange(new[] { i * 2, j * 2 + 1, i * 2 + 1, i * 2, j * 2, j * 2 + 1 });
            }
            return Finish(v, uv, tri);
        }

        private static Mesh Finish(List<Vector3> v, List<Vector2> uv, List<int> tri)
        {
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            var n = new Vector3[v.Count]; var t = new Vector4[v.Count];
            for (int i = 0; i < v.Count; i++) { n[i] = Vector3.up; t[i] = new Vector4(1f, 0f, 0f, -1f); }
            m.normals = n; m.tangents = t;
            m.RecalculateBounds();
            return m;
        }

        /// Floor textures (4 m square, tiling): colour with wetness in alpha, a normal map, and for lava rock the glowing cracks.
        private static (Texture2D albedo, Texture2D normal, Texture2D glow) FloorTextures(int style, Color tint, float wetness)
        {
            const int size = 1024;
            var height = new float[size * size];
            var col = new Color[size * size];
            var glowPx = style == 1 ? new Color[size * size] : null;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float n = Fbm(u * 24f, v * 24f) * 0.6f + Fbm(u * 90f + 5f, v * 90f) * 0.4f;
                    float hgt = n * 0.3f, tone = Mathf.Lerp(0.8f, 1.15f, n), grout = 0f;
                    Color c = tint;
                    if (style == 2 || style == 3)
                    {
                        // Square slabs, rows offset, each a slightly different shade.
                        const float tiles = 6f;
                        float rowF = v * tiles; int row = Mathf.FloorToInt(rowF);
                        float colF = u * tiles + (row % 2) * 0.5f; int cl = Mathf.FloorToInt(colF);
                        float edge = Mathf.Min(Mathf.Min(colF - cl, 1f - (colF - cl)), Mathf.Min(rowF - row, 1f - (rowF - row))) / tiles;
                        grout = Mathf.Clamp01(1f - edge / 0.0035f);
                        hgt += Mathf.Clamp01(edge / 0.01f) * 0.6f - grout * 0.4f;
                        tone *= Mathf.Lerp(0.82f, 1.12f, Mathf.PerlinNoise(cl * 3.3f + 0.5f, row * 5.1f + 0.5f));
                        if (style == 3)
                        {
                            float moss = Mathf.Clamp01(grout * 1.4f + (Fbm(u * 10f + 3f, v * 10f) - 0.55f) * 2.5f);
                            c = Color.Lerp(c, new Color(0.22f, 0.3f, 0.12f), moss * 0.75f);
                        }
                        c = Color.Lerp(c * tone, c * 0.35f, grout);
                    }
                    else if (style == 1)
                    {
                        // Cracked black rock, lava glowing in the cracks.
                        float crack = Cracks(u, v);
                        hgt += (1f - crack) * 0.5f;
                        c = Color.Lerp(c * tone, new Color(0.05f, 0.03f, 0.02f), crack);
                        float hot = crack * Mathf.Clamp01(Fbm(u * 6f + 9f, v * 6f) * 1.6f - 0.35f);
                        glowPx[y * size + x] = new Color(hot, hot * 0.8f, hot * 0.6f, 1f);
                    }
                    else if (style == 4)
                    {
                        // Concrete with stains and the odd hairline crack.
                        float stain = Mathf.Clamp01((Fbm(u * 5f + 1f, v * 5f) - 0.5f) * 3f);
                        float crack = Cracks(u * 0.7f + 0.3f, v * 0.7f) * 0.6f;
                        c = Color.Lerp(c * tone, c * 0.55f, Mathf.Max(stain * 0.6f, crack));
                        hgt -= crack * 0.3f;
                    }
                    else
                    {
                        // Asphalt: fine grit and darker patches.
                        float grit = Mathf.PerlinNoise(u * 400f, v * 400f);
                        c = c * tone * Mathf.Lerp(0.85f, 1.1f, grit);
                        hgt += grit * 0.15f;
                    }
                    float pud = Fbm(u * 3.2f + 11f, v * 3.2f + 2f);
                    float wet = wetness * Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, (pud - 0.45f) / 0.15f) + grout * 0.6f + 0.25f);
                    c.a = Mathf.Clamp01(wet);
                    col[y * size + x] = c;
                    height[y * size + x] = hgt;
                }
            }
            var albedo = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 16 };
            albedo.SetPixels(col); albedo.Apply();
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float hx = height[y * size + (x + 1) % size] - height[y * size + (x + size - 1) % size];
                    float hy = height[((y + 1) % size) * size + x] - height[((y + size - 1) % size) * size + x];
                    var nrm = new Vector3(-hx * 5f, -hy * 5f, 1f).normalized;
                    col[y * size + x] = new Color(nrm.x * 0.5f + 0.5f, nrm.y * 0.5f + 0.5f, 1f, 1f);
                }
            }
            var normal = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 16 };
            normal.SetPixels(col); normal.Apply();
            Texture2D glow = null;
            if (glowPx != null)
            {
                glow = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
                glow.SetPixels(glowPx); glow.Apply();
            }
            return (albedo, normal, glow);
        }

        /// Tiling fractal noise (period 1 in u and v for whole-number frequencies is not needed: the floor is big).
        private static float Fbm(float x, float y) =>
            Mathf.PerlinNoise(x, y) * 0.55f + Mathf.PerlinNoise(x * 2.03f + 17f, y * 2.03f) * 0.3f + Mathf.PerlinNoise(x * 4.1f, y * 4.1f + 31f) * 0.15f;

        /// Thin dark lines where cell borders of warped noise meet (cracks), 0 to 1.
        private static float Cracks(float u, float v)
        {
            float a = Mathf.Abs(Mathf.PerlinNoise(u * 9f + 2f, v * 9f) - 0.5f);
            float b = Mathf.Abs(Mathf.PerlinNoise(u * 17f, v * 17f + 5f) - 0.5f);
            return Mathf.Max(Mathf.Clamp01(1f - a * 55f), Mathf.Clamp01(1f - b * 70f) * 0.7f);
        }

        /// Renders the scene upside down under the floor, for wet floors' mirror image.
        private void BeforeCull(Camera c)
        {
            if (rendering || c != main || reflCam == null || Now.wet <= 0f) return;
            rendering = true;
            reflCam.CopyFrom(main);
            reflCam.enabled = false;
            reflCam.targetTexture = reflRT;
            reflCam.depthTextureMode = DepthTextureMode.None;
            reflCam.cullingMask = main.cullingMask & ~(1 << FloorLayer) & ~(1 << IntroOverlay.Layer);
            reflCam.clearFlags = CameraClearFlags.SolidColor;
            reflCam.backgroundColor = Color.black;
            var r = Reflection(new Vector4(0f, 1f, 0f, 0f));
            reflCam.transform.position = r.MultiplyPoint(main.transform.position);
            var e = main.transform.eulerAngles;
            reflCam.transform.eulerAngles = new Vector3(-e.x, e.y, e.z);
            reflCam.worldToCameraMatrix = main.worldToCameraMatrix * r;
            Vector3 cp = reflCam.worldToCameraMatrix.MultiplyPoint(Vector3.up * 0.01f), cn = reflCam.worldToCameraMatrix.MultiplyVector(Vector3.up).normalized;
            reflCam.projectionMatrix = main.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));
            // The backdrop is not mirrored (it's a picture, and its own floor already has reflections).
            bool showWas = backdrop.activeSelf;
            backdrop.SetActive(false);
            GL.invertCulling = true;
            reflCam.Render();
            GL.invertCulling = false;
            backdrop.SetActive(showWas);
            rendering = false;
        }

        private static Matrix4x4 Reflection(Vector4 p)
        {
            var m = Matrix4x4.identity;
            m.m00 = 1f - 2f * p.x * p.x; m.m01 = -2f * p.x * p.y; m.m02 = -2f * p.x * p.z; m.m03 = -2f * p.w * p.x;
            m.m10 = -2f * p.y * p.x; m.m11 = 1f - 2f * p.y * p.y; m.m12 = -2f * p.y * p.z; m.m13 = -2f * p.w * p.y;
            m.m20 = -2f * p.z * p.x; m.m21 = -2f * p.z * p.y; m.m22 = 1f - 2f * p.z * p.z; m.m23 = -2f * p.w * p.z;
            return m;
        }

        // ------------------------------------------------------------------ each set's lights and weather

        private Light Practical(Kind k, LightType type, Vector3 pos, Vector3 look, Color c, float intensity, float range, bool shadows = false)
        {
            var l = new GameObject("Set light").AddComponent<Light>();
            l.transform.SetParent(extras[k].transform, false);
            l.transform.position = pos;
            if (look != pos) l.transform.rotation = Quaternion.LookRotation(look - pos);
            l.type = type; l.color = c; l.intensity = intensity; l.range = range; l.spotAngle = 60f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            practicals[k].Add((l, intensity));
            return l;
        }

        private static ParticleSystem Particles(Transform parent, string name, Texture2D tex, bool additive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = new Material(Shader.Find(additive ? "Legacy Shaders/Particles/Additive" : "Legacy Shaders/Particles/Alpha Blended")) { mainTexture = tex };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        private static void Begin(ParticleSystem ps, float prewarm)
        {
            ps.Play();
            if (prewarm > 0f) { ps.Simulate(prewarm, true, true); ps.Play(); }
        }

        private ParticleSystem Haze(Kind k, Color c, float height, float rate)
        {
            var ps = Particles(extras[k].transform, "Mist", CloudTexture(), false);
            ps.transform.localPosition = Vector3.up * height;
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(14f, 22f);
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(3f, 6.5f);
            m.startColor = c;
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.maxParticles = 300;
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.08f, 0.22f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0.02f); vel.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26f, 0.6f, 26f);
            var em = ps.emission; em.rateOverTime = rate;
            ps.GetComponent<ParticleSystemRenderer>().maxParticleSize = 4f;
            Begin(ps, 20f);
            return ps;
        }

        /// Small specks floating in the light: dust, embers, sparks.
        private ParticleSystem Motes(Kind k, Color a, Color b, float size, float rise, float rate, bool additive)
        {
            var ps = Particles(extras[k].transform, "Motes", Bubba.Gorilla.GorillaStage.Soft(), additive);
            ps.transform.localPosition = Vector3.up * 1.6f;
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.15f);
            m.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            m.startColor = new ParticleSystem.MinMaxGradient(a, b);
            m.maxParticles = 800;
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.15f); vel.y = new ParticleSystem.MinMaxCurve(rise * 0.4f, rise); vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(10f, 3.2f, 8f);
            var em = ps.emission; em.rateOverTime = rate;
            Begin(ps, 5f);
            return ps;
        }

        private void BuildAlley()
        {
            var k = Kind.Alley;
            // Neon spill from the signs up the alley: pink on one side, blue on the other.
            Practical(k, LightType.Point, new Vector3(-4.5f, 3.2f, 6f), Vector3.zero, new Color(1f, 0.25f, 0.7f), 3.2f, 11f);
            Practical(k, LightType.Point, new Vector3(4.5f, 3.4f, 7f), Vector3.zero, new Color(0.25f, 0.55f, 1f), 3.2f, 11f);
            Practical(k, LightType.Spot, new Vector3(0.5f, 6.5f, 4f), Vector3.zero, new Color(0.85f, 0.9f, 1f), 1.6f, 16f, true);

            var soft = Bubba.Gorilla.GorillaStage.Soft();
            rain = Particles(extras[k].transform, "Rain", soft, false);
            var m = rain.main;
            m.startLifetime = 1.15f; m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.02f);
            m.startColor = new Color(0.75f, 0.8f, 1f, 0.35f);
            m.maxParticles = 20000;
            var vel = rain.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.6f, -0.4f); vel.y = new ParticleSystem.MinMaxCurve(-15f, -13f); vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.35f);
            var sh = rain.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(22f, 0.5f, 20f);
            var em = rain.emission; em.rateOverTime = 10000f;
            var r = rain.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.032f; r.lengthScale = 1f;
            Begin(rain, 1.5f);

            splash = Particles(extras[k].transform, "Splashes", soft, false);
            var sm = splash.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
            sm.startColor = new Color(0.8f, 0.85f, 1f, 0.55f);
            sm.gravityModifier = 0.9f;
            sm.maxParticles = 6000;
            var ssh = splash.shape; ssh.shapeType = ParticleSystemShapeType.Box; ssh.scale = new Vector3(14f, 12f, 0f);
            ssh.rotation = new Vector3(-90f, 0f, 0f); ssh.randomDirectionAmount = 0.5f;
            var sem = splash.emission; sem.rateOverTime = 900f;
            Begin(splash, 0f);
            Haze(k, new Color(0.55f, 0.5f, 0.7f, 0.035f), 0.4f, 14f);
        }

        private void BuildVolcano()
        {
            var k = Kind.Volcano;
            lavaGlow = Practical(k, LightType.Point, new Vector3(0.5f, 0.4f, 3.5f), Vector3.zero, new Color(1f, 0.38f, 0.08f), 3.2f, 9f);
            Practical(k, LightType.Point, new Vector3(-5f, 1f, 5f), Vector3.zero, new Color(1f, 0.3f, 0.05f), 2.2f, 9f);
            Practical(k, LightType.Directional, new Vector3(0f, 10f, 10f), Vector3.zero, new Color(1f, 0.5f, 0.3f), 0.35f, 1f, true);
            Motes(k, new Color(1f, 0.55f, 0.1f, 1f), new Color(1f, 0.8f, 0.3f, 1f), 0.05f, 0.9f, 60f, true);
            Haze(k, new Color(0.35f, 0.25f, 0.22f, 0.05f), 0.6f, 12f);
        }

        private void BuildShrine()
        {
            var k = Kind.Shrine;
            Practical(k, LightType.Directional, new Vector3(0f, 10f, 10f), Vector3.zero, new Color(0.6f, 0.7f, 1f), 0.55f, 1f, true);
            Practical(k, LightType.Point, new Vector3(-3.5f, 1.3f, 4f), Vector3.zero, new Color(1f, 0.6f, 0.28f), 1.8f, 7f);
            Practical(k, LightType.Point, new Vector3(3.8f, 1.3f, 4.5f), Vector3.zero, new Color(1f, 0.6f, 0.28f), 1.8f, 7f);
            // Cherry blossom petals drifting down.
            var petals = Particles(extras[k].transform, "Petals", PetalTexture(), false);
            petals.transform.localPosition = new Vector3(0f, 6f, 1f);
            var m = petals.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.85f, 0.95f), new Color(1f, 0.88f, 0.92f, 0.9f));
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.maxParticles = 1500;
            var vel = petals.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.2f, 0.6f); vel.y = new ParticleSystem.MinMaxCurve(-0.9f, -0.5f); vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.1f);
            var rot = petals.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            var noise = petals.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.5f;
            var sh = petals.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(16f, 0.5f, 12f);
            var em = petals.emission; em.rateOverTime = 70f;
            Begin(petals, 8f);
            Haze(k, new Color(0.55f, 0.62f, 0.8f, 0.07f), 0.4f, 10f);
        }

        private void BuildTemple()
        {
            var k = Kind.Temple;
            // Low sun from behind and to the left, through the trees: long warm shadows toward the camera.
            Practical(k, LightType.Directional, new Vector3(-6f, 6f, 10f), Vector3.zero, new Color(1f, 0.75f, 0.45f), 1.1f, 1f, true);
            Practical(k, LightType.Point, new Vector3(3f, 2f, -3f), Vector3.zero, new Color(0.5f, 0.65f, 0.4f), 0.8f, 8f);
            Motes(k, new Color(1f, 0.9f, 0.65f, 0.6f), new Color(1f, 0.95f, 0.8f, 0.4f), 0.03f, 0.08f, 50f, true);
            Haze(k, new Color(0.85f, 0.75f, 0.55f, 0.06f), 0.8f, 10f);
        }

        private void BuildPit()
        {
            var k = Kind.Pit;
            Practical(k, LightType.Spot, new Vector3(0f, 7f, 0.5f), Vector3.zero, new Color(1f, 0.86f, 0.62f), 2.6f, 14f, true);
            Practical(k, LightType.Spot, new Vector3(-4f, 6.5f, 3f), new Vector3(-1f, 0f, 0f), new Color(1f, 0.82f, 0.58f), 1.4f, 12f);
            Practical(k, LightType.Spot, new Vector3(4f, 6.5f, 3f), new Vector3(1f, 0f, 0f), new Color(1f, 0.82f, 0.58f), 1.4f, 12f);
            Motes(k, new Color(1f, 0.95f, 0.85f, 0.35f), new Color(0.9f, 0.85f, 0.8f, 0.25f), 0.03f, 0.05f, 40f, false);
            Motes(k, new Color(1f, 0.7f, 0.25f, 1f), new Color(1f, 0.9f, 0.5f, 1f), 0.035f, -1.2f, 25f, true); // sparks falling from the welding overhead
            Haze(k, new Color(0.45f, 0.42f, 0.38f, 0.035f), 0.6f, 10f);
        }

        private void BuildFactory()
        {
            var k = Kind.Factory;
            Practical(k, LightType.Spot, new Vector3(0f, 7f, 1f), Vector3.zero, new Color(0.8f, 0.86f, 1f), 2.2f, 14f, true);
            Practical(k, LightType.Point, new Vector3(-4.5f, 1.2f, 4f), new Vector3(-4.5f, 1.2f, 4f), new Color(1f, 0.15f, 0.1f), 1.6f, 6f);
            Practical(k, LightType.Point, new Vector3(4.5f, 1.2f, 4f), new Vector3(4.5f, 1.2f, 4f), new Color(1f, 0.15f, 0.1f), 1.6f, 6f);
            Practical(k, LightType.Point, new Vector3(0f, 4f, 6f), new Vector3(0f, 4f, 6f), new Color(0.6f, 0.35f, 1f), 1.5f, 9f);
            Motes(k, new Color(1f, 0.7f, 0.25f, 1f), new Color(1f, 0.9f, 0.5f, 1f), 0.03f, -1.4f, 20f, true); // welding sparks falling
            Haze(k, new Color(0.4f, 0.42f, 0.5f, 0.03f), 0.6f, 10f);
        }

        private void BuildCastle()
        {
            var k = Kind.Castle;
            Practical(k, LightType.Directional, new Vector3(6f, 6f, 8f), Vector3.zero, new Color(1f, 0.86f, 0.62f), 0.9f, 30f, true); // the low sun behind the stands
            Motes(k, new Color(1f, 0.92f, 0.75f, 0.25f), new Color(0.95f, 0.85f, 0.65f, 0.15f), 0.03f, 0.05f, 25f, false); // dust in the sun
            Haze(k, new Color(0.6f, 0.52f, 0.4f, 0.012f), 0.5f, 8f);
        }

        private static Texture2D CloudTexture()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float r = Vector2.Distance(new Vector2(u, v), Vector2.one * 0.5f) * 2f;
                    float cloud = Mathf.PerlinNoise(u * 4f + 3f, v * 4f) * 0.6f + Mathf.PerlinNoise(u * 9f, v * 9f + 5f) * 0.4f;
                    float a = Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r) * Mathf.Lerp(0.4f, 1.2f, cloud);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
                }
            t.Apply();
            return t;
        }

        private static Texture2D PetalTexture()
        {
            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01((1f - (u * u / 0.35f + v * v)) * 4f); // a small oval
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            return t;
        }
    }
}
