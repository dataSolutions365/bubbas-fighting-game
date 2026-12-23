using UnityEngine;

namespace Bubba.Gorilla
{
    /// Big, bright, short-lived shapes for the super moves: energy rings, flashes,
    /// speed streaks, a crater in the floor, a dust twister and a power-up glow.
    /// Every piece fades away and removes itself.
    public class GorillaSuperFx : MonoBehaviour
    {
        private Material mat;
        private Color color;
        private float born, life, spin;
        private Vector3 fromScale, toScale;
        private bool keepAlpha, billboard;

        private static Material NewMat(Color c) => new Material(Shader.Find("Sprites/Default")) { color = c };

        private static GorillaSuperFx Make(PrimitiveType shape, string name, Vector3 at, Quaternion rot, Color c, float seconds, Vector3 from, Vector3 to)
        {
            var g = GameObject.CreatePrimitive(shape);
            Destroy(g.GetComponent<Collider>());
            g.name = name;
            g.transform.SetPositionAndRotation(at, rot);
            var fx = g.AddComponent<GorillaSuperFx>();
            fx.color = c;
            fx.mat = NewMat(c);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = fx.mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            fx.born = GorillaClock.time;
            fx.life = seconds;
            fx.fromScale = from;
            fx.toScale = to;
            g.transform.localScale = from;
            return fx;
        }

