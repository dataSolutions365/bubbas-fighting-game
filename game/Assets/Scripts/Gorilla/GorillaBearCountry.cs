using System.Collections.Generic;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Bear country: the frozen wild the Ice Queen blasts her opponent off to for the Polar Bear. While it's up the
    /// arena is hidden (not destroyed) and the Ice Lake arena's own scenery takes its place round the fight (the same
    /// 3D models, lights, fog and northern lights as when you pick that arena), built once and kept hidden until needed.
    /// If that can't be built, a simple snowfield made of shapes stands in. Nothing in it collides or moves the fighters.
    public class GorillaBearCountry : MonoBehaviour
    {
        public static readonly Color Sky = new Color(0.2f, 0.27f, 0.42f);
        private static readonly Color FogColor = new Color(0.36f, 0.45f, 0.6f);

        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<bool> wasOn = new List<bool>();
        private readonly List<Light> dimmed = new List<Light>();
        private bool fog; private Color fogColor, amSky, amEq, amGround; private float fogStart, fogEnd; private FogMode fogMode;
        private UnityEngine.Rendering.AmbientMode amMode;

        /// Puts it up round `centre` (on the floor), hiding everything under `arena`.
        private static GorillaStage lake;
        private static bool lakeFog; private static Color lakeFogColor, lakeSky, lakeAmSky, lakeAmEq, lakeAmGround;
        private static float lakeFogStart, lakeFogEnd, lakeReflect; private static FogMode lakeFogMode;
        private static UnityEngine.Rendering.AmbientMode lakeAmMode;
        private bool usingLake;
        private float reflect;
        /// The sky colour to clear the camera to while it's up.
        public Color SkyColor => usingLake ? lakeSky : Sky;

        /// Builds the Ice Lake scenery ahead of time, hidden (it takes a moment: better at the start of the move than at the cut).
        public static void Prepare()
        {
            if (lake != null || !GorillaStage.Ready(ArenaKind.Ice)) return;
            bool fog = RenderSettings.fog; Color fogColor = RenderSettings.fogColor; float fs = RenderSettings.fogStartDistance, fe = RenderSettings.fogEndDistance;
            FogMode fm = RenderSettings.fogMode; var am = RenderSettings.ambientMode; Color a1 = RenderSettings.ambientSkyColor, a2 = RenderSettings.ambientEquatorColor, a3 = RenderSettings.ambientGroundColor;
            float refl = RenderSettings.reflectionIntensity;
            lake = new GameObject("Bear country (Ice Lake)").AddComponent<GorillaStage>();
            lake.Build(ArenaKind.Ice);
            foreach (var city in lake.GetComponentsInChildren<GorillaCity>(true)) city.NoGrade = true;
            lakeFog = RenderSettings.fog; lakeFogColor = RenderSettings.fogColor; lakeFogStart = RenderSettings.fogStartDistance;
            lakeFogEnd = RenderSettings.fogEndDistance; lakeFogMode = RenderSettings.fogMode; lakeAmMode = RenderSettings.ambientMode;
            lakeAmSky = RenderSettings.ambientSkyColor; lakeAmEq = RenderSettings.ambientEquatorColor; lakeAmGround = RenderSettings.ambientGroundColor;
            lakeReflect = RenderSettings.reflectionIntensity; lakeSky = lake.sky;
            lake.gameObject.SetActive(false);
            RenderSettings.fog = fog; RenderSettings.fogColor = fogColor; RenderSettings.fogStartDistance = fs; RenderSettings.fogEndDistance = fe;
            RenderSettings.fogMode = fm; RenderSettings.ambientMode = am; RenderSettings.ambientSkyColor = a1; RenderSettings.ambientEquatorColor = a2;
            RenderSettings.ambientGroundColor = a3; RenderSettings.reflectionIntensity = refl;
        }

        public static GorillaBearCountry Show(Vector3 centre, Transform arena)
        {
            Prepare();
            var c = new GameObject("Bear country").AddComponent<GorillaBearCountry>();
            c.transform.position = new Vector3(centre.x, 0f, centre.z);
            if (arena != null)
            {
                // All of it, on or off: the ring hides and shows its own ropes and posts each frame, so they're kept off here.
                foreach (var r in arena.GetComponentsInChildren<Renderer>(true)) { c.hidden.Add(r); c.wasOn.Add(r.enabled); r.enabled = false; }
                foreach (var l in arena.GetComponentsInChildren<Light>()) if (l.enabled) { l.enabled = false; c.dimmed.Add(l); }
            }
            c.fog = RenderSettings.fog; c.fogColor = RenderSettings.fogColor; c.fogStart = RenderSettings.fogStartDistance;
            c.fogEnd = RenderSettings.fogEndDistance; c.fogMode = RenderSettings.fogMode;
            c.amMode = RenderSettings.ambientMode; c.amSky = RenderSettings.ambientSkyColor;
            c.amEq = RenderSettings.ambientEquatorColor; c.amGround = RenderSettings.ambientGroundColor;
            c.reflect = RenderSettings.reflectionIntensity;
            if (lake != null) { c.usingLake = true; lake.gameObject.SetActive(true); }
            else c.Build();
            c.Weather();
            return c;
        }

        /// Called every frame while it's up (the arena sets its own fog each frame).
        public void Weather()
        {
            foreach (var r in hidden) if (r != null) r.enabled = false;
            if (usingLake)
            {
                RenderSettings.fog = lakeFog; RenderSettings.fogColor = lakeFogColor; RenderSettings.fogStartDistance = lakeFogStart;
                RenderSettings.fogEndDistance = lakeFogEnd; RenderSettings.fogMode = lakeFogMode; RenderSettings.ambientMode = lakeAmMode;
                RenderSettings.ambientSkyColor = lakeAmSky; RenderSettings.ambientEquatorColor = lakeAmEq; RenderSettings.ambientGroundColor = lakeAmGround;
                RenderSettings.reflectionIntensity = lakeReflect;
                return;
            }
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = 40f; RenderSettings.fogEndDistance = 170f;
            // Dusk: dim and blue, so the white bear stands out against the snow instead of melting into it.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.26f, 0.32f, 0.46f);
            RenderSettings.ambientEquatorColor = new Color(0.2f, 0.25f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.25f, 0.32f);
        }

        /// Takes it down and brings the arena back.
        public void Hide()
        {
            for (int i = 0; i < hidden.Count; i++) if (hidden[i] != null) hidden[i].enabled = wasOn[i];
            if (usingLake && lake != null) lake.gameObject.SetActive(false);
            RenderSettings.reflectionIntensity = reflect;
            foreach (var l in dimmed) if (l != null) l.enabled = true;
            RenderSettings.fog = fog; RenderSettings.fogColor = fogColor; RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd; RenderSettings.fogMode = fogMode;
            RenderSettings.ambientMode = amMode; RenderSettings.ambientSkyColor = amSky;
            RenderSettings.ambientEquatorColor = amEq; RenderSettings.ambientGroundColor = amGround;
            Destroy(gameObject);
        }

        private static Material Mat(string name, Color c, Texture2D tex = null, float gloss = 0.1f)
        {
            var shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            var m = new Material(shader) { name = name, color = c };
            if (tex != null) m.mainTexture = tex;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            return m;
        }

        private void Build()
        {
            var rnd = new System.Random(1959); // Alaska's year; the same wild every time (both players online see the same)
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            // A low cold sun off to one side, so the snow and the bear's fur get long soft shadows.
            var sun = new GameObject("Bear country sun").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.82f, 0.68f); sun.intensity = 0.75f; // low and warm: the last of the daylight
            sun.shadows = LightShadows.Soft; sun.renderMode = LightRenderMode.ForcePixel;
            sun.transform.rotation = Quaternion.Euler(16f, 35f, 0f);

            // Snow underfoot, gently rippled.
            var snowTex = GorillaStage.Make("bear-snow", 256, (x, y) =>
            {
                float n = Mathf.PerlinNoise(x * 9f, y * 9f) * 0.6f + Mathf.PerlinNoise(x * 31f + 4f, y * 31f) * 0.4f;
                float v = 0.62f + 0.12f * n; // blue-grey dusk snow, darker than the bear's fur
                return new Color(v * 0.86f, v * 0.93f, v);
            });
            var snow = Mat("Snowfield", Color.white, snowTex, 0.15f);
            snow.mainTextureScale = new Vector2(30f, 30f);
            var ground = Shape(PrimitiveType.Cube, "Snowfield", new Vector3(0f, -0.1f, 0f), new Vector3(260f, 0.2f, 260f), snow);
            ground.receiveShadows = true;
            // Drifts: low white mounds here and there.
            for (int i = 0; i < 26; i++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(9f, 45f), w = R(3f, 9f);
                Shape(PrimitiveType.Sphere, "Drift", new Vector3(Mathf.Cos(a) * d, -w * 0.38f, Mathf.Sin(a) * d), new Vector3(w * R(1.2f, 2f), w, w), snow);
            }

            // Pines all round, far enough out that the camera never ends up inside one.
            var needles = Mat("Pine", new Color(0.09f, 0.2f, 0.14f));
            var bark = Mat("Bark", new Color(0.22f, 0.15f, 0.1f));
            var cap = Mat("Snow on the branches", new Color(0.94f, 0.96f, 1f), null, 0.3f);
            for (int i = 0; i < 70; i++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(17f, 60f), h = R(5f, 11f);
                Pine(new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), h, needles, bark, cap, R(0f, 360f));
            }

            // A ring of snowy mountains on the skyline.
            var rock = Mat("Mountain", new Color(0.36f, 0.42f, 0.52f));
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f + R(-0.15f, 0.15f), d = R(85f, 110f), h = R(30f, 55f), w = h * R(1.1f, 1.6f);
                Vector3 at = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                Cone("Mountain", at, w, h, rock, R(0f, 360f));
                Cone("Snowcap", at + Vector3.up * h * 0.55f, w * 0.47f, h * 0.46f, cap, R(0f, 360f));
            }

            // The northern lights: wide soft green and violet curtains high in the sky.
            var auroraTex = GorillaStage.Make("aurora", 128, (x, y) =>
            {
                float band = Mathf.Sin(x * Mathf.PI) * Mathf.Clamp01(y * 1.6f) * Mathf.Clamp01((1f - y) * 3f);
                float ripple = 0.6f + 0.4f * Mathf.PerlinNoise(x * 14f, 0.5f);
                return new Color(1f, 1f, 1f, band * ripple);
            });
            var aShader = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default");
            Color[] tints = { new Color(0.2f, 1f, 0.55f, 0.28f), new Color(0.3f, 0.95f, 0.75f, 0.22f), new Color(0.65f, 0.45f, 1f, 0.2f) };
            for (int i = 0; i < 4; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = "Northern lights";
                q.transform.SetParent(transform, false);
                // Low over the mountains, where the camera (looking out level) actually sees them.
                float a = i / 4f * Mathf.PI * 2f + R(-0.2f, 0.2f);
                Vector3 at = new Vector3(Mathf.Cos(a) * 70f, R(24f, 32f), Mathf.Sin(a) * 70f); // just over the peaks
                q.transform.localPosition = at;
                q.transform.localRotation = Quaternion.LookRotation(new Vector3(at.x, 0f, at.z).normalized) * Quaternion.Euler(-8f, 0f, R(-8f, 8f));
                q.transform.localScale = new Vector3(R(60f, 90f), R(14f, 20f), 1f); // ribbons, not a wall of glow
                var m = new Material(aShader) { mainTexture = auroraTex };
                Color c = tints[i % tints.Length];
                if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c); m.color = c;
                var r = q.GetComponent<Renderer>();
                r.material = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Snow coming down all round them.
            var flakes = GorillaStage.Particles(transform, Vector3.up * 12f, GorillaStage.Soft(), false);
            var main = flakes.main; main.loop = true; main.startLifetime = 6f; main.startSpeed = 0f; main.maxParticles = 1500;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f); main.startColor = new Color(1f, 1f, 1f, 0.9f);
            var vel = flakes.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.9f); vel.y = new ParticleSystem.MinMaxCurve(-2.4f, -1.4f); vel.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var sh = flakes.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(36f, 1f, 36f);
            var em = flakes.emission; em.rateOverTime = 220f;
            flakes.Play();
            flakes.Simulate(5f, true, true); // already snowing when they get there
            flakes.Play();
        }

        private Renderer Shape(PrimitiveType type, string name, Vector3 at, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.name = name;
            g.transform.SetParent(transform, false);
            g.transform.localPosition = at; g.transform.localScale = size;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            return r;
        }

        private void Pine(Vector3 at, float h, Material needles, Material bark, Material cap, float yaw)
        {
            var trunk = Shape(PrimitiveType.Cylinder, "Pine trunk", at + Vector3.up * h * 0.12f, new Vector3(h * 0.06f, h * 0.12f, h * 0.06f), bark);
            trunk.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            for (int k = 0; k < 3; k++)
            {
                float y = h * (0.2f + k * 0.25f), w = h * (0.5f - k * 0.13f), tall = h * (0.42f - k * 0.06f);
                Cone("Pine", at + Vector3.up * y, w, tall, needles, yaw + k * 40f);
                Cone("Snow on the pine", at + Vector3.up * (y + tall * 0.5f), w * 0.55f, tall * 0.5f, cap, yaw + k * 40f);
            }
        }

        private static Mesh coneMesh;

        /// A cone `width` across and `height` tall standing at `at`.
        private void Cone(string name, Vector3 at, float width, float height, Material m, float yaw)
        {
            if (coneMesh == null)
            {
                // Smooth-shaded (flat faces lit by a low sun split a mountain down the middle into light and dark).
                const int n = 18;
                var v = new List<Vector3>(); var nr = new List<Vector3>(); var t = new List<int>();
                Vector3 N(float a) => new Vector3(Mathf.Cos(a), 0.5f, Mathf.Sin(a)).normalized;
                for (int i = 0; i < n; i++)
                {
                    float a0 = i / (float)n * Mathf.PI * 2f, a1 = (i + 1) / (float)n * Mathf.PI * 2f;
                    int b = v.Count;
                    v.Add(new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f)); nr.Add(N(a0));
                    v.Add(Vector3.up); nr.Add(N((a0 + a1) * 0.5f));
                    v.Add(new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f)); nr.Add(N(a1));
                    t.Add(b); t.Add(b + 1); t.Add(b + 2);
                }
                coneMesh = new Mesh { name = "Cone" };
                coneMesh.SetVertices(v); coneMesh.SetNormals(nr); coneMesh.SetTriangles(t, 0);
                coneMesh.RecalculateBounds();
            }
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            g.transform.localPosition = at;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            g.transform.localScale = new Vector3(width, height, width);
            g.AddComponent<MeshFilter>().sharedMesh = coneMesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = m;
        }
    }
}
