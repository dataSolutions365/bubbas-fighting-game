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
                s.Init(color, 0.22f + i * 0.04f, new Vector3(0.3f, 0.06f, 1f) * scale, new Vector3(1.6f, 0.012f, 1f) * scale);
                s.born = Time.time + i * 0.03f;
            }
        }

        /// A burst of dark smoke about the size of a fighter.
        public static void Puff(Vector3 where, float height)
        {
            for (int i = 0; i < 12; i++)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(b.GetComponent<Collider>());
                b.name = "Smoke";
                b.transform.position = where + Vector3.Scale(Random.insideUnitSphere, new Vector3(0.35f, 0.6f, 0.35f)) * height;
                var s = b.AddComponent<GorillaSlash>();
                float r = Random.Range(0.18f, 0.32f) * height;
                s.Init(new Color(0.08f, 0.07f, 0.08f, 0.75f), Random.Range(0.4f, 0.6f), Vector3.one * r, Vector3.one * r * 2.2f);
            }
        }

        private void Init(Color c, float seconds, Vector3 from, Vector3 to)
        {
            color = c;
            mat = NewMat(c);
            GetComponent<Renderer>().sharedMaterial = mat;
            GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            born = Time.time;
            life = seconds;
            startScale = from; endScale = to;
            transform.localScale = from;
        }

        private void Update()
        {
            float k = (Time.time - born) / life;
            if (k >= 1f) { Destroy(mat); Destroy(gameObject); return; }
            k = Mathf.Max(0f, k);
            transform.localScale = Vector3.Lerp(startScale, endScale, Mathf.Sqrt(k));
            mat.color = new Color(color.r, color.g, color.b, color.a * (1f - k * k));
        }
    }
}
