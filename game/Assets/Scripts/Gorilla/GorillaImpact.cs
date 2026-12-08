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

        public void DustRing(Vector3 at)
        {
            for (int i = 0; i < 90; i++)
            {
                float a = i / 90f * Mathf.PI * 2f + Random.Range(-0.05f, 0.05f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                puff.Emit(new ParticleSystem.EmitParams
                {
                    position = at + dir * 0.4f,
                    velocity = dir * Random.Range(2.5f, 5f) + Vector3.up * Random.Range(0.4f, 1.6f),
                    startSize = Random.Range(0.12f, 0.4f),
                    startLifetime = Random.Range(0.3f, 0.7f),
                    startColor = new Color(0.6f, 0.58f, 0.54f, 0.35f),
                }, 1);
            }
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
