#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: no endless combos (BUBBA_COMBO_CHECK=<folder>, StageShots.ComboCheckFromCommandLine).
    /// Every fighter mashes normal attacks for 10 s at a rival that never fights back or blocks
    /// (the worst case). Logs the most clean hits in a row, how often the rival broke free, and the
    /// longest the rival was stuck, from the first hit of a run until it can act again (flinching, dazed or frozen) while standing. Lying on the floor is
    /// left out: stomps on someone down are allowed. FAIL if any fighter keeps the rival stuck over 3 s.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeComboCheck()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_COMBO_CHECK");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.ComboCheck(folder));
        }

        private IEnumerator ComboCheck(string folder)
        {
            Directory.CreateDirectory(folder);
            var log = new StringBuilder();
            LeaveHomeScene();
            onHome = false;
            AudioListener.volume = 0f;
            Time.captureFramerate = 30;
            int fails = 0;
            log.AppendLine("fighter            hits  most-in-a-row  break-frees  longest-stuck-s  slowed-s  result");
            for (int k = 0; k < roster.Length; k++)
            {
                arenaPick = ArenaKind.BoxingRing;
                playerPick = k;
                rivalPick = (k + 1) % roster.Length;
                int n = 0;
                testRivalDriver = f => GorillaCommand.None; // stands there and takes it
                testDriver = f =>
                {
                    var c = GorillaCommand.None;
                    if (f.Distance > 1.6f) { c.worldMove = (f.opponent.transform.position - f.transform.position).normalized; return c; }
                    switch (n++ % 4) { case 0: case 1: c.swing = true; break; case 2: c.kick = true; break; default: c.heavy = true; break; }
                    return c;
                };
                StartFight();
                yield return null;
                if (player == null || rival == null) continue;
                rival.SetForTest(0f, 100000f); // can't be knocked out during the check
                int hits = 0, mostInRow = 0, breakFrees = 0;
                var stretch = new StringBuilder(); string worst = "";
                float stuckFrom = -1f, longest = 0f, slowed = 0f, t0 = GorillaClock.time;
                rival.GotHit += (who, taken, blocked) => { if (!blocked && taken > 0f) { hits++; if (stuckFrom < 0f) { stuckFrom = GorillaClock.time; stretch.Clear(); stretch.Append($"from {GorillaClock.time:0.00}:"); } stretch.Append($" hit@{GorillaClock.time:0.00}(n={who.HitsInCombo})"); } };
                rival.Said += (who, text) => { if (text == "BREAK FREE!") { breakFrees++; stretch.Append($" BREAK@{GorillaClock.time:0.00}"); } };
                while (GorillaClock.time - t0 < 10f && player != null && rival != null)
                {
                    yield return null;
                    mostInRow = Mathf.Max(mostInRow, rival.HitsInCombo);
                    if (rival.IsSlowed) slowed += Time.deltaTime;
                    bool stuck = !rival.IsDown && (rival.Current != null || rival.IsDizzy);
                    // A stretch starts with a hit (turning round as she skims past is not being pinned).
                    if (!stuck && stuckFrom >= 0f)
                    {
                        float len = GorillaClock.time - stuckFrom;
                        if (len > longest) { longest = len; worst = stretch + $" | free@{GorillaClock.time:0.00} clip-before={(rival.Current != null ? rival.Current.clip : "idle")}"; }
                        stuckFrom = -1f;
                    }
                }
                if (stuckFrom >= 0f && GorillaClock.time - stuckFrom > longest) { longest = GorillaClock.time - stuckFrom; worst = stretch + " | (still stuck at the end)"; }
                bool ok = longest <= 3f;
                if (!ok) fails++;
                if (!ok || longest > 2.5f) log.AppendLine($"   longest stretch {roster[k].displayName}: {worst}");
                log.AppendLine($"{roster[k].displayName,-18} {hits,4}  {mostInRow,13}  {breakFrees,11}  {longest,15:0.0}  {slowed,8:0.0}  {(ok ? "ok" : "FAIL")}");
                File.WriteAllText(Path.Combine(folder, "combo.txt"), log.ToString());
            }
            log.AppendLine(fails == 0 ? "\nALL OK" : $"\n{fails} FAIL");
            testDriver = testRivalDriver = null;
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "combo.txt"), log.ToString());
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            Debug.Log("COMBO CHECK done\n" + log);
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
