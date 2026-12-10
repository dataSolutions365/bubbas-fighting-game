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
        private bool keepAlpha;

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
            fx.born = Time.time;
            fx.life = seconds;
            fx.fromScale = from;
            fx.toScale = to;
            g.transform.localScale = from;
            return fx;
        }

        /// A flat ring of light that races out along the floor (or any plane facing `up`).
        public static void Ring(Vector3 at, Color c, float size, float seconds = 0.45f, Vector3? up = null)
        {
            var rot = Quaternion.FromToRotation(Vector3.up, up ?? Vector3.up);
            // A wide, paper-thin cylinder reads as a disc; two of them (outer bright, inner faint) read as a ring.
            Make(PrimitiveType.Cylinder, "Super ring", at, rot, new Color(c.r, c.g, c.b, 0.55f), seconds,
                new Vector3(0.4f, 0.01f, 0.4f) * size, new Vector3(5.5f, 0.01f, 5.5f) * size);
            Make(PrimitiveType.Cylinder, "Super ring core", at + Vector3.up * 0.01f, rot, new Color(1f, 1f, 1f, 0.4f), seconds * 0.6f,
                new Vector3(0.2f, 0.012f, 0.2f) * size, new Vector3(3f, 0.012f, 3f) * size);
        }

        /// A burst of light that swells and fades.
        public static void Flash(Vector3 at, Color c, float size, float seconds = 0.3f)
        {
            Make(PrimitiveType.Sphere, "Super flash", at, Quaternion.identity, new Color(c.r, c.g, c.b, 0.8f), seconds, Vector3.one * 0.3f * size, Vector3.one * 2.2f * size);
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

        /// A dark dent in the floor with cracks running out of it. Stays a few seconds.
        public static void Crater(Vector3 at, float size)
        {
            at.y = 0.015f;
            var dent = Make(PrimitiveType.Cylinder, "Crater", at, Quaternion.identity, new Color(0.12f, 0.1f, 0.08f, 0.85f), 3.5f,
                new Vector3(2.4f, 0.01f, 2.4f) * size, new Vector3(2.6f, 0.01f, 2.6f) * size);
            dent.keepAlpha = true;
            for (int i = 0; i < 9; i++)
            {
                float a = i * 40f + Random.Range(-12f, 12f);
                float len = Random.Range(1.2f, 2.4f) * size;
                var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                var crack = Make(PrimitiveType.Cube, "Crack", at + dir * len * 0.5f + Vector3.up * 0.005f, Quaternion.LookRotation(dir),
                    new Color(0.08f, 0.06f, 0.05f, 0.9f), 3.5f, new Vector3(0.07f * size, 0.01f, len * 0.3f), new Vector3(0.06f * size, 0.01f, len));
                crack.keepAlpha = true;
            }
            // Rubble thrown up.
            for (int i = 0; i < 14; i++)
            {
                var rock = Make(PrimitiveType.Cube, "Rubble", at + Random.insideUnitSphere * 0.6f * size + Vector3.up * 0.2f, Random.rotation,
                    new Color(0.35f, 0.3f, 0.25f, 1f), 1.1f, Vector3.one * Random.Range(0.08f, 0.2f) * size, Vector3.one * 0.02f);
                rock.keepAlpha = true;
                var fly = rock.gameObject.AddComponent<GorillaSuperRubble>();
                fly.vel = new Vector3(Random.Range(-1f, 1f), Random.Range(2.5f, 5.5f), Random.Range(-1f, 1f)) * size + Random.insideUnitSphere;
            }
        }

        /// A glowing cloak of light around a fighter powering up.
        public static void Aura(Transform around, float height, Color c, float seconds)
        {
            for (int i = 0; i < 3; i++)
            {
                var fx = Make(PrimitiveType.Sphere, "Super aura", around.position + Vector3.up * height * 0.5f, Quaternion.identity,
                    new Color(c.r, c.g, c.b, 0.22f), seconds - i * 0.12f, new Vector3(0.7f, 1.1f, 0.7f) * height * (0.6f + i * 0.12f),
                    new Vector3(0.9f, 1.25f, 0.9f) * height * (0.9f + i * 0.15f));
                fx.transform.SetParent(around, true);
                fx.born = Time.time + i * 0.12f;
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
            float k = (Time.time - born) / Mathf.Max(0.01f, life);
            if (k < 0f) { transform.localScale = Vector3.zero; return; }
            if (k >= 1f) { Destroy(gameObject); return; }
            float e = 1f - (1f - k) * (1f - k); // fast at first, then settles
            transform.localScale = Vector3.Lerp(fromScale, toScale, e);
            float alpha = keepAlpha ? (k < 0.75f ? 1f : (1f - k) / 0.25f) : 1f - k;
            mat.color = new Color(color.r, color.g, color.b, color.a * alpha);
            if (spin != 0f) transform.Rotate(0f, spin * Time.deltaTime, 0f, Space.World);
        }

        private void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }

    /// A chunk of floor knocked into the air by a crater. Falls back down.
    public class GorillaSuperRubble : MonoBehaviour
    {
        public Vector3 vel;

        private void Update()
        {
            vel.y -= 14f * Time.deltaTime;
            var p = transform.position + vel * Time.deltaTime;
            if (p.y < 0.05f) { p.y = 0.05f; vel *= 0.3f; vel.y = Mathf.Abs(vel.y) * 0.4f; }
            transform.position = p;
            transform.Rotate(vel * 60f * Time.deltaTime, Space.World);
        }
    }
}
