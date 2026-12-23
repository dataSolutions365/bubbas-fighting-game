#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: does the computer opponent fight back? (BUBBA_CPU_PROBE=<folder>)
    /// Preston (Dec 23): the computer Megaton walked up to him and kept walking, never attacking,
    /// while he kept hitting him. Each try puts one computer fighter against a test player that
    /// either stands still or walks in and keeps punching, and logs what the computer chose
    /// (its command), what it actually did, and the numbers it decides with, every half second.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeCpuProbe()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_CPU_PROBE");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.CpuProbe(folder));
        }

        private static string CmdText(GorillaCommand c)
        {
            var s = new StringBuilder();
            if (c.worldMove.sqrMagnitude > 0.01f) s.Append($"move({c.worldMove.x:0.0},{c.worldMove.z:0.0}) ");
            if (c.swing) s.Append("swing "); if (c.heavy) s.Append("heavy "); if (c.kick) s.Append("kick ");
            if (c.flipKick) s.Append("flip "); if (c.slam) s.Append("slam "); if (c.lunge) s.Append("lunge ");
            if (c.grab) s.Append("grab "); if (c.block) s.Append("block "); if (c.signature) s.Append("SIG ");
            if (c.ultimate) s.Append("ULT "); if (c.super) s.Append("SUPER "); if (c.special >= 0) s.Append($"special{c.special} ");
            if (c.hammer) s.Append("hammer ");
            return s.Length == 0 ? "-" : s.ToString().Trim();
        }

        private IEnumerator CpuProbe(string folder)
        {
            Directory.CreateDirectory(folder);
            var log = new StringBuilder();
            var summary = new StringBuilder();
            LeaveHomeScene();
            onHome = false;
            AudioListener.volume = 0f;
            int fps = 30;
            int.TryParse(System.Environment.GetEnvironmentVariable("BUBBA_CPU_PROBE_FPS") ?? "", out fps);
            if (fps <= 0) fps = 30;
            Time.captureFramerate = fps; // a phone can run at 20 or less
            log.AppendLine($"frame rate {fps}");
            const int W = 480, H = 270;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 2 };
            string only = System.Environment.GetEnvironmentVariable("BUBBA_CPU_PROBE_RIVALS");
            var rivals = new List<string>(string.IsNullOrEmpty(only) ? new[] { "megaton", "gorilla", "fireking", "icequeen", "hedgehog" } : only.Split(','));
            string playerId = System.Environment.GetEnvironmentVariable("BUBBA_CPU_PROBE_PLAYER");
            if (string.IsNullOrEmpty(playerId)) playerId = "hedgehog";
            int me = System.Array.FindIndex(roster, d => d.fighterId == playerId);
            if (me < 0) { log.AppendLine($"no player fighter {playerId}, using Speed Zinc"); me = System.Array.FindIndex(roster, d => d.fighterId == "hedgehog"); }
            var arenas = new[] { ArenaKind.BoxingRing, ArenaKind.Street, ArenaKind.Foundry }; // Foundry: Megaton's home on the ladder
            int trial = 0;
            foreach (var rid in rivals)
                for (int a = 0; a < arenas.Length; a++)
                    for (int mode = 0; mode < 3; mode++) // 0 test player stands still, 1 it walks in and keeps punching, 2 it holds the stick into them and punches (a thumb on the joystick)
                    {
                        int ri = System.Array.FindIndex(roster, d => d.fighterId == rid);
                        if (ri < 0) { log.AppendLine($"no fighter {rid}"); continue; }
                        arenaPick = arenas[a]; playerPick = me; rivalPick = ri;
                        GorillaCommand last = GorillaCommand.None;
                        int attacksBegun = 0, specials = 0, thinkAttacks = 0, walkFrames = 0, frames = 0, blocks = 0, hitsTaken = 0;
                        GorillaMove prev = null; bool wasSpecial = false; float hp0 = -1f;
                        GorillaMove prevLogged = null; float sameSince = 0f;
                        float punchAt = 0f, lastAttackAt = -1f, longestQuiet = 0f;
                        testRivalDriver = f => { last = cpu.Decide(f, null); return last; };
                        testDriver = f =>
                        {
                            var c = GorillaCommand.None;
                            if (mode == 0) return c;
                            if (mode == 2) c.worldMove = f.ToOpponent;
                            if (f.Distance > 1.6f * f.scale) { c.worldMove = f.ToOpponent; return c; }
                            if (Time.time > punchAt && !f.Busy) { c.swing = true; punchAt = Time.time + 0.25f; }
                            return c;
                        };
                        StartFight();
                        var strip = new List<Texture2D>();
                        string name = $"{trial:00}_{rid}_{arenaPick}_{(mode == 0 ? "still" : mode == 1 ? "punching" : "pushing")}";
                        log.AppendLine($"=== {name}: player {player.displayName} vs rival {rival.displayName} scale={rival.scale:0.000} radius={rival.Radius:0.00} flat={rival.flat}; player scale={player.scale:0.000} radius={player.Radius:0.00}");
                        float t0 = Time.time, nextLog = 0f;
                        for (int i = 0; i < 30 * 20; i++)
                        {
                            yield return null;
                            if (player == null || rival == null || rival.IsKO || player.IsKO) break;
                            if (Readying || RoundBreak) continue;
                            if (hp0 < 0f) hp0 = player.Health;
                            frames++;
                            var cur = rival.Current;
                            if (cur != prevLogged) { prevLogged = cur; sameSince = Time.time; }
                            bool began = (cur != null && cur != prev && cur.damage > 0f) || (rival.InSpecial && !wasSpecial);
                            if (cur != null && cur != prev && cur.damage > 0f) attacksBegun++;
                            if (lastAttackAt < 0f) lastAttackAt = Time.time;
                            if (began) lastAttackAt = Time.time;
                            longestQuiet = Mathf.Max(longestQuiet, Time.time - lastAttackAt);
                            prev = cur;
                            if (rival.InSpecial && !wasSpecial) specials++;
                            wasSpecial = rival.InSpecial;
                            if (last.AnyAttack) thinkAttacks++;
                            if (last.worldMove.sqrMagnitude > 0.01f && cur == null) walkFrames++;
                            if (rival.IsBlocking) blocks++;
                            float t = Time.time - t0;
                            if (t >= nextLog)
                            {
                                nextLog += 0.5f;
                                log.AppendLine($"  t={t,5:0.0} dist={rival.Distance:0.00} dist/scale={rival.Distance / Mathf.Max(0.01f, rival.scale):0.00} bars={rival.Bars} overheat={rival.Overheated} cmd=[{CmdText(last)}] clip={(cur != null ? cur.clip : "none")} block={rival.IsBlocking} busy={rival.Busy} special={rival.InSpecial} hp={rival.Health:0}/{player.Health:0}");
                                if (cur != null && cur == prevLogged && Time.time - sameSince > 3f)
                                    log.AppendLine($"      STUCK? rival {rival.DebugState} | player clip={(player.Current != null ? player.Current.clip : "none")} {player.DebugState}");
                            }
                            if (i % 15 == 0 && strip.Count < 40)
                            {
                                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                                strip.Add(Grab(rt, W, H));
                            }
                        }
                        if (player != null && hp0 >= 0f) hitsTaken = Mathf.RoundToInt(hp0 - player.Health);
                        string line = $"{name}: rival chose an attack on {thinkAttacks} frames, began {attacksBegun} attacks and {specials} specials, walked {walkFrames}/{frames} frames, blocked {blocks} frames; longest time without starting an attack {longestQuiet:0.0} s; test player lost {hitsTaken} health";
                        summary.AppendLine(line);
                        log.AppendLine(line);
                        WriteStrip(strip, W, H, 8, Path.Combine(folder, name + ".jpg"));
                        foreach (var tex in strip) Destroy(tex);
                        File.WriteAllText(Path.Combine(folder, "cpu_log.txt"), log.ToString());
                        File.WriteAllText(Path.Combine(folder, "summary.txt"), summary.ToString());
                        trial++;
                    }
            testDriver = testRivalDriver = null;
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            Debug.Log("CPU PROBE done\n" + summary);
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
