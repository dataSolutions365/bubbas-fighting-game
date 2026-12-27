using UnityEngine;

namespace Bubba.Gorilla
{
    public partial class GorillaFinisher
    {
        /// The LIGHTS OUT music for a finisher: the clip in Resources and the second in it where the big hit is.
        /// Every LIGHTS OUT gets it (Preston, 12-27). The slam lands on the finisher's big moment: ShakeAt (where the
        /// arena already shakes the camera), unless the finisher calls Impact itself at a better moment (OwnImpact).
        public struct MusicCue
        {
            public string clip;      // Resources path
            public float hitAt;      // seconds into the clip where the slam is
            public float impactGame; // game seconds from the finisher's start to the moment the slam should land on
        }

        private const string BoomClip = "Music/LightsOut/lightsout_boom";
        private const float BoomHit = 9.38f;

        public static MusicCue? MusicFor(Kind kind) => new MusicCue
        {
            clip = BoomClip,
            hitAt = BoomHit,
            // Castle Trebuchet: the slam lands as the arm lets go and they fly (Preston picked this cut 12-26),
            // not on the earlier gauntlet slam where the arena shakes.
            impactGame = kind == Kind.Trebuchet ? TrebRelease : ShakeAt(kind),
        };

        /// True when the finisher calls GorillaFinisherMusic.Impact itself; otherwise the arena calls it at ShakeAt.
        public static bool OwnImpact(Kind kind) => kind == Kind.Trebuchet;
    }

    /// LIGHTS OUT sound: the announcer's "Lights out!" as the lights go down (Resources/Sfx/Announcer/lights_out,
    /// if that recording is there; nothing plays without it), and the finisher's own music, timed so its big hit
    /// lands on the finisher's impact (see GorillaFinisher.MusicFor and Resources/Music/CREDITS.md).
    ///
    /// Timing: the music starts early by the real (wall clock) time the finisher needs to reach its impact, which
    /// depends on the slow motion. While the finisher plays, the expected hit time is checked against the game clock
    /// (with the slow motion taken out) and the music is nudged if it has drifted, and at the impact itself
    /// (GorillaFinisher calls Impact) it is snapped to the hit if it is still off. The fight theme is muted meanwhile.
    public class GorillaFinisherMusic : MonoBehaviour
    {
        private const float Volume = 0.85f;
        private const float Nudge = 0.12f;      // drift allowed while waiting for the impact
        private const float Snap = 0.06f;       // drift allowed at the impact itself
        private const float FadeOut = 0.8f;

        private static GorillaFinisherMusic current;
        private AudioSource music, voice;
        private GorillaFinisher.MusicCue cue;
        private bool hasCue, impacted, fading;
        private GorillaFinisher tracked;
        private double scheduledAt = -1; // dspTime the music starts at, when it starts late

        /// True while LIGHTS OUT music is playing (the theme stays quiet).
        public static bool Playing => current != null && current.hasCue && current.music != null && (current.music.isPlaying || current.scheduledAt > 0);

        /// The lights are going out. secondsToImpact: the best guess of the real time until the finisher's impact.
        public static void Begin(GameObject host, GorillaFinisher.Kind kind, float secondsToImpact)
        {
            if (Application.isBatchMode) return; // films and screenshots are recorded silent
            Stop();
            current = host.AddComponent<GorillaFinisherMusic>();
            current.Open(kind, secondsToImpact);
        }

        /// The finisher has started: follow its clock until the impact.
        public static void Track(GorillaFinisher f)
        {
            if (current != null) current.tracked = f;
        }

        /// The finisher's impact is happening now.
        public static void Impact()
        {
            if (current == null || !current.hasCue || current.impacted) return;
            current.impacted = true;
            var m = current.music;
            if (m == null || !m.isPlaying || m.clip == null) { if (Application.isEditor) Debug.Log("GorillaFinisherMusic: impact, but no music playing"); return; }
            if (Application.isEditor) Debug.Log($"GorillaFinisherMusic: impact with the music at {m.time:0.000} s, hit at {current.cue.hitAt:0.000} s (off by {m.time - current.cue.hitAt:+0.000;-0.000} s)");
            if (Mathf.Abs(m.time - current.cue.hitAt) > Snap) m.time = Mathf.Min(current.cue.hitAt, m.clip.length - 0.01f);
        }

        /// A new round, a quit or the fight being left: silence at once.
        public static void Stop()
        {
            if (current != null) Destroy(current);
            current = null;
        }

        /// The finisher is over: let the music ring out.
        public static void End()
        {
            if (current != null) current.fading = true;
        }

        private void Open(GorillaFinisher.Kind kind, float secondsToImpact)
        {
            var lines = Resources.Load<AudioClip>("Sfx/Announcer/lights_out");
            if (lines != null)
            {
                voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
                voice.clip = lines;
                voice.Play();
            }

            var c = GorillaFinisher.MusicFor(kind);
            // The music check (BUBBA_MUSIC_CHECK=1, editor only) runs the music at volume 0 even when music is off, to log its timing.
            bool check = Application.isEditor && System.Environment.GetEnvironmentVariable("BUBBA_MUSIC_CHECK") == "1";
            if (c == null || (!check && PlayerPrefs.GetInt("bubba_music_off", 0) == 1)) return; // the player turned music off (N)
            var clip = Resources.Load<AudioClip>(c.Value.clip);
            if (clip == null) { Debug.LogWarning("GorillaFinisherMusic: no " + c.Value.clip + " in Resources"); return; }
            cue = c.Value;
            hasCue = true;
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.spatialBlend = 0f;
            music.clip = clip;
            music.volume = check ? 0f : Volume;
            float from = cue.hitAt - secondsToImpact;
            if (from >= 0f)
            {
                music.time = Mathf.Min(from, clip.length - 0.01f);
                music.Play();
            }
            else
            {
                // The impact is further off than the music's lead-in: start it a little later instead.
                scheduledAt = AudioSettings.dspTime - from;
                music.PlayScheduled(scheduledAt);
            }
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return;
            if (!hasCue || music == null)
            {
                if ((voice == null || !voice.isPlaying) && current == this) Stop(); // only the voice: done when it is
                return;
            }
            if (scheduledAt > 0 && AudioSettings.dspTime >= scheduledAt) scheduledAt = -1;

            // Before the impact: compare where the music is with where it should be by the finisher's clock. Only
            // once the slow motion has settled (its opening dip makes the guess run long for a moment).
            if (!impacted && tracked != null && music.isPlaying && scheduledAt < 0 && GorillaClock.timeScale > 0.7f)
            {
                float left = cue.impactGame - (GorillaClock.time - tracked.StartedAt);
                if (left > 0.25f)
                {
                    float want = cue.hitAt - left / Mathf.Max(0.05f, GorillaClock.timeScale);
                    if (want >= 0f && Mathf.Abs(music.time - want) > Nudge) music.time = want;
                }
            }

            if (fading)
            {
                music.volume = Mathf.MoveTowards(music.volume, 0f, Volume / FadeOut * GorillaClock.unscaledDeltaTime);
                if (music.volume <= 0.001f) music.Stop();
            }
            if (!music.isPlaying && scheduledAt < 0 && (voice == null || !voice.isPlaying) && current == this) Stop();
        }

        private void OnDestroy()
        {
            if (music != null) Destroy(music);
            if (voice != null) Destroy(voice);
        }
    }
}
