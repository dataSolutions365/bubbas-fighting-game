using UnityEngine;

namespace Bubba.Gorilla
{
    /// A little planet Earth, far above the arena, for the hedgehog to run around.
    public class GorillaGlobe : MonoBehaviour
    {
        public const float Radius = 3.4f;
        public static readonly Vector3 Home = new Vector3(0f, 400f, 0f);

        public static GorillaGlobe Create()
        {
            var root = new GameObject("Globe").AddComponent<GorillaGlobe>();
            root.transform.position = Home;
            var earth = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(earth.GetComponent<Collider>());
            earth.transform.SetParent(root.transform, false);
            earth.transform.localScale = Vector3.one * Radius * 2f;
            var mat = earth.GetComponent<Renderer>().material;
            mat.mainTexture = GorillaStage.Make("earth", 512, (u, v) =>
            {
                // Sample noise on the sphere itself so there is no seam.
                float a = u * Mathf.PI * 2f, b = (v - 0.5f) * Mathf.PI;
                var p = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b)) * 1.6f + Vector3.one * 7f;
                float N(float s) => (Mathf.PerlinNoise(p.x * s, p.y * s) + Mathf.PerlinNoise(p.y * s + 5f, p.z * s) + Mathf.PerlinNoise(p.z * s, p.x * s + 9f)) / 3f;
                float land = N(1.3f) * 0.7f + N(4f) * 0.3f, cloud = N(2.6f) * 0.6f + N(7f) * 0.4f;
                var c = land > 0.5f ? Color.Lerp(new Color(0.16f, 0.4f, 0.14f), new Color(0.55f, 0.45f, 0.26f), (land - 0.5f) * 7f)
                                    : Color.Lerp(new Color(0.02f, 0.1f, 0.32f), new Color(0.07f, 0.32f, 0.55f), land * 2f);
                if (Mathf.Abs(v - 0.5f) > 0.43f) c = new Color(0.9f, 0.94f, 1f);
                return Color.Lerp(c, Color.white, Mathf.Clamp01((cloud - 0.54f) * 6f) * 0.8f);
            });
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.25f);
            var stars = GorillaStage.Particles(root.transform, Vector3.zero, GorillaStage.Soft(), true);
            var m = stars.main; m.startLifetime = 999f; m.startSpeed = 0f; m.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
            var sh = stars.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 60f; sh.radiusThickness = 0.1f;
            var e = stars.emission; e.enabled = false;
            stars.Emit(500);
            return root;
        }

        private void Update() { if (GorillaClock.Frozen) return; transform.Rotate(0f, -25f * Time.deltaTime, 0f); }
    }
}
