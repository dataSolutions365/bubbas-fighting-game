#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: plays every LEARN MOVES demo through the real screen's code (StartDemo, REPLAY, BACK)
    /// and logs whether each move reached the opponent (StageShots.LearnClipFromCommandLine, or
    /// BUBBA_LEARN_CLIP=<folder>). Writes frames/f00000.jpg (one in three), captions.txt and learn.txt.
    /// BUBBA_LEARN_ONLY=dino,icequeen plays just those fighters. Run without -batchmode to film the HUD.
    /// BUBBA_FILM=1 films only the LIGHTS OUT, every frame at 1920x1080 30 fps with the full film look, and writes
    /// film.txt with the frames where the finisher starts and ends (StageShots.FinisherFilmFromCommandLine).
    /// BUBBA_FILM_SUPER=1 with it films the SUPER! instead (-filmSuper).
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeLearnClip()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_LEARN_CLIP");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.LearnClip(folder));
        }

        private IEnumerator LearnClip(string folder)
        {
            string frameDir = Path.Combine(folder, "frames");
            Directory.CreateDirectory(frameDir);
            var log = new StringBuilder();
            var captions = new StringBuilder();
            var errors = new List<string>();
            Application.LogCallback grab = (msg, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add($"[{type}] {msg}\n{stack}");
            };
            Application.logMessageReceived += grab;
            LeaveHomeScene();
            AudioListener.volume = 0f;
            Time.captureFramerate = 30;
            bool film = System.Environment.GetEnvironmentVariable("BUBBA_FILM") == "1";
            bool filmSuper = film && System.Environment.GetEnvironmentVariable("BUBBA_FILM_SUPER") == "1"; // the SUPER! instead of the LIGHTS OUT
            int W = film ? 1920 : 960, H = film ? 1080 : 540;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = film ? 8 : 4 };
            if (film) { QualitySettings.shadows = ShadowQuality.All; QualitySettings.shadowResolution = ShadowResolution.VeryHigh; QualitySettings.pixelLightCount = 8; QualitySettings.lodBias = 4f; }
            int filmStart = -1, filmEnd = -1;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            int frameNo = 0, tick = 0;
            string caption = "";
            // Frames are taken after the cameras have moved this frame (see afterCamera), not straight after the yield.
            string wanted = null;
            void Shoot(string c) => wanted = c;
            afterCamera = () => { if (wanted == null) return; var w = wanted; wanted = null; ShootNow(w); };
            void ShootNow(string c)
            {
                if (tick++ % (film ? 1 : 3) != 0) return;
                if (film)
                {
                    // The movie look of the intro: camera motion blur, a little more grain and colour fringing.
                    var post = cam.GetComponent<Bubba.Intro.IntroPost>();
                    if (post != null) { post.motion = 0.5f; post.grain = 0.022f; post.chroma = 0.0025f; }
                    if (filmSuper ? player != null && player.InSuper : DemoFinisherPlaying) { if (filmStart < 0) filmStart = frameNo; filmEnd = frameNo; }
                }
                if (c != caption) { caption = c; captions.AppendLine($"{frameNo}|{c}"); }
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                var prev = RenderTexture.active; RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                // The film bars the game paints over a LIGHTS OUT (the camera alone doesn't see them).
                BurnOverlays(tex, W, H);
                int bar = Mathf.RoundToInt(H * Mathf.Max(LightsOutBars(), superBlend > 0f ? 0.1f * Mathf.SmoothStep(0f, 1f, superBlend) : 0f));
                if (bar > 0)
                {
                    var black = new Color32[W * bar];
                    for (int i = 0; i < black.Length; i++) black[i] = new Color32(0, 0, 0, 255);
                    tex.SetPixels32(0, 0, W, bar, black);
                    tex.SetPixels32(0, H - bar, W, bar, black);
                }
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(frameDir, $"f{frameNo:00000}.jpg"), tex.EncodeToJPG(film ? 95 : 85));
                frameNo++;
            }

            string only = System.Environment.GetEnvironmentVariable("BUBBA_LEARN_ONLY");
            var keep = string.IsNullOrEmpty(only) ? null : only.Split(',');
            int missed = 0, total = 0;
            for (int me = 0; me < roster.Length; me++)
            {
                if (keep != null && !keep.Contains(roster[me].fighterId)) continue;
                // BUBBA_LEARN_FOES=megaton,hedgehog,dino plays every move on each of them (default: the next fighter).
                string foesEnv = System.Environment.GetEnvironmentVariable("BUBBA_LEARN_FOES");
                var foes = string.IsNullOrEmpty(foesEnv) ? new[] { (me + 1) % roster.Length }
                    : foesEnv.Split(',').Select(id => System.Array.FindIndex(roster, d => d.fighterId == id)).Where(i => i >= 0 && i != me).ToArray();
                // BUBBA_LEARN_KEYS=G films only those keys; BUBBA_LEARN_TAIL=45 holds that many frames after each move (default 20).
                string keysEnv = System.Environment.GetEnvironmentVariable("BUBBA_LEARN_KEYS");
                var onlyKeys = string.IsNullOrEmpty(keysEnv) ? null : keysEnv.Split(',');
                int tail = int.TryParse(System.Environment.GetEnvironmentVariable("BUBBA_LEARN_TAIL"), out int tl) && tl > 0 ? tl : 20;
                foreach (int foe in foes)
                foreach (var m in LearnMoves(roster[me]).Where(x => x.watch && (onlyKeys == null || onlyKeys.Contains(x.key)) && (!film || (filmSuper ? x.key == "V" : x.finisher))))
                {
                    OpenLearn();
                    learnPick = me;
                    learnFoe = foe;
                    int hits = 0;
                    StartDemo(m);
                    if (!demoing || player == null || rival == null) { log.AppendLine($"{roster[me].displayName}: {m.name}: demo did not start"); missed++; continue; }
                    rival.GotHit += (v, dmg, blocked) => hits++;
                    player.Grappled += (who, text, at, slam) => { if (text == "THROWN!" || slam) hits++; }; // a throw lands through Grappled, not GotHit
                    for (int i = 0; i < 1200 && demoStep < 3; i++) { yield return null; Shoot($"{roster[me].displayName.ToUpper()}: {m.name.ToUpper()} on {roster[learnFoe].displayName.ToUpper()}"); }
                    for (int i = 0; i < tail; i++) { yield return null; Shoot(caption); }
                    total++;
                    if (m.finisher) hits = finishState == 2 && rival.IsKO ? 1 : 0; // LIGHTS OUT: did the finisher play
                    bool ok = hits > 0 || m.name == "Thick Hide" || m.name == "Frenzy" || m.name == "Chest Beat";
                    if (!ok) missed++;
                    log.AppendLine($"{roster[me].displayName} vs {roster[learnFoe].displayName}: [{m.key}] {m.name}: {(ok ? "LANDED" : "NO HIT")} ({hits} hits){(demoStep < 3 ? ", did not finish" : "")}");
                    if (m.finisher) log.AppendLine($"  LIGHTS OUT took {GorillaFinisher.Length(GorillaFinisher.For(player) ?? GorillaFinisher.Kind.Shatter):0.0} game s");
                    log.AppendLine($"  props left: {(GorillaIceProp.Any("Snowman") || GameObject.Find("Polar bear") != null || GameObject.Find("Bear country") != null || GorillaIceProp.Any("Ice throne") || GorillaIceProp.Any("Ice chains") ? "YES (snowman/bear/throne/chains still there)" : "none")}");
                    if (m == LearnMoves(roster[me]).First(x => x.watch) && foe == foes[0])
                    {
                        // Once per fighter: REPLAY rebuilds the same demo, BACK returns to the list.
                        ReplayDemo();
                        if (!demoing) log.AppendLine("  REPLAY: demo was lost");
                        yield return null;
                    }
                    EndDemo();
                    yield return null;
                    if (demoing || !selecting || !learnOpen || testDriver != null) log.AppendLine("  BACK: did not return to the moves list cleanly");
                }
            }
            // A normal fight afterwards must be a normal fight again.
            GoHome();
            StartFight();
            yield return null;
            log.AppendLine(demoing || testDriver != null ? "AFTER: a normal fight was still in demo mode!" : "AFTER: a normal fight starts normally (no demo, no driver)");
            afterCamera = null;
            Application.logMessageReceived -= grab;
            log.AppendLine($"\n{total} moves, {missed} missed, {frameNo} frames, {errors.Count} errors");
            foreach (var e in errors.Distinct().Take(20)) log.AppendLine(e);
            File.WriteAllText(Path.Combine(folder, "captions.txt"), captions.ToString());
            if (film) File.WriteAllText(Path.Combine(folder, "film.txt"), $"start {filmStart}\nend {filmEnd}\nfps 30\n");
            File.WriteAllText(Path.Combine(folder, "learn.txt"), log.ToString());
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            Debug.Log("LEARN CLIP done\n" + log);
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }

        /// What OnGUI paints that the camera doesn't see: the white flash of the Polar Bear's cuts.
        private void BurnOverlays(Texture2D tex, int W, int H)
        {
            var px = tex.GetPixels32();
            bool changed = false;
            float flash = 1f - (GorillaClock.unscaledTime - cutFlashAt) / 0.35f;
            if (flash > 0f)
            {
                var white = new Color32(255, 255, 255, 255);
                for (int i = 0; i < px.Length; i++) px[i] = Color32.Lerp(px[i], white, flash);
                changed = true;
            }
            if (changed) tex.SetPixels32(px);
        }
    }
}
#endif
