using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;

namespace Bubba.Intro
{
    /// The intro's soundtrack: the trailer track Preston picked (cut into pieces so its big hits land on
    /// the film's beats, and turned down under the roars), with booms, whooshes and risers made in code
    /// on top, and recorded roars, hits, whooshes and clangs (Resources/Sfx). The cues follow the film's fixed timeline;
    /// hit sounds play whenever a hit really lands.
    public class IntroSound : MonoBehaviour
    {
        public const int Rate = 44100;
        public enum Cue { Rumble, Boom, BigBoom, Braam, BossBraam, Riser, Whoosh, Taiko, Beat, Crash, Heartbeat }

        private struct Event { public Cue cue; public float at, length, size; }
        private readonly List<Event> events = new List<Event>();
        /// One-shot sound effects, placed at the film time they really happen.
        public enum Sfx { HitHeavy, HitLight, Swish, Thump, ThumpBig, Roar, Growl, Whoosh, Clang, Slam, Bellow }
        private readonly List<(float at, Sfx kind, float volume)> hits = new List<(float, Sfx, float)>();
        private float[] music;
        private readonly Dictionary<Sfx, float[]> bank = new Dictionary<Sfx, float[]>();
        private readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
        private AudioSource musicSource, sfx;
        private System.Random rng = new System.Random(7);

        public void Add(Cue cue, float at, float length = 1f, float size = 1f) => events.Add(new Event { cue = cue, at = at, length = length, size = size });

        // The music track: pieces of it laid on the film, crossfaded where they meet, and dips in its volume.
        private float[] track;
        private int trackRate;
        private readonly List<(float from, float to, float offset)> pieces = new List<(float, float, float)>();
        private readonly List<(float from, float to, float gain, float ramp)> dips = new List<(float, float, float, float)>();
        public float trackVolume = 0.8f;

        /// The music track to lay under the film (mixed to mono; the clip must be decompressed on load).
        public void UseTrack(AudioClip clip)
        {
            if (clip == null) return;
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            int ch = Mathf.Max(1, clip.channels);
            var d = new float[clip.samples * ch];
            if (!clip.GetData(d, 0)) { Debug.LogWarning("Intro: couldn't read the music track"); return; }
            track = new float[clip.samples];
            for (int i = 0; i < track.Length; i++) { float v = 0f; for (int c = 0; c < ch; c++) v += d[i * ch + c]; track[i] = v / ch; }
            trackRate = clip.frequency;
            Debug.Log($"INTRO music track {clip.name}: {clip.length:0.0}s at {trackRate} Hz");
        }

        /// Plays the track from film time `from` to `to`, starting at `trackAt` seconds into the track.
        public void Piece(float from, float to, float trackAt) => pieces.Add((from, to, trackAt - from));

        /// Turns the track down to `gain` between from and to, easing in and out over `ramp` seconds.
        public void Dip(float from, float to, float gain, float ramp = 0.2f) => dips.Add((from, to, gain, ramp));

        private float TrackAt(float sec)
        {
            float x = sec * trackRate;
            int i = (int)x;
            if (i < 0 || i + 1 >= track.Length) return 0f;
            float k = x - i;
            return track[i] * (1f - k) + track[i + 1] * k;
        }

