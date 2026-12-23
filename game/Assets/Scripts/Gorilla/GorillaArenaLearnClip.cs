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
            // BUBBA_PHONE_LIGHTS=1: the light limits a phone runs with (see BuildArena), to judge how dark a scene looks there.
            if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("BUBBA_PHONE_LIGHTS")))
            {
                QualitySettings.pixelLightCount = 1;
                QualitySettings.shadows = ShadowQuality.HardOnly;
                QualitySettings.shadowDistance = 22f;
            }
            AudioListener.volume = 0f;
            Time.captureFramerate = 30;
            const int W = 960, H = 540;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            int frameNo = 0, tick = 0;
            string caption = "";
            // Frames are taken after the cameras have moved this frame (see afterCamera), not straight after the yield.
            string wanted = null;
            void Shoot(string c) => wanted = c;
            afterCamera = () => { if (wanted == null) return; var w = wanted; wanted = null; ShootNow(w); };
            void ShootNow(string c)
            {
                if (tick++ % 3 != 0) return;
                if (c != caption) { caption = c; captions.AppendLine($"{frameNo}|{c}"); }
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                var prev = RenderTexture.active; RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(frameDir, $"f{frameNo:00000}.jpg"), tex.EncodeToJPG(85));
                frameNo++;
            }

            string only = System.Environment.GetEnvironmentVariable("BUBBA_LEARN_ONLY");
            var keep = string.IsNullOrEmpty(only) ? null : only.Split(',');
            // BUBBA_LEARN_FINISHERS=1 plays only the LIGHTS OUT demos; BUBBA_LEARN_ARENAS=BoxingRing,Street plays them in each.
            bool finishersOnly = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("BUBBA_LEARN_FINISHERS"));
            string arenaList = System.Environment.GetEnvironmentVariable("BUBBA_LEARN_ARENAS");
            var arenas = string.IsNullOrEmpty(arenaList) ? new ArenaKind?[] { null }
                : arenaList.Split(',').Select(a => (ArenaKind?)(ArenaKind)System.Enum.Parse(typeof(ArenaKind), a.Trim())).ToArray();
            int missed = 0, total = 0;
            for (int me = 0; me < roster.Length; me++)
            {
                if (keep != null && !keep.Contains(roster[me].fighterId)) continue;
                OpenLearn();
                learnPick = me;
                learnFoe = (me + 1) % roster.Length;
                foreach (var arena in arenas)
                foreach (var m in LearnMoves(roster[me]).Where(x => x.watch && (!finishersOnly || x.finisher)))
                {
                    int hits = 0;
                    if (arena != null) arenaPick = arena.Value;
                    StartDemo(m);
                    if (!demoing || player == null || rival == null) { log.AppendLine($"{roster[me].displayName}: {m.name}: demo did not start"); missed++; continue; }
                    rival.GotHit += (v, dmg, blocked) => hits++;
                    player.Grappled += (who, text, at, slam) => { if (text == "THROWN!" || slam) hits++; }; // a throw lands through Grappled, not GotHit
                    for (int i = 0; i < 1200 && demoStep < 3; i++) { yield return null; Shoot($"{roster[me].displayName.ToUpper()}: {m.name.ToUpper()} on {roster[learnFoe].displayName.ToUpper()}{(arena != null ? " in " + arena.Value : "")}"); }
                    for (int i = 0; i < 20; i++) { yield return null; Shoot(caption); }
                    total++;
                    if (m.finisher) hits = finishState == 2 && rival.IsKO ? 1 : 0; // LIGHTS OUT: did the finisher play
                    bool ok = hits > 0 || m.name == "Thick Hide" || m.name == "Frenzy" || m.name == "Chest Beat";
                    if (!ok) missed++;
                    log.AppendLine($"{roster[me].displayName} vs {roster[learnFoe].displayName}: [{m.key}] {m.name}: {(ok ? "LANDED" : "NO HIT")} ({hits} hits){(demoStep < 3 ? ", did not finish" : "")}");
                    if (m == LearnMoves(roster[me]).First(x => x.watch))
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
            File.WriteAllText(Path.Combine(folder, "learn.txt"), log.ToString());
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            Debug.Log("LEARN CLIP done\n" + log);
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
