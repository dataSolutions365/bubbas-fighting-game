using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace Bubba.Gorilla
{
    /// LIGHTS OUT as a movie: when a film exists for this winner and loser
    /// (StreamingAssets/LightsOut/<winner>_vs_<loser>.mp4, filmed with StageShots.FinisherFilmFromCommandLine),
    /// the screen snaps white into the film and back out when it ends. The in-game finisher still runs underneath
    /// for its own length (same knockout, same timing online), so if the film can't load in time nothing is lost:
    /// the player just sees the in-game version.
    public class GorillaFinisherFilm : MonoBehaviour
    {
        private const float Snap = 0.18f;      // white flash in and out
        private const float LoadWait = 0.6f;   // give up on the film if it isn't ready by then

        private static GorillaFinisherFilm current;
        private VideoPlayer player;
        private RenderTexture target;
        private float askedAt, shownAt = -1f, endedAt = -1f;
        private bool failed;

        public static string PathFor(string winner, string loser) =>
            Path.Combine(Application.streamingAssetsPath, "LightsOut", winner + "_vs_" + loser + ".mp4");

        /// Starts the film for this LIGHTS OUT if there is one. Called as the finisher begins.
        public static void TryPlay(GorillaFighter winner, GorillaFighter loser)
        {
            Stop();
            if (winner == null || loser == null) return;
#if UNITY_EDITOR
            if (System.Environment.GetEnvironmentVariable("BUBBA_FILM") == "1") return; // filming the in-game version
#endif
            string path = PathFor(winner.fighterId, loser.fighterId);
#if !UNITY_WEBGL || UNITY_EDITOR
            if (!File.Exists(path)) return;
#endif
            var go = new GameObject("LIGHTS OUT film");
            current = go.AddComponent<GorillaFinisherFilm>();
            current.Begin(path);
        }

        /// Ends any film now (a round reset or the fight being left).
        public static void Stop()
        {
            if (current != null) Destroy(current.gameObject);
            current = null;
        }

        /// True while a film covers the screen (or is about to).
        public static bool Showing => current != null && !current.failed;

        private void Begin(string path)
        {
            askedAt = GorillaClock.unscaledTime;
            target = new RenderTexture(1280, 720, 0);
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.source = VideoSource.Url;
            player.url = path.Contains("://") ? path : "file://" + path;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = target;
            player.audioOutputMode = VideoAudioOutputMode.None; // the game's own finisher sounds play underneath
            player.isLooping = false;
            player.errorReceived += (p, msg) => { failed = true; Debug.LogWarning("LIGHTS OUT film: " + msg); };
            player.prepareCompleted += p => { if (!failed && GorillaClock.unscaledTime - askedAt <= LoadWait) { p.Play(); shownAt = GorillaClock.unscaledTime; } else failed = true; };
            player.loopPointReached += p => endedAt = GorillaClock.unscaledTime;
            player.Prepare();
        }

        private void Update()
        {
            if (GorillaClock.Frozen) return;
            if (failed && endedAt < 0f) { Stop(); return; }
            if (shownAt < 0f && GorillaClock.unscaledTime - askedAt > LoadWait) { failed = true; return; }
            if (endedAt >= 0f && GorillaClock.unscaledTime - endedAt > Snap) Stop();
        }

        private void OnGUI()
        {
            if (shownAt < 0f || failed) return;
            GUI.depth = -1000; // over the HUD
            var screen = new Rect(0, 0, Screen.width, Screen.height);
            // Letterboxed 16:9, black around it.
            float w = Screen.width, h = w * 9f / 16f;
            if (h > Screen.height) { h = Screen.height; w = h * 16f / 9f; }
            var old = GUI.color;
            GUI.color = Color.black; GUI.DrawTexture(screen, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (player.frame > 0) GUI.DrawTexture(new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h), target, ScaleMode.StretchToFill, false);
            // The snap: a white flash into the film and back out of it.
            float k = Mathf.Max(1f - (GorillaClock.unscaledTime - shownAt) / Snap, endedAt >= 0f ? (GorillaClock.unscaledTime - endedAt) / Snap : 0f);
            if (k > 0f) { GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k)); GUI.DrawTexture(screen, Texture2D.whiteTexture); }
            GUI.color = old;
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
            if (target != null) { target.Release(); Destroy(target); }
        }
    }
}
