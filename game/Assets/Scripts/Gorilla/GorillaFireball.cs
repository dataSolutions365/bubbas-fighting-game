using UnityEngine;

namespace Bubba.Gorilla
{
    /// The Fire King's fireball: a glowing ball of flame that flies straight at chest height,
    /// leaving fire behind it. Ducking under it or jumping over it gets out of the way.
    public class GorillaFireball : MonoBehaviour
    {
        private const float Speed = 11f, Life = 1.3f;
        private GorillaFighter thrower;
        private Vector3 velocity;
        private float born, size;
        private Transform core, glow;
        private Material coreMat, glowMat;
        private ParticleSystem fire;
        private Light lamp;

        public static void Throw(GorillaFighter thrower, Vector3 from, Vector3 dir, float size)
        {
            var go = new GameObject("Fireball");
            go.transform.position = from;
            var f = go.AddComponent<GorillaFireball>();
            f.thrower = thrower; f.velocity = dir * Speed; f.born = GorillaClock.time; f.size = size;
            var sprite = Shader.Find("Sprites/Default");
            f.coreMat = new Material(sprite) { color = new Color(1f, 0.9f, 0.55f, 1f) };
            f.glowMat = new Material(sprite) { color = new Color(1f, 0.38f, 0.05f, 0.55f) };
            f.core = Ball(go.transform, 0.2f * size, f.coreMat);
            f.glow = Ball(go.transform, 0.38f * size, f.glowMat);
            // Flames streaming off it (world space, so they trail behind as it flies).
            f.fire = GorillaStage.Flames(go.transform, Vector3.zero, Vector3.one * 0.18f * size, 110f, 0.32f * size);
            var lightGo = new GameObject("Fireball light");
            lightGo.transform.SetParent(go.transform, false);
            f.lamp = lightGo.AddComponent<Light>();
            f.lamp.type = LightType.Point;
            f.lamp.color = new Color(1f, 0.5f, 0.15f);
            f.lamp.range = 3.5f * size;
            f.lamp.intensity = 2.5f;
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.18f;
            trail.widthMultiplier = 0.3f * size;
            trail.material = new Material(sprite);
            trail.startColor = new Color(1f, 0.55f, 0.1f, 0.7f);
            trail.endColor = new Color(0.8f, 0.1f, 0f, 0f);
        }

        private static Transform Ball(Transform parent, float diameter, Material m)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(parent, false);
            b.transform.localScale = Vector3.one * diameter;
            var r = b.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return b.transform;
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return; // online, waiting for the other player: nothing moves
            transform.position += velocity * Time.deltaTime;
            // It flickers: the glow swells and shrinks a little, the light with it.
            float flick = 1f + 0.12f * Mathf.Sin(GorillaClock.time * 37f) + 0.08f * Mathf.Sin(GorillaClock.time * 23f + 1.3f);
            if (glow != null) glow.localScale = Vector3.one * 0.38f * size * flick;
            if (core != null) core.localScale = Vector3.one * 0.2f * size * (2f - flick);
            if (lamp != null) lamp.intensity = 2.5f * flick;
            var target = thrower != null ? thrower.opponent : null;
            if (target != null)
            {
                Vector3 p = transform.position, root = target.transform.position;
                float top = root.y + target.height * 0.95f, bottom = root.y + target.height * 0.25f;
                if (target.body != null) { top += target.body.localPosition.y; bottom += target.body.localPosition.y; }
                Vector3 flatGap = p - root; flatGap.y = 0f;
                if (flatGap.magnitude < 0.45f * target.scale && p.y < top && p.y > bottom && thrower.FireballReached(target, p))
                {
                    GoOut(true);
                    return;
                }
            }
            if (GorillaClock.time > born + Life) GoOut(false);
        }

        /// Burst on a hit; fizzle in a puff when it flies too far.
        private void GoOut(bool hit)
        {
            GorillaSuperFx.Flash(transform.position, new Color(1f, 0.45f, 0.08f), hit ? 0.55f * size : 0.35f * size, 0.2f);
            if (fire != null)
            {
                // Let the flames already in the air burn out instead of vanishing.
                fire.transform.SetParent(null, true);
                fire.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(fire.gameObject, 1.2f);
                fire = null;
            }
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (coreMat != null) Destroy(coreMat);
            if (glowMat != null) Destroy(glowMat);
            var t = GetComponent<TrailRenderer>();
            if (t != null && t.material != null) Destroy(t.material);
        }
    }
}
