using UnityEngine;

namespace Bubba.Gorilla
{
    /// One of Preston's painted stage pictures behind the fight, in layers:
    ///   1. the picture itself, far away, sliding a little slower than the ground as the camera moves (parallax),
    ///   2. a band of mist along its horizon, so the 3D floor melts into the painted one,
    ///   3. a 3D floor matching the picture's ground (solid where you fight, fading out further back).
    /// The picture always covers the screen, wide or tall, and costs two quads: light enough for phones.
    public class GorillaBackdrop : MonoBehaviour
    {
        /// Where the picture's horizon is, 0 = bottom edge, 1 = top edge.
        public float horizon = 0.45f;
        /// How far out the 3D floor reaches; the picture stands beyond it.
        public float floorEnd = 24f;
        /// How far away the picture seems: larger = it slides less when the camera moves.
        public float seemsFar = 140f;
        /// How far (metres) the camera may slide sideways; the picture is made wide enough for it up front,
        /// so it doesn't grow and shrink as the camera moves. 0 = make room as it goes.
        public float slideRoom = 0f;

        private Transform picture, haze;
        private Material pictureMat, hazeMat;
        private Texture2D tex;
        private float aspect = 16f / 9f;

        public bool HasPicture => tex != null;

        public static GorillaBackdrop Make(Transform parent, string name, float horizon, Color mist, float floorEnd)
        {
            var b = new GameObject("Backdrop " + name).AddComponent<GorillaBackdrop>();
            b.transform.SetParent(parent, false);
            b.horizon = horizon;
            b.floorEnd = floorEnd;
            b.tex = Resources.Load<Texture2D>("Backdrops/" + name);
            if (b.tex == null) { Debug.LogWarning("Stage picture missing: Backdrops/" + name); return b; }
            b.aspect = (float)b.tex.width / b.tex.height;
            // Imported pictures may be resized to a power of two; their shape is still 16:9.
            if (b.aspect < 1.2f) b.aspect = 16f / 9f;

            b.pictureMat = new Material(Resources.Load<Shader>("Stages/StageBackdrop")) { mainTexture = b.tex };
            b.picture = Quad("Picture", b.transform, b.pictureMat);
            b.hazeMat = new Material(Resources.Load<Shader>("Stages/StageHaze"));
            b.hazeMat.SetColor("_Color", mist);
            b.hazeMat.SetFloat("_Horizon", horizon);
            b.haze = Quad("Horizon mist", b.transform, b.hazeMat);
            if (Camera.main != null) b.Place(Camera.main); // right away, so the first frame is already right
            return b;
        }

        private static Transform Quad(string name, Transform parent, Material m)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return q.transform;
        }

