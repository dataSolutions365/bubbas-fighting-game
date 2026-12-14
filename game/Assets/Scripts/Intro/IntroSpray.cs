using UnityEngine;

namespace Bubba.Intro
{
    /// Water thrown up from a wet street: a ring of drops that fly out low and fall back.
    public class IntroSpray : MonoBehaviour
    {
        private Vector3 velocity;
        private float age, life;
        private Material mat;
        private static Material shared;

        public static void Burst(Vector3 at, float size)
        {
            if (shared == null) shared = new Material(Shader.Find("Sprites/Default"));
            for (int i = 0; i < 70; i++)
            {
                float ang = Random.value * Mathf.PI * 2f;
                Vector3 out_ = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "Spray";
                Destroy(go.GetComponent<Collider>());
                go.transform.position = at + out_ * Random.Range(0.1f, 0.4f) * size;
                go.transform.localScale = Vector3.one * Random.Range(0.025f, 0.06f) * size;
                var d = go.AddComponent<IntroSpray>();
                d.velocity = out_ * Random.Range(2.5f, 6f) * size + Vector3.up * Random.Range(1.5f, 4.5f) * size;
                d.life = Random.Range(0.5f, 0.9f);
                var r = go.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                d.mat = new Material(shared) { color = new Color(0.78f, 0.86f, 1f, 0.75f) };
                r.sharedMaterial = d.mat;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            velocity.y -= 12f * dt;
            transform.position += velocity * dt;
            // Stretched along the way it flies, like a streak of water.
            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
            var sc = transform.localScale; sc.z = sc.x * (1f + velocity.magnitude * 0.6f); transform.localScale = sc;
            mat.color = new Color(0.78f, 0.86f, 1f, 0.75f * (1f - age / life));
            if (age >= life || transform.position.y < -0.1f) { Destroy(mat); Destroy(gameObject); }
        }
    }
}