        private void LayTrack()
        {
            if (track == null || pieces.Count == 0) return;
            const float fade = 0.2f;
            for (int i = 0; i < music.Length; i++)
            {
                float t = (float)i / Rate, v = 0f;
                foreach (var p in pieces)
                {
                    if (t < p.from - fade || t > p.to + fade) continue;
                    float w = p.from <= 0.001f ? Smooth01(t / 0.3f) : Smooth01((t - (p.from - fade)) / (2f * fade));
                    w *= Smooth01(((p.to + fade) - t) / (2f * fade));
                    v += TrackAt(t + p.offset) * w;
                }
                if (v == 0f) continue;
                float g = 1f;
                foreach (var d in dips)
                {
                    float r = Mathf.Max(0.01f, d.ramp);
                    g *= Mathf.Lerp(1f, d.gain, Smooth01((t - d.from) / r) * Smooth01((d.to - t) / r));
                }
                music[i] += v * g * trackVolume;
            }
        }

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
            LayTrack();
            bank[Sfx.HitHeavy] = Hit(true);
            bank[Sfx.HitLight] = Hit(false);
            bank[Sfx.Swish] = Swish();
            bank[Sfx.Thump] = Thump(false);
            bank[Sfx.ThumpBig] = Thump(true);
            bank[Sfx.Roar] = Reverb(Voice(3.0f, 58f, 112f, 1f, 1f, 11), 0.32f);
            bank[Sfx.Growl] = Reverb(Voice(1.1f, 44f, 56f, 0.3f, 0f, 23), 0.25f);
            bank[Sfx.Whoosh] = Whoosh();
            bank[Sfx.Clang] = Clang();
            bank[Sfx.Slam] = Slam();
            bank[Sfx.Bellow] = Bellow();
            UseRecorded();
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
        public void HitAt(float t, bool heavy) => PlayAt(t, heavy ? Sfx.HitHeavy : Sfx.HitLight, heavy ? 1.15f : 1.0f); // crisp hits, loud enough to cut through the track

        /// A sound effect at film time t (heard now when playing live, mixed into the WAV when recording).
        public void PlayAt(float t, Sfx kind, float volume = 0.9f)
        {
            hits.Add((t, kind, volume));
            if (sfx == null || !bank.TryGetValue(kind, out var data)) return;
            if (!clips.TryGetValue(kind, out var clip))
            {
                clip = AudioClip.Create(kind.ToString(), data.Length, 1, Rate, false);
                clip.SetData(data, 0);
                clips[kind] = clip;
            }
            sfx.PlayOneShot(clip, volume);
        }

        /// Music plus every hit, as a 16-bit WAV file (for the recorded video).
        public void WriteWav(string path, float seconds)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var mix = new float[n];
            for (int i = 0; i < n && i < music.Length; i++) mix[i] = music[i];
            int take = 0;
            foreach (var (at, kind, volume) in hits)
            {
                var data = takes.TryGetValue(kind, out var list) ? list[take++ % list.Length] : bank[kind];
                int s = Mathf.RoundToInt(at * Rate);
                for (int i = 0; i < data.Length && s + i < n; i++) if (s + i >= 0) mix[s + i] += data[i] * volume;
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

        // ------------------------------------------------------------------ recorded sounds

        /// Several takes of each sound, so repeated hits in the film don't sound identical.
        private readonly Dictionary<Sfx, float[][]> takes = new Dictionary<Sfx, float[][]>();

        /// A recorded sound from Resources/Sfx (see CREDITS.md there) as mono samples at Rate,
        /// played back at the given speed (below 1 is deeper and slower). Null if it isn't there.
        private static float[] Recorded(string name, float speed = 1f)
        {
            var clip = Resources.Load<AudioClip>("Sfx/" + name);
            if (clip == null || !clip.LoadAudioData()) return null;
            var raw = new float[clip.samples * clip.channels];
            if (!clip.GetData(raw, 0)) return null;
            int ch = clip.channels;
            float step = speed * clip.frequency / Rate;
            int n = Mathf.FloorToInt((clip.samples - 1) / step);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float p = i * step; int k = (int)p; float f = p - k, a = 0f, b = 0f;
                for (int c = 0; c < ch; c++) { a += raw[k * ch + c]; b += raw[(k + 1) * ch + c]; }
                data[i] = Mathf.Lerp(a, b, f) / ch;
            }
            return data;
        }

        private static float[] Mix(float[] a, float[] b, float bGain)
        {
            if (a == null) return b; if (b == null) return a;
            var m = new float[Mathf.Max(a.Length, b.Length)];
            for (int i = 0; i < a.Length; i++) m[i] += a[i];
            for (int i = 0; i < b.Length; i++) m[i] += b[i] * bGain;
            return m;
        }

