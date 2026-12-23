#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: pictures of the VERSUS screen for every fighter (StageShots.VersusShotsFromCommandLine,
    /// or BUBBA_VERSUS_SHOTS=<folder>). Each fighter is shown once on the left against the next one in the
    /// roster on the right, so every fighter appears on both sides. The first match is also shot while
    /// the fighters slide in and as VS slams, and then watched on to READY... FIGHT! to check the fight
    /// still starts. Run it WITHOUT -batchmode: the screen is drawn by the Game view.
    /// Writes NN_<left>_vs_<right>.png, slide.png, slam.png, after.png and versus.txt.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeVersusShots()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_VERSUS_SHOTS");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.VersusShots(folder));
        }

        private IEnumerator VersusShots(string folder)
        {
            Directory.CreateDirectory(folder);
            var log = new StringBuilder();
            int errors = 0;
            Application.LogCallback grab = (msg, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) { errors++; log.AppendLine($"[{type}] {msg}\n{stack}"); }
            };
            Application.logMessageReceived += grab;
            IEnumerator Wait(float seconds) { float until = GorillaClock.time + seconds; while (GorillaClock.time < until) yield return null; }
            IEnumerator Shoot(string name)
            {
                yield return new WaitForEndOfFrame();
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, name), shot.EncodeToPNG());
                log.AppendLine($"{name}  {shot.width}x{shot.height}  t={GorillaClock.time - versusStart:0.00}s");
                Destroy(shot);
            }
            string Safe(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToLower();

            yield return Wait(1f);
            LeaveHomeScene();
            onHome = false;
            ladderMode = false;
            tagMode = false;
            var arenas = Enumerable.Range(0, GorillaStage.Names.Length).Where(i => GorillaStage.Ready((ArenaKind)i)).ToArray();
            log.AppendLine($"{roster.Length} fighters: {string.Join(", ", roster.Select(d => d.displayName))}");
            // The pose grid: every fighter in every pose it has, as the left-hand picture (poses/<fighter>_<clip>_<at>.png).
            string poseDir = Path.Combine(folder, "poses");
            Directory.CreateDirectory(poseDir);
            foreach (var def in System.Environment.GetCommandLineArgs().Contains("-versusPoses") ? roster : new FighterDef[0])
            {
                var clipNames = Resources.LoadAll<AnimationClip>(def.folder).Select(c => c.name).Where(n => !n.StartsWith("__preview__")).ToArray();
                log.AppendLine($"{def.fighterId} clips: {string.Join(", ", clipNames)}");
                foreach (var (clip, at) in VersusPoseTries)
                {
                    var rt = VersusPicture(def, Color.white, true, out _, def.height, 1f, clip, at);
                    if (rt == null) continue;
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(poseDir, $"{def.fighterId}_{clip}_{at * 100:00}.png"), tex.EncodeToPNG());
                    Destroy(tex);
                    rt.Release();
                    Destroy(rt);
                }
                yield return null;
            }
            // Every fighter on each side once, then bosses against each other.
            var pairs = Enumerable.Range(0, roster.Length).Select(i => (i, (i + 1) % roster.Length)).ToList();
            int Find(string id) => System.Array.FindIndex(roster, d => d.fighterId == id);
            foreach (var (a, b) in new[] { ("gorilla", "dino"), ("megaton", "dino"), ("dino", "chromesea"), ("megaton", "gorilla") })
                if (Find(a) >= 0 && Find(b) >= 0) pairs.Add((Find(a), Find(b)));
            for (int i = 0; i < pairs.Count; i++)
            {
                playerPick = pairs[i].Item1;
                rivalPick = pairs[i].Item2;
                arenaPick = (ArenaKind)arenas[i % arenas.Length];
                StartFight();
                yield return null; // the pictures are taken in this frame's Update
                yield return null;
                log.AppendLine($"{roster[playerPick].displayName} vs {roster[rivalPick].displayName}: versus {(Versusing ? "showing" : "NOT SHOWING")}, pictures {(versusLeft != null ? "ok" : "MISSING")}/{(versusRight != null ? "ok" : "MISSING")}");
                if (i == 0)
                {
                    yield return Wait(0.18f);
                    yield return Shoot("slide.png");
                    yield return Wait(VersusSlamAt + 0.04f - (GorillaClock.time - versusStart));
                    yield return Shoot("slam.png");
                }
                yield return Wait(1.6f - (GorillaClock.time - versusStart));
                yield return Shoot($"{i:00}_{Safe(roster[playerPick].displayName)}_vs_{Safe(roster[rivalPick].displayName)}.png");
                if (i == 0)
                {
                    float until = GorillaClock.time + 8f;
                    while ((Versusing || Readying) && GorillaClock.time < until) yield return null;
                    log.AppendLine($"after versus: versus {Versusing}, ready {Readying}, t={GorillaClock.time - versusStart:0.00}s");
                    yield return Wait(0.3f);
                    yield return Shoot("after.png");
                }
            }
            Application.logMessageReceived -= grab;
            log.AppendLine($"\n{errors} errors");
            File.WriteAllText(Path.Combine(folder, "versus.txt"), log.ToString());
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            Debug.Log("VERSUS SHOTS done\n" + log);
            UnityEditor.EditorApplication.isPlaying = false;
            UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