        private void LateUpdate()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            var cam = Camera.main;
            if (cam != null && picture != null) Place(cam);
        }

        /// Stands the picture up in front of the camera, big enough to fill the view, with its horizon at eye level.
        public void Place(Camera cam)
        {
            Vector3 cpos = cam.transform.position, fwd = cam.transform.forward;
            float pitch = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 flat = new Vector3(fwd.x, 0f, fwd.z);
            flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.forward;
            Vector3 right = new Vector3(flat.z, 0f, -flat.x);
            float yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            float flatDist = new Vector2(cpos.x, cpos.z).magnitude;
            float d = Mathf.Max(24f, flatDist + floorEnd + 4f);
            if (cam.farClipPlane < d * 1.3f) cam.farClipPlane = d * 1.3f;

            // A far-off view moves only a little when the camera slides sideways.
            float lateral = Vector3.Dot(cpos, right);
            float slide = -lateral * d / Mathf.Max(d + 1f, seemsFar);

            float vfov = cam.fieldOfView, hfov = Camera.VerticalToHorizontalFieldOfView(vfov, cam.aspect);
            float down = d * Mathf.Tan(Mathf.Clamp(vfov * 0.5f - pitch, 1f, 85f) * Mathf.Deg2Rad);
            float up = d * Mathf.Tan(Mathf.Clamp(vfov * 0.5f + pitch, 1f, 85f) * Mathf.Deg2Rad);
            const float window = 0.86f; // how much of the picture's width shows; the rest is room for turning
            float h = Mathf.Max(down / Mathf.Max(0.05f, horizon), up / Mathf.Max(0.05f, 1f - horizon)) * 1.06f;
            float room = Mathf.Max(Mathf.Abs(slide), slideRoom * d / Mathf.Max(d + 1f, seemsFar));
            float wNeed = (2f * d * Mathf.Tan(hfov * 0.5f * Mathf.Deg2Rad) + 2f * room) * 1.06f;
            float w = h * aspect * window;
            if (w < wNeed) { h *= wNeed / w; w = wNeed; }

            Vector3 at = cpos + flat * d + right * slide;
            at.y = cpos.y + h * (0.5f - horizon);
            picture.SetPositionAndRotation(at, Quaternion.LookRotation(flat));
            picture.localScale = new Vector3(w, h, 1f);
            // Turning the camera slides the picture across, as a far view would.
            float u0 = Mathf.Clamp((1f - window) * 0.5f + Mathf.DeltaAngle(0f, yaw) / 75f * window, 0f, 1f - window);
            pictureMat.mainTextureScale = new Vector2(window, 1f);
            pictureMat.mainTextureOffset = new Vector2(u0, 0f);

            // The mist sits just in front of the picture, the same size, its band on the horizon.
            haze.SetPositionAndRotation(at - flat * 0.5f, picture.rotation);
            haze.localScale = picture.localScale;
        }

        // ------------------------------------------------------------------ the 3D floor

        public enum Ground { Asphalt, LavaRock, StoneTiles, MossyStone, Concrete, Snow, Rock }

        /// A round floor: solid out to <paramref name="solid"/> metres, then fading out by <paramref name="fade"/>.
        public static GameObject Floor(Transform parent, float y, float solid, float fade, Ground ground, Color tint, float shine, Color glow)
        {
            var root = new GameObject("Floor " + ground);
            root.transform.SetParent(parent, false);
            var (albedo, emission) = FloorTexture(ground);

            var inner = new GameObject("Floor").AddComponent<MeshFilter>();
            inner.transform.SetParent(root.transform, false);
            inner.mesh = Disk(y, 0f, solid, false);
            var mi = new Material(Shader.Find("Standard")) { color = tint, mainTexture = albedo };
            mi.SetFloat("_Glossiness", shine);
            mi.SetFloat("_Metallic", 0f);
            if (emission != null && glow.maxColorComponent > 0f)
            {
                mi.EnableKeyword("_EMISSION");
                mi.SetTexture("_EmissionMap", emission);
                mi.SetColor("_EmissionColor", glow);
                mi.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            var ri = inner.gameObject.AddComponent<MeshRenderer>();
            ri.sharedMaterial = mi;
            ri.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (fade > solid)
            {
                var outer = new GameObject("Floor edge").AddComponent<MeshFilter>();
                outer.transform.SetParent(root.transform, false);
                outer.mesh = Disk(y, solid, fade, true);
                var mo = new Material(Resources.Load<Shader>("Stages/StageFloorFade")) { color = tint, mainTexture = albedo };
                if (emission != null) { mo.SetTexture("_EmissionMap", emission); mo.SetColor("_EmissionColor", glow); }
                var ro = outer.gameObject.AddComponent<MeshRenderer>();
                ro.sharedMaterial = mo;
                ro.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ro.receiveShadows = false;
            }
            return root;
        }

        /// A flat disk or ring, UVs in metres (one texture tile every 4 m), alpha 1 at r0 fading to 0 at r1 when it's a ring.
        private static Mesh Disk(float y, float r0, float r1, bool fades)
        {
            const int seg = 72, rings = 6;
            var v = new Vector3[(seg + 1) * (rings + 1)];
            var uv = new Vector2[v.Length];
            var col = new Color[v.Length];
            for (int j = 0; j <= rings; j++)
            {
                float t = (float)j / rings, r = Mathf.Lerp(r0, r1, t);
                for (int i = 0; i <= seg; i++)
                {
                    float a = (float)i / seg * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    int k = j * (seg + 1) + i;
                    v[k] = p;
                    uv[k] = new Vector2(p.x, p.z) * 0.25f;
                    float fadeA = 1f - t;
                    col[k] = new Color(1f, 1f, 1f, fades ? fadeA * fadeA * (3f - 2f * fadeA) : 1f);
                }
            }
            var tri = new int[seg * rings * 6];
            int n = 0;
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    int a = j * (seg + 1) + i, b = a + 1, c = a + seg + 1, e = c + 1;
                    tri[n++] = a; tri[n++] = c; tri[n++] = b;
                    tri[n++] = b; tri[n++] = c; tri[n++] = e;
                }
            var m = new Mesh { name = fades ? "Floor ring" : "Floor disk" };
            m.vertices = v; m.uv = uv; m.colors = col; m.triangles = tri;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// Ground textures made in code (no art files): grey-ish detail tinted by the material colour.
        internal static (Texture2D albedo, Texture2D glow) FloorTexture(Ground g)
        {
            string key = "floor" + g;
            var glowTex = g == Ground.LavaRock ? GorillaStage.Make("floorglow", 512, (u, v) =>
            {
                float crack = Crack(u, v);
                float hot = crack * Mathf.Clamp01(Fbm(u * 6f + 9f, v * 6f) * 1.6f - 0.35f);
                return new Color(hot, hot * 0.75f, hot * 0.5f, 1f);
            }) : null;
            var albedo = GorillaStage.Make(key, 512, (u, v) =>
            {
                float n = Fbm(u * 24f, v * 24f) * 0.6f + Fbm(u * 90f + 5f, v * 90f) * 0.4f;
                float tone = Mathf.Lerp(0.78f, 1.15f, n);
                switch (g)
                {
                    case Ground.StoneTiles:
                    case Ground.MossyStone:
                    {
                        const float tiles = 6f;
                        float rowF = v * tiles; int row = Mathf.FloorToInt(rowF);
                        float colF = u * tiles + (row % 2) * 0.5f; int cl = Mathf.FloorToInt(colF);
                        float edge = Mathf.Min(Mathf.Min(colF - cl, 1f - (colF - cl)), Mathf.Min(rowF - row, 1f - (rowF - row))) / tiles;
                        float grout = Mathf.Clamp01(1f - edge / 0.004f);
                        tone *= Mathf.Lerp(0.82f, 1.12f, Mathf.PerlinNoise(cl * 3.3f + 0.5f, row * 5.1f + 0.5f));
                        var c = new Color(tone, tone, tone);
                        if (g == Ground.MossyStone)
                        {
                            float moss = Mathf.Clamp01(grout * 1.4f + (Fbm(u * 10f + 3f, v * 10f) - 0.55f) * 2.5f);
                            c = Color.Lerp(c, new Color(0.55f, 0.75f, 0.3f), moss * 0.6f);
                        }
                        return Color.Lerp(c, c * 0.35f, grout);
                    }
                    case Ground.LavaRock:
                    {
                        float crack = Crack(u, v);
                        return Color.Lerp(new Color(tone, tone, tone), new Color(0.15f, 0.1f, 0.08f), crack);
                    }
                    case Ground.Concrete:
                    {
                        float stain = Mathf.Clamp01((Fbm(u * 5f + 1f, v * 5f) - 0.5f) * 3f);
                        float crack = Crack(u * 0.7f + 0.3f, v * 0.7f) * 0.6f;
                        return Color.Lerp(new Color(tone, tone, tone), new Color(tone, tone, tone) * 0.55f, Mathf.Max(stain * 0.6f, crack));
                    }
                    case Ground.Snow:
                    {
                        float s = Mathf.Lerp(0.88f, 1.05f, n);
                        return new Color(s, s, s * 1.02f);
                    }
                    case Ground.Rock:
                    {
                        float strata = Mathf.PerlinNoise(u * 3f, v * 40f) * 0.25f;
                        float t = tone * (0.85f + strata);
                        return new Color(t, t * 0.97f, t * 0.93f);
                    }
                    default:
                    {
                        float grit = Mathf.PerlinNoise(u * 300f, v * 300f);
                        float t = tone * Mathf.Lerp(0.85f, 1.1f, grit);
                        return new Color(t, t, t);
                    }
                }
            });
            return (albedo, glowTex);
        }

        private static float Fbm(float x, float y) =>
            Mathf.PerlinNoise(x, y) * 0.55f + Mathf.PerlinNoise(x * 2.03f + 17f, y * 2.03f) * 0.3f + Mathf.PerlinNoise(x * 4.1f, y * 4.1f + 31f) * 0.15f;

        /// Thin dark lines where warped noise crosses the middle (cracks), 0 to 1.
        private static float Crack(float u, float v)
        {
            float a = Mathf.Abs(Mathf.PerlinNoise(u * 9f + 2f, v * 9f) - 0.5f);
            float b = Mathf.Abs(Mathf.PerlinNoise(u * 17f + 7f, v * 17f + 3f) - 0.5f);
            return Mathf.Max(Mathf.Clamp01(1f - a * 45f), Mathf.Clamp01(1f - b * 60f) * 0.6f);
        }
    }
}
