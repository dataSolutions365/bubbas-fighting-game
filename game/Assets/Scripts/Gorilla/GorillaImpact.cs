using UnityEngine;

namespace Bubba.Gorilla
{
    /// Thuds, whooshes and a puff of dust or sweat when hits land. The sounds
    /// are made in code, so no audio files are needed.
    public class GorillaImpact : MonoBehaviour
    {
        private AudioSource source;
        private AudioClip light, heavy, block, slam;
        private ParticleSystem puff;

        private void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            light = Thud("light hit", 0.13f, 150f, 0.55f, 34f);
            heavy = Thud("heavy hit", 0.28f, 85f, 0.5f, 16f);
            block = Thud("blocked hit", 0.1f, 260f, 0.25f, 45f);
            slam = Thud("body slam", 0.6f, 48f, 0.45f, 8f);

            var go = new GameObject("Impact puff");
            go.transform.SetParent(transform, false);
            puff = go.AddComponent<ParticleSystem>();
            puff.Stop();
            var main = puff.main;
            main.playOnAwake = false; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.045f);
            main.startColor = new Color(0.95f, 0.95f, 0.9f, 0.45f);
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = puff.emission; em.enabled = false;
            var shape = puff.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.08f;
            var shader = Shader.Find("Sprites/Default");
            if (shader != null) go.GetComponent<ParticleSystemRenderer>().material = new Material(shader) { mainTexture = GorillaStage.Soft() };
        }

        public void Hit(Vector3 at, float damage, bool blocked)
        {
            source.pitch = Random.Range(0.9f, 1.1f);
            source.PlayOneShot(blocked ? block : damage >= 9f ? heavy : light, Mathf.Clamp(0.45f + damage * 0.04f, 0.45f, 1f));
            puff.transform.position = at;
            puff.Emit(blocked ? 4 : Mathf.Clamp(Mathf.RoundToInt(damage * 2.5f), 6, 40));
        }

        public void Slam(Vector3 at)
        {
            source.pitch = 1f;
            source.PlayOneShot(slam, 1f);
            puff.transform.position = at;
            puff.Emit(50);
        }

        /// size: 1 = normal, bigger for the dino's stomps (more dust, thicker, flies further).
        public void DustRing(Vector3 at, float size = 1f)
        {
            int n = Mathf.RoundToInt(90 * size);
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f + Random.Range(-0.05f, 0.05f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                puff.Emit(new ParticleSystem.EmitParams
                {
                    position = at + dir * 0.4f,
                    velocity = dir * Random.Range(2.5f, 5f) * size + Vector3.up * Random.Range(0.4f, 1.6f) * size,
                    startSize = Random.Range(0.12f, 0.4f) * size,
                    startLifetime = Random.Range(0.3f, 0.7f),
                    startColor = new Color(0.6f, 0.58f, 0.54f, Mathf.Min(0.6f, 0.35f * size)),
                }, 1);
            }
        }

        private AudioClip snap;
        private Material flashMat;

        /// Jaws snapping shut: a sharp crack, a white flash where the teeth meet, and white sparks
        /// thrown out in two arcs (the top and bottom row of teeth).
        public void Bite(Vector3 at)
        {
            if (snap == null) snap = Snap();
            source.pitch = Random.Range(0.95f, 1.05f);
            source.PlayOneShot(snap, 1f);
            source.PlayOneShot(heavy, 0.7f);
            var cam = Camera.main;
            Vector3 right = cam != null ? cam.transform.right : Vector3.right;
            // The teeth meet on the near side of the other fighter's body: pull it out toward the camera
            // so their body doesn't hide it.
            if (cam != null) at += (cam.transform.position - at).normalized * 1f;
            Vector3 up = Vector3.up;
            for (int row = -1; row <= 1; row += 2)
            {
                for (int i = 0; i < 9; i++)
                {
                    float a = Mathf.Lerp(-1f, 1f, i / 8f);
                    // each tooth mark flies out from its place on the arc
                    Vector3 dir = (right * a * 1.2f + up * row * (1.2f - a * a * 0.6f)).normalized;
                    puff.Emit(new ParticleSystem.EmitParams
                    {
                        position = at + up * row * 0.06f + right * a * 0.12f,
                        velocity = dir * Random.Range(3.5f, 5.5f),
                        startSize = Random.Range(0.05f, 0.09f),
                        startLifetime = Random.Range(0.18f, 0.3f),
                        startColor = new Color(1f, 1f, 0.96f, 0.95f),
                    }, 1);
                }
            }
            puff.transform.position = at;
            puff.Emit(14);
            StartCoroutine(Flash(at));
        }

        private System.Collections.IEnumerator Flash(Vector3 at)
        {
            if (flashMat == null) flashMat = new Material(Shader.Find("Sprites/Default"));
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Bite flash";
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.material = flashMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.position = at;
            const float life = 0.2f;
            // real time, so it still shows during the hit freeze and slow motion
            for (float t = 0f; t < life; t += Time.unscaledDeltaTime)
            {
                float k = t / life;
                go.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.6f, Mathf.Sqrt(k));
                r.material.color = new Color(1f, 1f, 1f, 0.9f * (1f - k) * (1f - k));
                yield return null;
            }
            Destroy(go);
        }

        /// A sharp crack: a click of noise with a high ring that dies away fast.
        private static AudioClip Snap()
        {
            const int rate = 44100;
            var data = new float[rate * 18 / 100];
            var rng = new System.Random(11);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 90f);
                float ring = Mathf.Sin(2f * Mathf.PI * 1900f * t) * Mathf.Exp(-t * 60f) + Mathf.Sin(2f * Mathf.PI * 620f * t) * Mathf.Exp(-t * 35f) * 0.6f;
                data[i] = Mathf.Clamp(noise * 0.9f + ring * 0.45f, -1f, 1f) * Mathf.Clamp01((data.Length - i) / 300f);
            }
            var c = AudioClip.Create("bite snap", data.Length, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        private AudioClip crash;

        /// Crunching metal.
        public void Crash()
        {
            if (crash == null)
            {
                const int rate = 44100;
                var data = new float[rate * 6 / 10];
                var rng = new System.Random(5);
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)rate, ring = 0f;
                    foreach (float f in new[] { 310f, 523f, 870f, 1430f, 2210f }) ring += Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * (5f + f * 0.006f));
                    data[i] = Mathf.Clamp((ring * 0.13f + ((float)rng.NextDouble() * 2f - 1f) * 0.45f * Mathf.Exp(-t * 14f)) * Mathf.Clamp01((data.Length - i) / 900f), -1f, 1f);
                }
                crash = AudioClip.Create("crash", data.Length, 1, rate, false);
                crash.SetData(data, 0);
            }
            source.PlayOneShot(crash, 0.6f);
        }

        /// Two-tone car alarm.
        public static AudioClip Horn()
        {
            const int rate = 22050;
            var data = new float[rate * 8 / 10];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                data[i] = t % 0.4f < 0.28f ? Mathf.Sign(Mathf.Sin(2f * Mathf.PI * (t < 0.4f ? 440f : 554f) * t)) * 0.4f : 0f;
            }
            var c = AudioClip.Create("car alarm", data.Length, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        /// A short drum-like thud: a falling low tone plus a smack of noise.
        private static AudioClip Thud(string name, float seconds, float pitch, float noise, float fade)
        {
            const int rate = 44100;
            var data = new float[(int)(seconds * rate)];
            var rng = new System.Random(name.GetHashCode());
            float phase = 0f, smooth = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                phase += 2f * Mathf.PI * pitch * (1f + 1.5f * Mathf.Exp(-t * 50f)) / rate;
                smooth = Mathf.Lerp(smooth, (float)rng.NextDouble() * 2f - 1f, 0.35f);
                float end = Mathf.Clamp01((data.Length - i) / 400f);
                data[i] = end * Mathf.Clamp(Mathf.Sin(phase) * Mathf.Exp(-t * fade) * 0.8f + smooth * noise * Mathf.Exp(-t * fade * 2.5f), -1f, 1f);
            }
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
