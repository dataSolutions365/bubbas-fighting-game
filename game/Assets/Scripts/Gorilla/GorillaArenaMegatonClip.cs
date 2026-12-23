#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: a review clip of Megaton's rework (StageShots.MegatonClipFromCommandLine, or BUBBA_MEGATON_CLIP=<folder>).
    ///   1  Spark Plug into Rocket Fist (the combo) on Speed Zinc.
    ///   2  Rocket Fist from across the ring; then into a guard (blocked: it reels back slowly, he's open).
    ///   3  Overclock Barrage, then the arms overheat.
    ///   4  Critical Mass on Speed Zinc.
    ///   5  Critical Mass on Jacke Nelson (a big one: both hands round the chest, thrusters on the way down).
    /// Writes every frame (frames/f00000.jpg), captions.txt ("frame|text" when the caption changes) and megaton.txt.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeMegatonClip()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_MEGATON_CLIP");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.MegatonClip(folder));
        }

        private IEnumerator MegatonClip(string folder)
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
            onHome = false;
            AudioListener.volume = 0f;
            Time.captureFramerate = 30;
            const int W = 960, H = 540;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            int frameNo = 0;
            string caption = "";
            void Caption(string c) { if (c == caption) return; caption = c; captions.AppendLine($"{frameNo}|{c}"); }
            void Shoot()
            {
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                var prev = RenderTexture.active; RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(frameDir, $"f{frameNo:00000}.jpg"), tex.EncodeToJPG(88));
                frameNo++;
            }
            // Each frame is shot after every LateUpdate (the arm IK, the finisher's lifts and throws), not from here.
            var probe = gameObject.AddComponent<CamProbe>();
            probe.run = Shoot;
            Vector3 To(GorillaFighter f) => (f.opponent.transform.position - f.transform.position).normalized;

            int mega = System.Array.FindIndex(roster, d => d.fighterId == "megaton");
            int zinc = System.Array.FindIndex(roster, d => d.fighterId == "hedgehog");
            int jacke = System.Array.FindIndex(roster, d => d.fighterId == "gorilla");
            int step = 0; float at = 0f;
            testNextArena = -1;

            // -megatonFinisherOnly (or BUBBA_MEGATON_FINISHER_ONLY=1): just the LIGHTS OUT scenes (4 and 5).
            bool finisherOnly = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-megatonFinisherOnly") >= 0
                                || System.Environment.GetEnvironmentVariable("BUBBA_MEGATON_FINISHER_ONLY") == "1";
            playerPick = mega; // set here too: scene 1, which sets it, is skipped with -megatonFinisherOnly
            if (!finisherOnly)
            {
            // ----- 1: Spark Plug, cancelled into Rocket Fist as it lands -----
            arenaPick = ArenaKind.BoxingRing; playerPick = mega; rivalPick = zinc;
            testRivalDriver = f => GorillaCommand.None;
            testDriver = f =>
            {
                var c = GorillaCommand.None;
                if (step == 0) { f.SetForTest(3f); step = 1; at = Time.time; return c; }
                if (step == 1 && f.Distance > 2.6f) { c.worldMove = To(f); return c; }
                if (step == 1 && Time.time - at > 0.8f && !f.Busy) { c.signature = true; step = 2; at = Time.time; return c; }
                if (step == 2 && Time.time - at > 0.25f) { c.ultimate = true; step = 3; }
                return c;
            };
            StartFight();
            for (int i = 0; i < 200; i++)
            {
                yield return null;
                Caption(step < 2 ? "1. SPARK PLUG (Q, 1 bar) into ROCKET FIST (G, 2 bars)" : player.InSpecial ? $"{player.ActiveSpecialName}" : "Combo done");
            }
            log.AppendLine($"1 combo: meter left {player.BarsExact:0.0}, Speed Zinc health {rival.Health:0}");

            // ----- 2: Rocket Fist from across the ring, then into a guard -----
            for (int round = 0; round < 2; round++)
            {
                bool guard = round == 1;
                arenaPick = ArenaKind.BoxingRing; step = 0;
                testRivalDriver = f => new GorillaCommand { special = -1, block = guard };
                testDriver = f =>
                {
                    var c = GorillaCommand.None;
                    if (step == 0) { f.SetForTest(2f); step = 1; at = Time.time; return c; }
                    if (step == 1 && f.Distance > 4.6f) { c.worldMove = To(f); return c; }
                    if (step == 1 && f.Distance < 3.6f) { c.worldMove = -To(f); return c; }
                    if (step == 1 && Time.time - at > 0.8f && !f.Busy) { c.ultimate = true; step = 2; at = Time.time; }
                    return c;
                };
                StartFight();
                bool wasOpen = false;
                for (int i = 0; i < 120; i++)
                {
                    yield return null;
                    wasOpen |= player.RocketOpen;
                    Caption(guard ? (player.RocketOpen ? "BLOCKED: the arm reels back slowly. He's open to punishment" : "2b. ROCKET FIST into a guard")
                                  : "2a. ROCKET FIST from across the ring: the chain yanks them in");
                }
                log.AppendLine($"2 rocket fist guard={guard}: opened={wasOpen}, rival health {rival.Health:0}, distance after {player.Distance:0.00}");
            }

            // ----- 3: Overclock Barrage -----
            arenaPick = ArenaKind.BoxingRing; step = 0;
            testRivalDriver = f => GorillaCommand.None;
            testDriver = f =>
            {
                var c = GorillaCommand.None;
                if (step == 0) { f.SetForTest(3f); step = 1; at = Time.time; return c; }
                if (step == 1 && f.Distance > 2.4f) { c.worldMove = To(f); return c; }
                if (step == 1 && Time.time - at > 0.8f && !f.Busy) { c.super = true; step = 2; at = Time.time; return c; }
                if (step == 2 && Time.time - at > 6f) { c.signature = true; step = 3; at = Time.time; } // overheated: nothing comes out
                return c;
            };
            StartFight();
            for (int i = 0; i < 260; i++)
            {
                yield return null;
                Caption(step < 2 ? "3. OVERCLOCK BARRAGE (V, full meter)" : player.Overheated ? "OVERHEATED: no specials for 4 seconds" : "Overclock Barrage");
            }
            log.AppendLine($"3 overclock: Speed Zinc health {rival.Health:0}, overheated now={player.Overheated}");

            }

            // ----- 4 and 5: Critical Mass -----
            foreach (int who in new[] { zinc, jacke })
            {
                arenaPick = ArenaKind.BoxingRing; rivalPick = who; step = 0;
                testRivalDriver = f => GorillaCommand.None;
                testDriver = f =>
                {
                    var c = GorillaCommand.None;
                    if (step == 0) { f.SetForTest(1f); f.opponent.SetForTest(0f, 3f); step = 1; at = Time.time; return c; }
                    if (step == 1 && f.Distance > 2.4f) { c.worldMove = To(f); return c; }
                    if (step == 1 && Time.time - at > 0.6f && !f.Busy) { c.signature = true; step = 2; at = Time.time; return c; }
                    if (step == 2 && f.opponent.Spared && !f.InSpecial) { step = 3; at = Time.time; }
                    if (step == 3 && Time.time - at > 1f) { c.swing = true; step = 4; }
                    return c;
                };
                StartFight();
                for (int i = 0; i < 420 + (int)(GorillaFinisher.BehemothPre * 30f) + 30; i++)
                {
                    yield return null;
                    Caption(step < 3 ? (who == zinc ? "4. Knockout, then the finisher: CRITICAL MASS" : "5. CRITICAL MASS on a big one (Jacke Nelson, 9 ft)")
                        : step == 3 ? "FINISH THEM! (press punch)" : "CRITICAL MASS");
                }
                log.AppendLine($"{(who == zinc ? 4 : 5)} critical mass on {rival.fighterId}: finisher state={finishState}, KO={rival.IsKO}");
            }

            probe.run = null; Destroy(probe);
            testDriver = testRivalDriver = null;
            Application.logMessageReceived -= grab;
            log.AppendLine($"\n{frameNo} frames, {errors.Count} errors");
            foreach (var e in errors.Distinct().Take(20)) log.AppendLine(e);
            File.WriteAllText(Path.Combine(folder, "megaton.txt"), log.ToString());
            File.WriteAllText(Path.Combine(folder, "captions.txt"), captions.ToString());
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            Debug.Log("MEGATON CLIP done\n" + log);
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
