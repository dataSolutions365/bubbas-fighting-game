using UnityEngine;

namespace Bubba.Gorilla
{
    /// Quick flashes for the sword: bright cut marks across a body, and puffs of
    /// smoke for the Shadow Step. Each one fades away on its own.
    public class GorillaSlash : MonoBehaviour
    {
        private Material mat;
        private Color color;
        private float born, life;
        private Vector3 startScale, endScale;

        private static Material NewMat(Color c) => new Material(Shader.Find("Sprites/Default")) { color = c };

        // A cut is a thin glint of light that tapers to nothing at both ends and has soft edges.
        // (An untextured quad drew a flat, hard-edged wedge, which read as a cartoon.)
        private static Texture2D glint;
        private static Texture2D Glint()
        {
            if (glint != null) return glint;
            const int w = 128, h = 32;
            glint = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Cut glint" };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                    float half = Mathf.Pow(1f - u * u, 1.5f); // thickest in the middle, a point at each end
                    float a = half <= 0f ? 0f : Mathf.Clamp01(1f - v / Mathf.Max(0.02f, half));
                    a *= a;
                    float core = Mathf.Clamp01(1f - v / Mathf.Max(0.02f, half * 0.35f));
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a * 0.8f + core * 0.4f));
                }
            glint.SetPixels(px);
            glint.Apply();
            return glint;
        }

        /// count cut marks across the point, facing the camera.
        public static void At(Vector3 where, float scale, int count, Color color)
        {
            var cam = Camera.main;
            Vector3 look = cam != null ? cam.transform.forward : Vector3.forward;
            for (int i = 0; i < count; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = "Sword cut";
                float angle = Random.Range(-60f, 60f) + (i % 2 == 0 ? 0f : 90f);
                q.transform.SetPositionAndRotation(where + Random.insideUnitSphere * 0.12f * scale - look * 0.4f * scale,
                    Quaternion.LookRotation(look) * Quaternion.Euler(0f, 0f, angle));
                var s = q.AddComponent<GorillaSlash>();
                // Mostly white light with a tint of the colour, the way steel catches a glare.
                // A blade flash is quick and thin: almost white, gone in about a tenth of a second.
                var tint = Color.Lerp(color, Color.white, 0.8f);
                s.Init(new Color(tint.r, tint.g, tint.b, 0.95f), 0.11f + i * 0.025f, new Vector3(0.6f, 0.05f, 1f) * scale, new Vector3(1.8f, 0.018f, 1f) * scale);
                s.mat.mainTexture = Glint();
                s.born = GorillaClock.time + i * 0.03f;
            }
        }

        /// A burst of dark smoke about the size of a fighter: soft billows, not solid balls.
        public static void Puff(Vector3 where, float height)
        {
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = where + Vector3.Scale(Random.insideUnitSphere, new Vector3(0.35f, 0.6f, 0.35f)) * height;
                float g = Random.Range(0.07f, 0.14f);
                GorillaSuperFx.Puff(p, new Color(g, g * 0.95f, g, 0.6f), Random.Range(0.3f, 0.5f) * height, Random.Range(0.45f, 0.7f));
            }
        }

        private void Init(Color c, float seconds, Vector3 from, Vector3 to)
        {
            color = c;
            mat = NewMat(c);
            GetComponent<Renderer>().sharedMaterial = mat;
            GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            born = GorillaClock.time;
            life = seconds;
            startScale = from; endScale = to;
            transform.localScale = from;
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            float k = (GorillaClock.time - born) / life;
            if (k >= 1f) { Destroy(mat); Destroy(gameObject); return; }
            k = Mathf.Max(0f, k);
            transform.localScale = Vector3.Lerp(startScale, endScale, Mathf.Sqrt(k));
            mat.color = new Color(color.r, color.g, color.b, color.a * (1f - k * k));
        }
    }
}
