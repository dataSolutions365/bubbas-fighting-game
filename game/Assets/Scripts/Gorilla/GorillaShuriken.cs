using UnityEngine;

namespace Bubba.Gorilla
{
    /// A spinning throwing star from the hooded warrior's Shuriken special.
    /// Flies straight; ducking under it or jumping over it gets out of the way.
    public class GorillaShuriken : MonoBehaviour
    {
        private const float Speed = 16f, Life = 1.1f;
        private GorillaFighter thrower;
        private Vector3 velocity;
        private float born, size;
        private int index;
        private Material steel;

        public static void Throw(GorillaFighter thrower, Vector3 from, Vector3 dir, float size, int index)
        {
            var go = new GameObject("Shuriken");
            go.transform.position = from;
            var s = go.AddComponent<GorillaShuriken>();
            s.thrower = thrower; s.velocity = dir * Speed; s.born = GorillaClock.time; s.size = size; s.index = index;
            s.steel = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.78f, 0.8f, 0.85f) };
            if (s.steel.HasProperty("_Metallic")) s.steel.SetFloat("_Metallic", 0.8f);
            if (s.steel.HasProperty("_Smoothness")) s.steel.SetFloat("_Smoothness", 0.7f);
            // Four points: two thin crossed blades, plus a small hub.
            for (int i = 0; i < 2; i++)
            {
                var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(blade.GetComponent<Collider>());
                blade.transform.SetParent(go.transform, false);
                blade.transform.localRotation = Quaternion.Euler(0f, 0f, 45f + i * 90f);
                blade.transform.localScale = new Vector3(0.26f, 0.05f, 0.012f) * size;
                blade.GetComponent<Renderer>().sharedMaterial = s.steel;
            }
            var hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(hub.GetComponent<Collider>());
            hub.transform.SetParent(go.transform, false);
            hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            hub.transform.localScale = new Vector3(0.07f, 0.008f, 0.07f) * size;
            hub.GetComponent<Renderer>().sharedMaterial = s.steel;
            // Flat face toward the camera side, spinning like a saw.
            go.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.12f;
            trail.widthMultiplier = 0.07f * size;
            trail.material = new Material(Shader.Find("Sprites/Default"));
            trail.startColor = new Color(1f, 1f, 1f, 0.6f);
            trail.endColor = new Color(1f, 1f, 1f, 0f);
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            transform.position += velocity * Time.deltaTime;
            transform.Rotate(0f, 0f, 1800f * Time.deltaTime, Space.Self);
            var target = thrower != null ? thrower.opponent : null;
            if (target != null)
            {
                Vector3 p = transform.position, root = target.transform.position;
                float top = root.y + target.height * 0.95f, bottom = root.y + target.height * 0.25f;
                if (target.body != null) { top += target.body.localPosition.y; bottom += target.body.localPosition.y; }
                Vector3 flatGap = p - root; flatGap.y = 0f;
                if (flatGap.magnitude < 0.38f * target.scale && p.y < top && p.y > bottom)
                {
                    if (thrower.StarReached(target, p, index)) { Destroy(gameObject); return; }
                }
            }
            if (GorillaClock.time > born + Life) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (steel != null) Destroy(steel);
            var t = GetComponent<TrailRenderer>();
            if (t != null && t.material != null) Destroy(t.material);
        }
    }
}
