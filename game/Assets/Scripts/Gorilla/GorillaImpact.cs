using UnityEngine;

namespace Bubba.Gorilla
{
    /// Thuds, whooshes and a puff of dust or sweat when hits land. The sounds
    /// are made in code, so no audio files are needed.
    public class GorillaImpact : MonoBehaviour
    {
        private AudioSource source;
        private AudioClip light, heavy, block, slam;
        private AudioClip smack, crack, clack, whoosh;
        private ParticleSystem puff;
        private ParticleSystem sparks;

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

            // The slap of skin and the crack of a big hit are layered on top of the thud.
            smack = Smack("smack", 0.09f, 2600f, 70f);
            crack = Smack("crack", 0.16f, 5200f, 38f);
            clack = Clack();
            whoosh = Whoosh();
            sparks = MakeSparks(transform);
        }

        /// Bright streaks that fly out of the spot where a hit lands. They stretch along the way
        /// they fly, so they read as sparks and not as dots.
        private static ParticleSystem MakeSparks(Transform parent)
        {
            var go = new GameObject("Hit sparks");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.playOnAwake = false; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startSpeed = 0f;
            main.startSize = 0.05f;
            main.gravityModifier = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            // Sparks keep flying through the hit freeze.
            main.useUnscaledTime = true;
            var em = ps.emission; em.enabled = false;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f;
            r.lengthScale = 2f;
            var shader = Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader != null) r.material = new Material(shader) { mainTexture = GorillaStage.Soft() };
            return ps;
        }

        /// A hit landing at `at`, pushing along dir (flat): a burst of sparks thrown out mostly
        /// the way the hit goes, and a quick flash. Blocks spark blue-white and smaller.
        public void Sparks(Vector3 at, Vector3 dir, float damage, bool blocked)
        {
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.right;
            var cam = Camera.main;
            // Pull it toward the camera a little so the body doesn't hide it.
            if (cam != null) at += (cam.transform.position - at).normalized * 0.35f;
            float k = blocked ? 0.45f : Mathf.Clamp(damage / 12f, 0.35f, 1.4f);
            int n = Mathf.RoundToInt((blocked ? 14 : 18) + 26 * k);
            Color hot = blocked ? new Color(0.65f, 0.85f, 1f) : new Color(1f, 0.85f, 0.45f);
            for (int i = 0; i < n; i++)
            {
                // A cone around the hit direction, with some flying every which way.
                Vector3 v = Vector3.Slerp(dir, Random.onUnitSphere, Random.value < 0.75f ? Random.Range(0.25f, 0.7f) : 1f).normalized;
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.04f,
                    velocity = v * Random.Range(4f, 10f) * Mathf.Lerp(0.8f, 1.25f, k),
                    startSize = Random.Range(0.06f, 0.12f) * Mathf.Lerp(0.8f, 1.3f, k),
                    startLifetime = Random.Range(0.15f, 0.32f) * Mathf.Lerp(0.8f, 1.3f, k),
                    startColor = Color.Lerp(hot, Color.white, Random.value * 0.6f),
                }, 1);
            }
            // A few bigger, slower embers for heavy hits.
            if (!blocked && damage >= 9f)
            {
                for (int i = 0; i < 8; i++)
                {
                    sparks.Emit(new ParticleSystem.EmitParams
                    {
                        position = at,
                        velocity = (dir + Random.insideUnitSphere * 0.8f).normalized * Random.Range(1.5f, 3.5f),
                        startSize = Random.Range(0.12f, 0.2f),
                        startLifetime = Random.Range(0.25f, 0.45f),
                        startColor = new Color(1f, 0.6f, 0.25f, 0.9f),
                    }, 1);
                }
            }
            // A tight, bright core where it lands (sparks, not a flash ball, so nothing grey hangs in the air).
            for (int i = 0; i < 6; i++)
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = Random.insideUnitSphere * 0.6f,
                    startSize = Random.Range(0.18f, 0.28f) * Mathf.Lerp(0.7f, 1.2f, Mathf.Min(1f, k)),
                    startLifetime = Random.Range(0.06f, 0.1f),
                    startColor = Color.Lerp(hot, Color.white, 0.7f),
                }, 1);
        }

        /// The swish of an arm or leg cutting the air when an attack starts.
        /// weight: about 1 for a jab, 2 or more for a big swing.
        public void Whoosh(float weight)
        {
            source.pitch = Random.Range(1.05f, 1.2f) / Mathf.Lerp(1f, 1.5f, Mathf.InverseLerp(1f, 3f, weight));
            source.PlayOneShot(whoosh, Mathf.Clamp(0.12f + 0.08f * weight, 0.12f, 0.4f));
        }

        public void Hit(Vector3 at, float damage, bool blocked)
        {
            source.pitch = Random.Range(0.9f, 1.1f);
            float loud = Mathf.Clamp(0.45f + damage * 0.04f, 0.45f, 1f);
            source.PlayOneShot(blocked ? block : damage >= 9f ? heavy : light, loud);
            // The sharp front of the hit: a slap for light hits, a crack for heavy ones, a clack on the guard.
            if (blocked) source.PlayOneShot(clack, 0.55f);
            else source.PlayOneShot(damage >= 9f ? crack : smack, Mathf.Clamp(0.35f + damage * 0.04f, 0.35f, 0.85f));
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
            StartCoroutine(Flash(at, Color.white, 1f, 0.2f));
        }

        /// A bright ball that pops out and fades. size: 1 = the bite's flash.
        private System.Collections.IEnumerator Flash(Vector3 at, Color color, float size, float life)
        {
            if (flashMat == null) flashMat = new Material(Shader.Find("Sprites/Default"));
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Hit flash";
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.material = flashMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.position = at;
            // real time, so it still shows during the hit freeze and slow motion
            for (float t = 0f; t < life; t += Time.unscaledDeltaTime)
            {
                float k = t / life;
                go.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.6f, Mathf.Sqrt(k)) * size;
                r.material.color = new Color(color.r, color.g, color.b, 0.9f * (1f - k) * (1f - k));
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

        /// A sharp slap: bright noise that hits instantly and dies within a few hundredths of a second.
        /// tone: how bright (Hz, roughly), fade: how fast it dies.
        private static AudioClip Smack(string name, float seconds, float tone, float fade)
        {
            const int rate = 44100;
            var data = new float[(int)(seconds * rate)];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f, prev = 0f;
            float a = Mathf.Clamp01(2f * Mathf.PI * tone / rate);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float n = (float)rng.NextDouble() * 2f - 1f;
                lp += (n - lp) * a;               // soften the hiss
                float hp = lp - prev; prev = lp;  // and take out the rumble, so it snaps
                float body = Mathf.Sin(2f * Mathf.PI * 180f * t) * Mathf.Exp(-t * fade * 0.8f) * 0.35f;
                float attack = Mathf.Clamp01(i / 30f);
                float end = Mathf.Clamp01((data.Length - i) / 300f);
                data[i] = Mathf.Clamp((hp * 3.5f + lp * 0.7f) * Mathf.Exp(-t * fade) + body, -1f, 1f) * attack * end;
            }
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// A hard, hollow knock: fists or claws hitting a raised guard.
        private static AudioClip Clack()
        {
            const int rate = 44100;
            var data = new float[rate * 12 / 100];
            var rng = new System.Random(3);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float ring = Mathf.Sin(2f * Mathf.PI * 740f * t) * Mathf.Exp(-t * 55f) + Mathf.Sin(2f * Mathf.PI * 1210f * t) * Mathf.Exp(-t * 80f) * 0.5f;
                float knock = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 160f);
                data[i] = Mathf.Clamp(ring * 0.5f + knock * 0.6f, -1f, 1f) * Mathf.Clamp01((data.Length - i) / 300f);
            }
            var c = AudioClip.Create("guard clack", data.Length, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        /// Air rushing past: noise that swells and fades, sweeping from low to high.
        private static AudioClip Whoosh()
        {
            const int rate = 44100;
            const float seconds = 0.22f;
            var data = new float[(int)(seconds * rate)];
            var rng = new System.Random(9);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate, k = t / seconds;
                float cutoff = Mathf.Lerp(500f, 2400f, k);
                float a = Mathf.Clamp01(2f * Mathf.PI * cutoff / rate);
                float n = (float)rng.NextDouble() * 2f - 1f;
                lp += (n - lp) * a;
                lp2 += (lp - lp2) * a;
                float swell = Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.7f)); // rises fast, fades out
                data[i] = Mathf.Clamp(((lp - lp2) * 2.5f + lp2) * swell, -1f, 1f);
            }
            var c = AudioClip.Create("whoosh", data.Length, 1, rate, false);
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