        /// Swaps the made-in-code roars, hits, whooshes, clangs and slams for real recordings
        /// (the code ones stay where a file is missing). Chest beats stay made in code.
        private void UseRecorded()
        {
            void Set(Sfx kind, params float[][] list)
            {
                var have = list.Where(x => x != null).ToArray();
                if (have.Length == 0) return;
                takes[kind] = have;
                bank[kind] = have[0];
            }
            Set(Sfx.Roar, Recorded("Preston/dino_roar")); // the roars Preston picked
            Set(Sfx.Growl, Recorded("trex_strong", 0.8f));
            Set(Sfx.Bellow, Recorded("Preston/gorilla_roar_cut"));
            // The game's crisp hits (Preston: the old ones "sound like thuds instead of actual hits").
            Set(Sfx.HitHeavy, Recorded("Preston/crisp_heavy_00"), Recorded("Preston/crisp_heavy_01"), Recorded("Preston/crisp_hit_03"), Recorded("Preston/crisp_hit_07"));
            Set(Sfx.HitLight, Recorded("Preston/crisp_hit_00"), Recorded("Preston/crisp_hit_01"), Recorded("Preston/crisp_hit_04"), Recorded("Preston/crisp_hit_05"));
            Set(Sfx.Whoosh, Recorded("whoosh_simple"), Recorded("whoosh_effect"), Recorded("whoosh_simple", 0.9f));
            Set(Sfx.Swish, Recorded("whoosh_effect", 1.15f), Recorded("whoosh_simple", 1.2f));
            Set(Sfx.Clang, Recorded("sword_clashhit"), Recorded("clang_metal"));
            Set(Sfx.Slam, Mix(Recorded("slam_ground"), Recorded("boom_cinematic05"), 0.6f));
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

        /// A punch landing, built like a film punch: a sharp crack right at the start (the "hit" you hear),
        /// a meaty smack in the middle of the range, and a short low thump under it. The low part is kept
        /// short so it reads as a hit, not a thud.
        private float[] Hit(bool heavy)
        {
            int n = (int)((heavy ? 0.55f : 0.3f) * Rate);
            var d = new float[n];
            var smack = new Biquad(); smack.Set(heavy ? 1500f : 2100f, 1.1f);
            var snap = new Biquad(); snap.Set(5200f, 0.8f);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, nz = Noise();
                float crack = snap.P(nz) * Mathf.Exp(-t * 160f) * 3.2f;                 // the snap: a few milliseconds
                float mid = smack.P(nz) * Mathf.Exp(-t * (heavy ? 38f : 55f)) * 3.4f;     // the slap of skin and leather
                phase += 2f * Mathf.PI * ((heavy ? 62f : 95f) + 160f * Mathf.Exp(-t * 55f)) / Rate;
                float body = Mathf.Sin(phase) * Mathf.Exp(-t * (heavy ? 16f : 26f)) * (heavy ? 1.1f : 0.7f); // a short punch of low end
                float click = i < 30 ? (1f - i / 30f) * (i % 2 == 0 ? 1f : -1f) * 0.8f : 0f;
                d[i] = (float)System.Math.Tanh((crack + mid + body + click) * 1.8f);
            }
            d = Normalize(d, heavy ? 0.95f : 0.75f);
            return heavy ? Room(d, 0.12f) : d;
        }

        /// A short room around a sound (a few quick reflections), so it doesn't sound pasted on.
        private static float[] Room(float[] x, float wet)
        {
            int[] taps = { 613, 1031, 1499, 2203, 2917 };
            var y = new float[x.Length + 4000];
            for (int i = 0; i < x.Length; i++)
            {
                y[i] += x[i];
                for (int k = 0; k < taps.Length; k++) y[i + taps[k]] += x[i] * wet * (1f - k * 0.17f);
            }
            return Normalize(y, 0.95f);
        }