        // Soft textures instead of solid shapes: a solid sphere or disc reads as a toy ball or a paper plate,
        // a soft glow reads as light, and a soft dark smudge reads as a dent in the floor.
        private static Texture2D ringTex;
        private static Texture2D RingTex()
        {
            if (ringTex != null) return ringTex;
            const int n = 128;
            ringTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Soft ring" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f) / n, Vector2.one * 0.5f) * 2f; // 0 centre, 1 edge
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.82f) / 0.16f); // a soft band near the edge
                    a = a * a * (3f - 2f * a) + 0.08f * Mathf.Clamp01(1f - d); // and a faint wash inside
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            ringTex.SetPixels(px);
            ringTex.Apply();
            return ringTex;
        }

        private static GorillaSuperFx MakeSoft(string name, Vector3 at, Quaternion rot, Color c, float seconds, Vector3 from, Vector3 to, Texture2D tex, bool billboard)
        {
            var fx = Make(PrimitiveType.Quad, name, at, rot, c, seconds, from, to);
            fx.mat.mainTexture = tex;
            fx.billboard = billboard;
            if (billboard) fx.Face();
            return fx;
        }

        private void Face()
        {
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
        }

        /// A soft puff (mist, dust, steam) that swells, drifts up a little and fades.
        public static void Puff(Vector3 at, Color c, float size, float seconds)
        {
            var fx = MakeSoft("Puff", at, Quaternion.identity, c, seconds, Vector3.one * 0.5f * size, Vector3.one * 1.8f * size, GorillaStage.Soft(), true);
            fx.drift = Vector3.up * 0.5f * size;
        }

        private Vector3 drift;

        /// A column of fire: soft flames that boil up out of the floor, hot and bright low down,
        /// orange higher up, and dark smoke at the top. (It used to be one solid orange tube.)
        public static void Plume(Vector3 at, float height, float size, float seconds = 0.7f)
        {
            const int n = 12;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)(n - 1);
                Color c = k < 0.45f ? Color.Lerp(new Color(1f, 0.92f, 0.6f, 0.8f), new Color(1f, 0.5f, 0.08f, 0.75f), k / 0.45f)
                        : k < 0.8f ? Color.Lerp(new Color(1f, 0.5f, 0.08f, 0.7f), new Color(0.75f, 0.2f, 0.04f, 0.55f), (k - 0.45f) / 0.35f)
                        : new Color(0.16f, 0.13f, 0.12f, 0.5f);
                Vector3 p = at + Vector3.up * height * k * 0.55f + new Vector3(Random.Range(-0.12f, 0.12f), 0f, Random.Range(-0.12f, 0.12f)) * size;
                float s = size * Mathf.Lerp(0.55f, 1.1f, k) * Random.Range(0.85f, 1.15f);
                var fx = MakeSoft("Fire plume", p, Quaternion.identity, c, seconds * Random.Range(0.75f, 1.1f),
                    Vector3.one * 0.5f * s, Vector3.one * 1.4f * s, GorillaStage.Soft(), true);
                fx.born = GorillaClock.time + k * 0.12f; // the bottom catches first, the flame climbs
                fx.drift = Vector3.up * height * Mathf.Lerp(0.9f, 1.3f, k) / seconds;
            }
            // A white-hot core up the middle, so it reads as an eruption from across the ring.
            for (int i = 0; i < 6; i++)
            {
                float k = i / 5f;
                var core = MakeSoft("Fire core", at + Vector3.up * height * k * 0.45f, Quaternion.identity, new Color(1f, 0.95f, 0.75f, 0.9f),
                    seconds * 0.6f, Vector3.one * 0.35f * size, Vector3.one * 0.8f * size, GorillaStage.Soft(), true);
                core.born = GorillaClock.time + k * 0.1f;
                core.drift = Vector3.up * height * 1.1f / seconds;
            }
        }

        /// A soft patch of light or shadow lying on the floor (a glowing pool of heat, a frost bloom, a scorch).
        public static void Patch(Vector3 at, Color c, float size, float seconds)
        {
            at.y = Mathf.Max(at.y, 0.02f);
            var flat = Quaternion.FromToRotation(Vector3.forward, Vector3.up);
            MakeSoft("Floor patch", at, flat, c, seconds, new Vector3(1.2f, 1.2f, 1f) * size, new Vector3(2.2f, 2.2f, 1f) * size, GorillaStage.Soft(), false).keepAlpha = true;
        }

        /// A soft ring of light that races out along the floor (or any plane facing `up`).
        public static void Ring(Vector3 at, Color c, float size, float seconds = 0.45f, Vector3? up = null)
        {
            var rot = Quaternion.FromToRotation(Vector3.forward, up ?? Vector3.up);
            MakeSoft("Super ring", at, rot, new Color(c.r, c.g, c.b, 0.6f), seconds,
                new Vector3(0.5f, 0.5f, 1f) * size, new Vector3(5f, 5f, 1f) * size, RingTex(), false);
        }

        /// A burst of light that swells and fades: a soft glow with a hot white middle.
        public static void Flash(Vector3 at, Color c, float size, float seconds = 0.3f)
        {
            MakeSoft("Super flash", at, Quaternion.identity, new Color(c.r, c.g, c.b, 0.75f), seconds,
                Vector3.one * 0.5f * size, Vector3.one * 2f * size, GorillaStage.Soft(), true);
            MakeSoft("Super flash core", at, Quaternion.identity, new Color(1f, 1f, 1f, 0.7f), seconds * 0.6f,
                Vector3.one * 0.25f * size, Vector3.one * 0.8f * size, GorillaStage.Soft(), true);
        }

        /// A bright line from a to b that thins out: a dash too fast to see.
        public static void Streak(Vector3 a, Vector3 b, Color c, float thickness, float seconds = 0.25f)
        {
            Vector3 d = b - a;
            if (d.sqrMagnitude < 1e-4f) return;
            var rot = Quaternion.FromToRotation(Vector3.up, d.normalized);
            Make(PrimitiveType.Cylinder, "Super streak", (a + b) * 0.5f, rot, new Color(c.r, c.g, c.b, 0.85f), seconds,
                new Vector3(thickness, d.magnitude * 0.5f, thickness), new Vector3(thickness * 0.1f, d.magnitude * 0.55f, thickness * 0.1f));
        }

        /// A soft dark dent in the floor (no drawn-on cracks), dust and rubble thrown up. Stays a few seconds.
        public static void Crater(Vector3 at, float size)
        {
            at.y = 0.015f;
            var flat = Quaternion.FromToRotation(Vector3.forward, Vector3.up);
            var dent = MakeSoft("Crater", at, flat, new Color(0.1f, 0.08f, 0.06f, 0.75f), 3.5f,
                new Vector3(2.6f, 2.6f, 1f) * size, new Vector3(2.9f, 2.9f, 1f) * size, GorillaStage.Soft(), false);
            dent.keepAlpha = true;
            // A puff of dust that rolls out low and fades.
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = at + Quaternion.Euler(0f, i * 72f + Random.Range(-20f, 20f), 0f) * Vector3.forward * Random.Range(0.3f, 0.8f) * size + Vector3.up * 0.35f * size;
                MakeSoft("Crater dust", p, Quaternion.identity, new Color(0.62f, 0.56f, 0.48f, 0.45f), Random.Range(0.6f, 0.9f),
                    Vector3.one * 0.6f * size, Vector3.one * 2.2f * size, GorillaStage.Soft(), true);
            }
            // Rubble thrown up: small lit chunks of concrete, dark and varied, mostly little ones.
            for (int i = 0; i < 16; i++)
            {
                float r = Mathf.Lerp(0.018f, 0.06f, Mathf.Pow(Random.value, 2.5f)) * Mathf.Sqrt(size); // (a 6-30 cm chunk, whatever the blast)
                GorillaSuperRubble.Throw(at + Random.insideUnitSphere * 0.5f * size + Vector3.up * 0.1f, r,
                    new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(2.2f, 4.8f), Random.Range(-1.2f, 1.2f)) * Mathf.Sqrt(size) + Random.insideUnitSphere);
            }
        }

        /// A glowing cloak of light around a fighter powering up.
        public static void Aura(Transform around, float height, Color c, float seconds)
        {
            for (int i = 0; i < 3; i++)
            {
                var fx = MakeSoft("Super aura", around.position + Vector3.up * height * 0.5f, Quaternion.identity,
                    new Color(c.r, c.g, c.b, 0.35f), seconds - i * 0.12f, new Vector3(0.9f, 1.3f, 1f) * height * (0.6f + i * 0.12f),
                    new Vector3(1.1f, 1.5f, 1f) * height * (0.9f + i * 0.15f), GorillaStage.Soft(), true);
                fx.transform.SetParent(around, true);
                fx.born = GorillaClock.time + i * 0.12f;
            }
        }

        /// A spinning funnel of dust, wide at the top. Grows to `height` over its life.
        public static GameObject Twister(Vector3 at, float height, float seconds)
        {
            var root = new GameObject("Twister");
            root.transform.position = at;
            for (int i = 0; i < 16; i++)
            {
                float k = i / 15f;
                var ring = Make(PrimitiveType.Cylinder, "Twister ring", at + Vector3.up * k * height, Quaternion.Euler(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f)),
                    new Color(0.72f, 0.66f, 0.55f, 0.22f - k * 0.08f), seconds, new Vector3(0.3f, 0.02f, 0.3f), new Vector3(0.8f + k * k * 3.6f, height / 60f, 0.8f + k * k * 3.6f));
                ring.transform.SetParent(root.transform, true);
                ring.spin = (i % 2 == 0 ? 1f : -1f) * Random.Range(500f, 800f);
                ring.keepAlpha = true;
            }
            Destroy(root, seconds + 0.05f);
            return root;
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            float k = (GorillaClock.time - born) / Mathf.Max(0.01f, life);
            if (k < 0f) { transform.localScale = Vector3.zero; return; }
            if (k >= 1f) { Destroy(gameObject); return; }
            float e = 1f - (1f - k) * (1f - k); // fast at first, then settles
            transform.localScale = Vector3.Lerp(fromScale, toScale, e);
            float alpha = keepAlpha ? (k < 0.75f ? 1f : (1f - k) / 0.25f) : 1f - k;
            mat.color = new Color(color.r, color.g, color.b, color.a * alpha);
            if (spin != 0f) transform.Rotate(0f, spin * Time.deltaTime, 0f, Space.World);
            if (billboard) Face();
            if (drift != Vector3.zero) transform.position += drift * Time.deltaTime;
        }

        private void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }

    /// A chunk of floor knocked into the air by a crater. Falls back down.
    /// A chunk of broken floor: two lit, roughly cut blocks stuck together, flung up, bouncing, then gone.
    /// (It used to be one flat, unlit cube, which read as a brown hexagon.) Hidden near the camera.
    public class GorillaSuperRubble : MonoBehaviour
    {
        public Vector3 vel;
        private float born, size;
        private const float Life = 1.3f;
        private static Material[] mats;
        private Renderer[] parts;

        private static Material Mat()
        {
            if (mats == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) shader = Shader.Find("Standard");
                mats = new Material[4];
                for (int i = 0; i < mats.Length; i++)
                {
                    float v = 0.24f + i * 0.045f; // concrete, grey-brown (darker than the floor's highlights, still lit)
                    var c = new Color(v * 1.06f, v, v * 0.92f);
                    var m = new Material(shader) { color = c };
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f);
                    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.08f);
                    mats[i] = m;
                }
            }
            return mats[Random.Range(0, mats.Length)];
        }

        public static void Throw(Vector3 at, float radius, Vector3 velocity)
        {
            var root = new GameObject("Rubble");
            root.transform.SetPositionAndRotation(at, Random.rotation);
            var mat = Mat();
            for (int k = 0; k < 2; k++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root.transform, false);
                g.transform.localRotation = k == 0 ? Quaternion.identity : Random.rotation;
                g.transform.localPosition = k == 0 ? Vector3.zero : Random.insideUnitSphere * radius * 0.35f;
                g.transform.localScale = new Vector3(Random.Range(0.7f, 1.3f), Random.Range(0.45f, 0.9f), Random.Range(0.7f, 1.2f)) * radius * (k == 0 ? 1.6f : 1.1f);
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var fly = root.AddComponent<GorillaSuperRubble>();
            fly.vel = velocity;
            fly.born = GorillaClock.time;
            fly.size = radius;
            fly.parts = root.GetComponentsInChildren<Renderer>();
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            float age = GorillaClock.time - born;
            if (age > Life) { Destroy(gameObject); return; }
            vel.y -= 14f * Time.deltaTime;
            var p = transform.position + vel * Time.deltaTime;
            if (p.y < size) { p.y = size; vel *= 0.3f; vel.y = Mathf.Abs(vel.y) * 0.35f; }
            transform.position = p;
            transform.Rotate(vel * 60f * Time.deltaTime, Space.World);
            if (age > Life - 0.3f) transform.localScale = Vector3.one * Mathf.Clamp01((Life - age) / 0.3f);
            var cam = Camera.main;
            bool near = cam != null && (cam.transform.position - p).sqrMagnitude < 2.2f * 2.2f;
            foreach (var r in parts) if (r != null) r.enabled = !near;
        }
    }
}
