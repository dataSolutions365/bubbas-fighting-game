using UnityEngine;

namespace Bubba.Gorilla
{
    /// Something thrown at the other fighter: Metal Zinc's spinning saw blade or Sir Aurelius's javelin.
    /// It flies straight at chest height; ducking under it or jumping over it gets out of the way.
    public class GorillaThrownProp : MonoBehaviour
    {
        public enum Kind { Saw, Javelin }

        private GorillaFighter thrower;
        private Kind kind;
        private Vector3 velocity;
        private float born, size, life;
        private Transform look;
        private bool done;

        /// The javelin model from Resources (head at +Z), or null: a stand-in made of shapes.
        public static GameObject JavelinPrefab() => Resources.Load<GameObject>("SirAurelius/Javelin");

        /// A javelin model to hold in the hand before the throw (head at +Z). Destroy it when thrown.
        public static Transform MakeJavelin(float size)
        {
            var root = new GameObject("Javelin").transform;
            var prefab = JavelinPrefab();
            if (prefab != null)
            {
                var m = Instantiate(prefab, root, false);
                foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            else
            {
                Part(root, PrimitiveType.Cylinder, new Color(0.35f, 0.12f, 0.45f), Vector3.zero, new Vector3(0.04f, 0.9f, 0.04f), new Vector3(90f, 0f, 0f));
                Part(root, PrimitiveType.Cube, new Color(1f, 0.8f, 0.3f), new Vector3(0f, 0f, 0.95f), new Vector3(0.02f, 0.12f, 0.22f), Vector3.zero);
            }
            root.localScale = Vector3.one * size;
            return root;
        }

        public static void Throw(GorillaFighter thrower, Kind kind, Vector3 from, Vector3 dir, float size)
        {
            var go = new GameObject(kind == Kind.Saw ? "Saw blade" : "Javelin");
            go.transform.position = from;
            var p = go.AddComponent<GorillaThrownProp>();
            p.thrower = thrower; p.kind = kind; p.born = GorillaClock.time; p.size = size;
            p.velocity = dir * (kind == Kind.Saw ? 12f : 17f);
            p.life = kind == Kind.Saw ? 1.2f : 1f;
            var sprite = Shader.Find("Sprites/Default");
            if (kind == Kind.Saw)
            {
                p.look = MakeSaw(go.transform, size);
                var trail = go.AddComponent<TrailRenderer>();
                trail.time = 0.12f;
                trail.widthMultiplier = 0.22f * size;
                trail.material = new Material(sprite);
                trail.startColor = new Color(1f, 0.85f, 0.5f, 0.6f);
                trail.endColor = new Color(1f, 0.5f, 0.1f, 0f);
            }
            else
            {
                p.look = MakeJavelin(size);
                p.look.SetParent(go.transform, false);
                go.transform.rotation = Quaternion.LookRotation(dir);
                var trail = go.AddComponent<TrailRenderer>();
                trail.time = 0.15f;
                trail.widthMultiplier = 0.08f * size;
                trail.material = new Material(sprite);
                trail.startColor = new Color(1f, 0.85f, 0.35f, 0.7f);
                trail.endColor = new Color(1f, 0.85f, 0.35f, 0f);
            }
        }

        /// A steel saw disc with a darker hub and twelve teeth, lying flat (spin it about its local up).
        public static Transform MakeSaw(Transform parent, float size)
        {
            var look = new GameObject("Spin").transform;
            look.SetParent(parent, false);
            Part(look, PrimitiveType.Cylinder, new Color(0.78f, 0.8f, 0.86f), Vector3.zero, new Vector3(0.55f, 0.012f, 0.55f), Vector3.zero, 0.85f);
            Part(look, PrimitiveType.Cylinder, new Color(0.25f, 0.22f, 0.3f), Vector3.zero, new Vector3(0.16f, 0.02f, 0.16f), Vector3.zero, 0.6f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f;
                var tooth = Part(look, PrimitiveType.Cube, new Color(0.85f, 0.87f, 0.92f), Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 0.29f),
                    new Vector3(0.05f, 0.012f, 0.07f), new Vector3(0f, a + 30f, 0f), 0.85f);
                tooth.name = "Tooth";
            }
            look.localScale = Vector3.one * size;
            return look;
        }

        /// A coloured shape with no collider, for props built from primitives.
        public static Transform MakePart(Transform parent, PrimitiveType type, Color c, Vector3 at, Vector3 scale, Vector3 euler, float shine = 0.3f) =>
            Part(parent, type, c, at, scale, euler, shine);

        private static Transform Part(Transform parent, PrimitiveType type, Color c, Vector3 at, Vector3 scale, Vector3 euler, float shine = 0.3f)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.transform.localRotation = Quaternion.Euler(euler);
            g.transform.localScale = scale;
            var shader = Shader.Find("Standard");
            var m = new Material(shader != null ? shader : Shader.Find("Sprites/Default")) { color = c };
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", shine);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", shine);
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g.transform;
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            if (done) return;
            float dt = Time.deltaTime;
            transform.position += velocity * dt;
            if (kind == Kind.Saw)
            {
                look.Rotate(0f, 1440f * dt, 0f, Space.Self);
                if (Random.value < 0.5f) GorillaSuperFx.Streak(transform.position, transform.position - velocity.normalized * 0.4f * size + Random.insideUnitSphere * 0.15f,
                    new Color(1f, 0.75f, 0.3f), 0.03f * size, 0.12f);
            }
            var target = thrower != null ? thrower.opponent : null;
            if (target != null)
            {
                Vector3 p = transform.position, root = target.transform.position;
                float top = root.y + target.height * 0.95f, bottom = root.y + target.height * 0.25f;
                if (target.body != null) { top += target.body.localPosition.y; bottom += target.body.localPosition.y; }
                Vector3 flatGap = p - root; flatGap.y = 0f;
                if (flatGap.magnitude < 0.45f * target.scale + 0.15f * size && p.y < top && p.y > bottom && thrower.ThrownPropReached(target, p, kind == Kind.Saw))
                {
                    GorillaSuperFx.Flash(p, kind == Kind.Saw ? new Color(1f, 0.8f, 0.4f) : new Color(1f, 0.85f, 0.35f), 0.6f * size, 0.2f);
                    done = true;
                    Destroy(gameObject);
                    return;
                }
            }
            if (GorillaClock.time - born > life) Destroy(gameObject);
        }
    }
}