        /// A fist or a foot cutting the air just before it lands: a short, low whoosh with no metal in it.
        private float[] Whoosh()
        {
            int n = (int)(0.2f * Rate);
            var d = new float[n];
            var bp = new Biquad();
            for (int i = 0; i < n; i++)
            {
                float k = (float)i / n;
                if ((i & 15) == 0) bp.Set(450f + 1500f * k, 1.4f);
                d[i] = bp.P(Noise()) * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.8f)), 2f);
            }
            return Normalize(d, 0.6f);
        }

        /// Steel on steel: a bright strike and a ring that dies away (bell-like, out-of-tune partials).
        private float[] Clang()
        {
            int n = (int)(1.1f * Rate);
            var d = new float[n];
            float[] f = { 1180f, 1735f, 2490f, 3310f, 4720f, 6150f };
            float[] a = { 1f, 0.8f, 0.6f, 0.45f, 0.3f, 0.2f };
            float[] decay = { 4.5f, 6f, 7f, 9f, 12f, 16f };
            var hp = new Biquad(); hp.Set(4000f, 0.7f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, v = 0f;
                for (int k = 0; k < f.Length; k++) v += Mathf.Sin(2f * Mathf.PI * f[k] * t) * a[k] * Mathf.Exp(-t * decay[k]);
                float strike = hp.P(Noise()) * Mathf.Exp(-t * 90f) * 2.5f;
                d[i] = v * 0.35f + strike;
            }
            return Room(Normalize(d, 0.7f), 0.15f);
        }

        /// The super landing: a huge low boom that falls in pitch, a crack on top and rubble settling after.
        private float[] Slam()
        {
            int n = (int)(2.2f * Rate);
            var d = new float[n];
            var snap = new Biquad(); snap.Set(3000f, 0.7f);
            var rubble = new Biquad(); rubble.Set(600f, 0.9f);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, nz = Noise();
                phase += 2f * Mathf.PI * (34f + 90f * Mathf.Exp(-t * 9f)) / Rate;
                float boom = Mathf.Sin(phase) * Mathf.Exp(-t * 2.6f) * 1.3f;
                float crack = snap.P(nz) * Mathf.Exp(-t * 60f) * 3f;
                float debris = rubble.P(nz) * Mathf.Exp(-t * 3.5f) * Smooth01(t / 0.08f) * 0.9f * (0.6f + 0.4f * Mathf.Sin(t * 37f));
                d[i] = (float)System.Math.Tanh((boom + crack + debris) * 1.6f);
            }
            return Reverb(Normalize(d, 0.95f), 0.18f);
        }

        /// The gorilla's roar: a few rising hoots, then a big, hoarse bellow from the chest
        /// (higher and rougher than the dino's, with more breath and bark in it).
        private float[] Bellow()
        {
            var y = new float[(int)(2.3f * Rate)];
            float[] hoots = { 0f, 0.2f, 0.36f };
            for (int h = 0; h < hoots.Length; h++)
            {
                var hoot = Voice(0.22f, 120f + h * 25f, 150f + h * 30f, 0.45f, 0f, 31 + h);
                int s0 = (int)(hoots[h] * Rate);
                for (int i = 0; i < hoot.Length && s0 + i < y.Length; i++) y[s0 + i] += hoot[i] * (0.35f + 0.1f * h);
            }
            var roar = Voice(1.75f, 82f, 165f, 1f, 0.45f, 47);
            int r0 = (int)(0.5f * Rate);
            for (int i = 0; i < roar.Length && r0 + i < y.Length; i++) y[r0 + i] += roar[i];
            return Reverb(Normalize(y, 0.85f), 0.26f);
        }

        // ------------------------------------------------------------------ creature voice, blade, chest

        /// A resonant band-pass filter (its centre frequency can move while it runs).
        private class Biquad
        {
            private float b0, b2, a1, a2, z1, z2;
            public void Set(float f, float q)
            {
                float w = 2f * Mathf.PI * Mathf.Clamp(f, 20f, Rate * 0.45f) / Rate;
                float al = Mathf.Sin(w) / (2f * q), a0 = 1f + al;
                b0 = al / a0; b2 = -al / a0; a1 = -2f * Mathf.Cos(w) / a0; a2 = (1f - al) / a0;
            }
            public float P(float x)
            {
                float y = b0 * x + z1;
                z1 = -a1 * y + z2;
                z2 = b2 * x - a2 * y;
                return y;
            }
        }

        private static float Smooth01(float x) => x <= 0f ? 0f : x >= 1f ? 1f : x * x * (3f - 2f * x);

        private static float[] Normalize(float[] x, float peak)
        {
            float m = 1e-6f;
            foreach (var v in x) m = Mathf.Max(m, Mathf.Abs(v));
            for (int i = 0; i < x.Length; i++) x[i] *= peak / m;
            return x;
        }

        /// A huge creature's voice, built like a real throat: a low, rough buzz (the vocal folds, with
        /// jitter, period doubling and a rasp) shaped by moving mouth resonances, breath noise on top,
        /// a sub-bass chest rumble, and for the full roar a brassy scream layer at the peak.
        /// f0lo/f0hi: pitch at rest and at the peak. open: how wide the mouth opens. screech: 0 to 1.
        private static float[] Voice(float seconds, float f0lo, float f0hi, float open, float screech, int seed)
        {
            var r = new System.Random(seed);
            float N() => (float)(r.NextDouble() * 2.0 - 1.0);
            int n = (int)(seconds * Rate);
            var y = new float[n];
            Biquad f1 = new Biquad(), f2 = new Biquad(), f3 = new Biquad(), f4 = new Biquad(), nb1 = new Biquad(), nb2 = new Biquad(), s1 = new Biquad(), s2 = new Biquad();
            float ph = 0f, phSub = 0f, phS = 0f, jitter = 0f, target = 0f, am = 0f, cycleAmp = 1f;
            float amA = Lp(34f), jA = Lp(10f);
            int cycle = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, k = t / seconds;
                float env = Smooth01(t / 0.22f) * (k < 0.62f ? 1f : Mathf.Pow(Mathf.Max(0f, 1f - (k - 0.62f) / 0.38f), 1.6f));
                float peak = Smooth01(t / 0.55f) * (k < 0.55f ? 1f : Mathf.Clamp01(1f - (k - 0.55f) / 0.45f));
                if (i % 3675 == 0) target = N();
                jitter += jA * (target - jitter);
                float sag = 1f - 0.3f * Mathf.Max(0f, k - 0.65f) / 0.35f;
                float f0 = (f0lo + (f0hi - f0lo) * peak) * (1f + 0.07f * jitter + 0.02f * Mathf.Sin(2f * Mathf.PI * 5.3f * t)) * sag;
                ph += f0 / Rate;
                if (ph >= 1f) { ph -= 1f; cycle++; cycleAmp = (cycle % 2 == 0 ? 1f : 0.7f) * (0.85f + 0.3f * (float)r.NextDouble()); }
                float saw = (1f - 2f * ph) * cycleAmp;
                am += amA * (N() - am);
                float src = saw * (1f + 0.55f * Mathf.Clamp(am * 9f, -1f, 1f));
                float o = open * env;
                if ((i & 31) == 0)
                {
                    f1.Set(300f + 380f * o, 4f); f2.Set(850f + 450f * o, 6f); f3.Set(2200f + 300f * o, 8f); f4.Set(3300f, 9f);
                    nb1.Set(700f + 500f * o, 1.2f); nb2.Set(1800f, 1.5f);
                    s1.Set(1150f, 3f); s2.Set(2500f, 4f);
                }
                float voiced = f1.P(src) + f2.P(src) * 0.7f + f3.P(src) * 0.35f + f4.P(src) * 0.15f;
                float nz = N() * (0.4f + 0.6f * Mathf.Max(0f, saw));
                float breath = nb1.P(nz) * 0.5f + nb2.P(nz) * 0.35f;
                phS = Mathf.Repeat(phS + 4.7f * f0 * (1f + 0.03f * Mathf.Sin(2f * Mathf.PI * 6.2f * t)) / Rate, 1f);
                float sawS = 1f - 2f * phS;
                float scr = (float)System.Math.Tanh((s1.P(sawS) + 0.6f * s2.P(sawS)) * 3f) * 0.3f * screech * peak * peak;
                phSub = Mathf.Repeat(phSub + f0 * 0.5f / Rate, 1f);
                float sub = Mathf.Sin(2f * Mathf.PI * phSub) * 0.4f;
                float x = (voiced * 1.6f + breath * 0.9f + scr + sub) * env;
                y[i] = (float)System.Math.Tanh(x * 2.4f);
            }
            return Normalize(y, 0.85f);
        }

        /// A big hall: parallel damped echoes and two diffusers, mixed under the dry sound.
        private static float[] Reverb(float[] x, float wet)
        {
            int tail = (int)(1.4f * Rate);
            var y = new float[x.Length + tail];
            int[] combs = { 1557, 1617, 1491, 1422, 1277, 1356 };
            var rev = new float[y.Length];
            foreach (int d in combs)
            {
                var buf = new float[d]; int p = 0; float damp = 0f;
                for (int i = 0; i < y.Length; i++)
                {
                    float o = buf[p];
                    damp += 0.35f * (o - damp);
                    buf[p] = (i < x.Length ? x[i] : 0f) + damp * 0.82f;
                    p = (p + 1) % d;
                    rev[i] += o / combs.Length;
                }
            }
            foreach (int d in new[] { 225, 556 })
            {
                var buf = new float[d]; int p = 0;
                for (int i = 0; i < rev.Length; i++)
                {
                    float b = buf[p], v = rev[i];
                    float o = -v + b;
                    buf[p] = v + b * 0.5f;
                    p = (p + 1) % d;
                    rev[i] = o;
                }
            }
            for (int i = 0; i < y.Length; i++) y[i] = (i < x.Length ? x[i] : 0f) + rev[i] * wet * 3f;
            return Normalize(y, 0.9f);
        }

        /// A sword cutting the air: a fast sweep of filtered noise with a faint ring of steel.
        private float[] Swish()
        {
            int n = (int)(0.32f * Rate);
            var d = new float[n];
            var bp = new Biquad();
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, k = (float)i / n;
                float sweep = Mathf.Pow(Mathf.Sin(Mathf.PI * k), 1.5f);
                if ((i & 15) == 0) bp.Set(900f + 3600f * sweep, 1.6f);
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.6f)), 2f);
                float ring = (Mathf.Sin(2f * Mathf.PI * 3150f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 4720f * t)) * Mathf.Exp(-t * 14f) * 0.05f;
                d[i] = bp.P(Noise()) * env * 2.5f + ring;
            }
            return Normalize(d, 0.75f);
        }

        /// A fist hitting a big chest: a hard slap you can hear on top, and a short hollow drum note under it
        /// (the low part is short, so it reads as a hit and not a thud).
        private float[] Thump(bool big)
        {
            int n = (int)(0.42f * Rate);
            var d = new float[n];
            var slapF = new Biquad(); slapF.Set(big ? 1100f : 1400f, 1.2f);
            var snap = new Biquad(); snap.Set(4500f, 0.8f);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, nz = Noise();
                phase += 2f * Mathf.PI * ((big ? 70f : 85f) + 90f * Mathf.Exp(-t * 45f)) / Rate;
                float body = Mathf.Sin(phase) * Mathf.Exp(-t * (big ? 13f : 18f));
                float slap = slapF.P(nz) * Mathf.Exp(-t * 48f) * 3.6f;
                float crack = snap.P(nz) * Mathf.Exp(-t * 150f) * 2.4f;
                float knock = Mathf.Sin(2f * Mathf.PI * 210f * t) * Mathf.Exp(-t * 30f) * 0.35f;
                d[i] = (float)System.Math.Tanh((body * 1.1f + slap + crack + knock) * 1.7f);
            }
            d = Normalize(d, big ? 0.95f : 0.8f);
            return big ? Room(d, 0.14f) : d;
        }
    }
}
