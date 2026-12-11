using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Bubba.Intro
{
    /// The intro's soundtrack, made entirely in code (no outside music or samples, so nothing to license):
    /// a low rumble, booms, deep brass-like "braams", risers, whooshes, a drum beat for the fight montage,
    /// and punchy hit sounds. The music follows a cue list that matches the film's fixed timeline;
    /// hit sounds play whenever a hit really lands.
    public class IntroSound : MonoBehaviour
    {
        public const int Rate = 44100;
        public enum Cue { Rumble, Boom, BigBoom, Braam, BossBraam, Riser, Whoosh, Taiko, Beat, Crash, Heartbeat }

        private struct Event { public Cue cue; public float at, length, size; }
        private readonly List<Event> events = new List<Event>();
        private readonly List<(float at, bool heavy)> hits = new List<(float, bool)>();
        private float[] music;
        private float[] hitHeavy, hitLight;
        private AudioSource musicSource, sfx;
        private System.Random rng = new System.Random(7);

        public void Add(Cue cue, float at, float length = 1f, float size = 1f) => events.Add(new Event { cue = cue, at = at, length = length, size = size });

        /// Renders the music bed for the whole film.
        public void Build(float seconds)
        {
            music = new float[Mathf.CeilToInt(seconds * Rate) + Rate];
            foreach (var e in events)
            {
                int start = Mathf.Max(0, Mathf.RoundToInt(e.at * Rate));
                switch (e.cue)
                {
                    case Cue.Rumble: Rumble(start, e.length, e.size); break;
                    case Cue.Boom: Boom(start, e.size * 0.6f, 1.2f); break;
                    case Cue.BigBoom: Boom(start, e.size, 2.6f); Crash(start, 0.35f * e.size); break;
                    case Cue.Braam: Braam(start, e.length, 55f, e.size); break;
                    case Cue.BossBraam: Braam(start, e.length, 41.2f, e.size); Braam(start, e.length, 61.7f, e.size * 0.5f); break;
                    case Cue.Riser: Riser(start, e.length, e.size); break;
                    case Cue.Whoosh: Whoosh(start, e.length, e.size); break;
                    case Cue.Taiko: Tom(start, 70f, e.size); break;
                    case Cue.Beat: Beat(start, e.length, e.size); break;
                    case Cue.Crash: Crash(start, e.size); break;
                    case Cue.Heartbeat: Tom(start, 48f, e.size); Tom(start + Rate / 6, 44f, e.size * 0.7f); break;
                }
            }
            hitHeavy = Hit(true);
            hitLight = Hit(false);
        }

        /// Starts the music (live playback, not while recording frames).
        public void Play()
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            sfx = gameObject.AddComponent<AudioSource>();
            var clip = AudioClip.Create("Intro music", music.Length, 1, Rate, false);
            clip.SetData(Limit(music, 0.9f), 0);
            musicSource.clip = clip;
            musicSource.volume = 0.9f;
            musicSource.Play();
        }

        public void Stop(float fade)
        {
            if (musicSource != null) StartCoroutine(FadeOut(fade));
        }

        private System.Collections.IEnumerator FadeOut(float seconds)
        {
            float v = musicSource.volume;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                musicSource.volume = v * (1f - t / seconds);
                yield return null;
            }
            musicSource.Stop();
        }

        /// A hit landed at film time t.
        public void HitAt(float t, bool heavy)
        {
            hits.Add((t, heavy));
            if (sfx != null)
            {
                var data = heavy ? hitHeavy : hitLight;
                var clip = AudioClip.Create("hit", data.Length, 1, Rate, false);
                clip.SetData(data, 0);
                sfx.PlayOneShot(clip, 0.9f);
            }
        }

        /// Music plus every hit, as a 16-bit WAV file (for the recorded video).
        public void WriteWav(string path, float seconds)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var mix = new float[n];
            for (int i = 0; i < n && i < music.Length; i++) mix[i] = music[i];
            foreach (var (at, heavy) in hits)
            {
                var data = heavy ? hitHeavy : hitLight;
                int s = Mathf.RoundToInt(at * Rate);
                for (int i = 0; i < data.Length && s + i < n; i++) if (s + i >= 0) mix[s + i] += data[i] * 0.9f;
            }
            mix = Limit(mix, 0.92f);
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
                for (int i = 0; i < n; i++) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(mix[i] * 32767f), -32767, 32767));
            }
        }

        // ------------------------------------------------------------------ the sounds

        private float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);
        private static float Lp(float fc) => 1f - Mathf.Exp(-2f * Mathf.PI * fc / Rate);
        private void Put(int i, float v) { if (i >= 0 && i < music.Length) music[i] += v; }

        /// Soft clipping so stacked booms never crackle.
        private static float[] Limit(float[] x, float ceiling)
        {
            var y = new float[x.Length];
            for (int i = 0; i < x.Length; i++) y[i] = ceiling * (float)System.Math.Tanh(x[i] / ceiling);
            return y;
        }

        /// A deep, growing rumble: brown noise and a slow-wobbling 38 Hz tone.
        private void Rumble(int start, float seconds, float size)
        {
            int n = (int)(seconds * Rate);
            float brown = 0f, lp = 0f, a = Lp(140f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, k = (float)i / n;
                brown = Mathf.Clamp(brown + Noise() * 0.04f, -1f, 1f) * 0.999f;
                lp += a * (brown - lp);
                float env = Mathf.Clamp01(k * 3f) * Mathf.Clamp01((1f - k) * 6f) * (0.4f + 0.6f * k);
                float tone = Mathf.Sin(2f * Mathf.PI * 38f * t) * (0.6f + 0.4f * Mathf.Sin(t * 5.1f));
                Put(start + i, (lp * 1.6f + tone * 0.25f) * env * size * 0.55f);
            }
        }

        /// A cinematic boom: a falling sub tone with a crack of noise on top.
        private void Boom(int start, float size, float seconds)
        {
            int n = (int)(seconds * Rate);
            float phase = 0f, lp = 0f, a = Lp(900f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float f = 32f + 110f * Mathf.Exp(-t * 14f);
                phase += 2f * Mathf.PI * f / Rate;
                float body = Mathf.Sin(phase) * Mathf.Exp(-t * 2.4f / Mathf.Max(0.3f, seconds / 2f));
                lp += a * (Noise() - lp);
                float crack = lp * Mathf.Exp(-t * 16f) * 1.6f;
                Put(start + i, (float)System.Math.Tanh((body * 1.4f + crack) * 1.5f) * 0.75f * size);
            }
        }

        /// A huge low brass-like blast: detuned saw waves through a closing filter.
        private void Braam(int start, float seconds, float root, float size)
        {
            int n = (int)(seconds * Rate);
            float[] freqs = { root, root * 1.006f, root * 0.994f, root * 2.003f, root * 1.498f, root * 0.5f };
            float[] ph = new float[freqs.Length];
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float s = 0f;
                for (int j = 0; j < freqs.Length; j++)
                {
                    ph[j] = Mathf.Repeat(ph[j] + freqs[j] / Rate, 1f);
                    s += (ph[j] * 2f - 1f) * (j == 5 ? 1.2f : j >= 3 ? 0.5f : 1f);
                }
                float cutoff = 220f + 1700f * Mathf.Exp(-t * 3.2f);
                float a = Lp(cutoff);
                lp1 += a * (s - lp1); lp2 += a * (lp1 - lp2);
                float env = Mathf.Clamp01(t / 0.025f) * Mathf.Exp(-t * 1.6f / Mathf.Max(0.5f, seconds / 2f)) * Mathf.Clamp01((seconds - t) / 0.3f);
                Put(start + i, (float)System.Math.Tanh(lp2 * 0.5f) * env * 0.55f * size);
            }
        }

        /// Rising noise and a climbing tone, cut off sharply at the end.
        private void Riser(int start, float seconds, float size)
        {
            int n = (int)(seconds * Rate);
            float lp = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, k = (float)i / n;
                float x = Noise();
                lp += Lp(300f + 5000f * k * k) * (x - lp);
                phase += 2f * Mathf.PI * (140f + 900f * k * k) / Rate;
                float env = k * k * k;
                Put(start + i, (lp * 0.7f + Mathf.Sin(phase) * 0.18f + Mathf.Sin(phase * 1.01f) * 0.12f) * env * 0.6f * size);
            }
        }

        /// Air rushing past: a swell of filtered noise.
        private void Whoosh(int start, float seconds, float size)
        {
            int n = (int)(seconds * Rate);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float k = (float)i / n;
                float env = Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.7f));
                float a = Lp(400f + 3500f * env);
                lp += a * (Noise() - lp); lp2 += a * (lp - lp2);
                Put(start + i, (lp - lp2 * 0.6f) * env * env * 0.9f * size);
            }
        }

        /// A big drum (taiko-like).
        private void Tom(int start, float f0, float size)
        {
            int n = (int)(0.9f * Rate);
            float phase = 0f, lp = 0f, a = Lp(500f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                phase += 2f * Mathf.PI * (f0 * (1f + 0.6f * Mathf.Exp(-t * 30f))) / Rate;
                lp += a * (Noise() - lp);
                float v = Mathf.Sin(phase) * Mathf.Exp(-t * 6f) + lp * Mathf.Exp(-t * 25f) * 0.9f;
                Put(start + i, (float)System.Math.Tanh(v * 1.6f) * 0.55f * size);
            }
        }

        private void Kick(int start, float size)
        {
            int n = (int)(0.4f * Rate);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                phase += 2f * Mathf.PI * (45f + 120f * Mathf.Exp(-t * 35f)) / Rate;
                Put(start + i, (float)System.Math.Tanh(Mathf.Sin(phase) * Mathf.Exp(-t * 9f) * 2f) * 0.55f * size);
            }
        }

        private void Snare(int start, float size)
        {
            int n = (int)(0.3f * Rate);
            float lp = 0f, a = Lp(1200f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, x = Noise();
                lp += a * (x - lp);
                float v = (x - lp) * Mathf.Exp(-t * 16f) * 0.8f + Mathf.Sin(2f * Mathf.PI * 185f * t) * Mathf.Exp(-t * 28f) * 0.5f;
                Put(start + i, v * 0.45f * size);
            }
        }

        private void Hat(int start, float size)
        {
            int n = (int)(0.06f * Rate);
            float lp = 0f, a = Lp(6000f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, x = Noise();
                lp += a * (x - lp);
                Put(start + i, (x - lp) * Mathf.Exp(-t * 70f) * 0.22f * size);
            }
        }

        private void Crash(int start, float size)
        {
            int n = (int)(2.2f * Rate);
            float lp = 0f, a = Lp(2500f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, x = Noise();
                lp += a * (x - lp);
                Put(start + i, (x - lp) * Mathf.Exp(-t * 1.8f) * 0.35f * size);
            }
        }

        /// The fight montage's beat: 150 beats a minute, kick, snare, hats, a pulsing low bass, and a tom fill at the end.
        private void Beat(int start, float seconds, float size)
        {
            float beat = 60f / 150f;
            int bars = Mathf.FloorToInt(seconds / (beat * 4f));
            for (int bar = 0; bar < bars; bar++)
            {
                bool last = bar == bars - 1;
                for (int s = 0; s < 8; s++) // eighth notes
                {
                    int at = start + (int)((bar * 4f + s * 0.5f) * beat * Rate);
                    if (last && s >= 4) { Tom(at, 90f - s * 6f, 0.9f * size); continue; }
                    if (s == 0 || s == 3 || s == 5) Kick(at, size);
                    if (s == 2 || s == 6) Snare(at, size);
                    Hat(at, s % 2 == 0 ? size : size * 0.6f);
                    Bass(at, (int)(beat * 0.5f * Rate * 0.85f), s == 7 ? 65.4f : 55f, size);
                }
            }
        }

        private void Bass(int start, int n, float f, float size)
        {
            float ph = 0f, lp = 0f, a = Lp(320f);
            for (int i = 0; i < n; i++)
            {
                ph = Mathf.Repeat(ph + f / Rate, 1f);
                lp += a * ((ph * 2f - 1f) - lp);
                float k = (float)i / n;
                Put(start + i, lp * Mathf.Clamp01(k * 40f) * (1f - k) * 0.5f * size);
            }
        }

        /// A punch landing: a deep thump with a sharp crack.
        private float[] Hit(bool heavy)
        {
            int n = (int)((heavy ? 0.7f : 0.35f) * Rate);
            var d = new float[n];
            float phase = 0f, lp = 0f, a = Lp(heavy ? 2600f : 3800f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                phase += 2f * Mathf.PI * ((heavy ? 48f : 75f) + 130f * Mathf.Exp(-t * 40f)) / Rate;
                lp += a * (Noise() - lp);
                float body = Mathf.Sin(phase) * Mathf.Exp(-t * (heavy ? 7f : 14f));
                float crack = lp * Mathf.Exp(-t * (heavy ? 30f : 45f)) * 2.2f;
                d[i] = (float)System.Math.Tanh((body * 1.3f + crack) * 2f) * (heavy ? 0.85f : 0.6f);
            }
            return d;
        }
    }
}
