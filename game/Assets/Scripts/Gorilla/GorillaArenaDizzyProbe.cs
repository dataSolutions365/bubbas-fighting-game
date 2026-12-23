#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: why does a Dizzy Dash sometimes not make them dizzy? (BUBBA_DIZZY_PROBE=<folder>)
    /// Speed Zinc against the real computer opponent (Speed Zinc too, as in Preston's fight), many times.
    /// Logs the opponent's state when the dash starts and when the spin should take hold, what the dash
    /// did (dizzy, blocked, refused and why), how long they stayed dizzy, and whether they hit back during it.
    /// Saves a frame strip of every try.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeDizzyProbe()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_DIZZY_PROBE");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.DizzyProbe(folder));
        }

        private static string StateOf(GorillaFighter f) =>
            $"clip={(f.Current != null ? f.Current.clip : "idle")} block={f.IsBlocking} down={f.IsDown} special={f.InSpecial} dizzy={f.IsDizzy} air={f.IsAirborne} cant={f.DizzyBlocker}";

        private IEnumerator DizzyProbe(string folder)
        {
            Directory.CreateDirectory(folder);
            var log = new StringBuilder();
            LeaveHomeScene();
            onHome = false;
            AudioListener.volume = 0f;
            Time.captureFramerate = 30;
            const int W = 640, H = 360;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 2 };
            int zinc = System.Array.FindIndex(roster, d => d.fighterId == "hedgehog");
            int dizzyCount = 0, tries = 0;
            for (int trial = 0; trial < 12; trial++)
            {
                arenaPick = trial % 2 == 0 ? ArenaKind.Fire : ArenaKind.BoxingRing;
                playerPick = zinc; rivalPick = zinc;
                int step = 0; float at = 0f, pressAt = Random.Range(1.5f, 4f);
                string atPress = "", atSpin = "";
                float dizzyFrom = -1f, dizzyTo = -1f, hpAtDash = 0f, hpLost = 0f;
                testRivalDriver = f => cpu.Decide(f, null);
                testDriver = f =>
                {
                    var c = GorillaCommand.None;
                    if (step == 0) { f.SetForTest(1f); step = 1; at = GorillaClock.time; return c; }
                    if (step == 1 && GorillaClock.time - at < pressAt) { if (f.Distance > 2.5f) c.worldMove = (f.opponent.transform.position - f.transform.position).normalized; return c; }
                    if (step == 1 && !f.Busy) { c.signature = true; step = 2; at = GorillaClock.time; atPress = StateOf(f.opponent); hpAtDash = f.Health; }
                    return c;
                };
                GorillaFighter.StunLog = new System.Collections.Generic.List<string>();
                StartFight();
                float t0 = GorillaClock.time;
                var frames = new System.Collections.Generic.List<Texture2D>();
                for (int i = 0; i < 900; i++)
                {
                    yield return null;
                    if (player == null || rival == null) break;
                    if (step == 2 && player.IsDashing && atSpin == "" && player.DizzyNote != "") atSpin = player.DizzyNote + " | " + StateOf(rival);
                    bool wasDizzy = dizzyTo >= 0f && dizzyTo >= GorillaClock.time - at - 0.05f;
                    if (step >= 2 && rival.IsDizzy) { if (dizzyFrom < 0f) dizzyFrom = GorillaClock.time - at; dizzyTo = GorillaClock.time - at; }
                    else if (step >= 2 && wasDizzy) GorillaFighter.StunLog.Add($"t={GorillaClock.time:0.00} dizzy ENDED (press was t={at:0.00}); rival {StateOf(rival)}");
                    if (step == 2 && GorillaClock.time - at > 0.2f && !player.IsDashing) step = 3;
                    if (i % 6 == 0 && frames.Count < 48)
                    {
                        cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                        frames.Add(Grab(rt, W, H));
                    }
                    if (step == 3 && GorillaClock.time - at > 6f) break;
                }
                if (player == null || rival == null) continue;
                hpLost = hpAtDash - player.Health;
                tries++;
                if (dizzyFrom >= 0f) dizzyCount++;
                log.AppendLine($"try {trial} ({arenaPick}): at press [{atPress}]");
                log.AppendLine($"   spin: [{(atSpin == "" ? "never reached the spin / no note: " + player.DizzyNote : atSpin)}]");
                log.AppendLine($"   dizzy {(dizzyFrom < 0f ? "NEVER" : $"from {dizzyFrom:0.0}s to {dizzyTo:0.0}s after the press")}; Speed Zinc lost {hpLost:0} health in the 6 s after the press");
                foreach (var line in GorillaFighter.StunLog) log.AppendLine("     " + line);
                GorillaFighter.StunLog = null;
                WriteStrip(frames, W, H, 8, Path.Combine(folder, $"try_{trial:00}.jpg"));
                foreach (var t in frames) Destroy(t);
                File.WriteAllText(Path.Combine(folder, "dizzy.txt"), log.ToString());
            }
            log.AppendLine($"\n{dizzyCount} of {tries} tries made them dizzy");
            testDriver = testRivalDriver = null;
            File.WriteAllText(Path.Combine(folder, "dizzy.txt"), log.ToString());
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            Debug.Log("DIZZY PROBE done\n" + log);
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
