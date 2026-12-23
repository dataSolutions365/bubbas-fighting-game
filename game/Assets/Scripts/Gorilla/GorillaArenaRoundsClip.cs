#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: a review clip of best of three, the announcer and the QUIT button
    /// (StageShots.RoundsClipFromCommandLine, or BUBBA_ROUNDS_CLIP=<folder>). The computer plays both
    /// sides; each round is ended by a knockout blow after a few seconds so the clip stays short.
    ///   1  ROUND 1... FIGHT!  Jacke Nelson knocks Speed Zinc out: YOU WIN ROUND 1, fade.
    ///   2  ROUND 2 (Speed Zinc gets up off the mat)... FIGHT!  PAUSE: the menu, the moves list, RESUME. Speed Zinc takes round 2.
    ///   3  FINAL ROUND... FIGHT!  Jacke wins it: the finisher, YOU WIN 2-1, the shop.
    ///   4  A rematch, then PAUSE, QUIT FIGHT, QUIT: back to the select screen.
    /// Writes every frame with the HUD (frames/f00000.jpg; only outside -batchmode), announcer.txt
    /// ("frame|line" for each line the announcer says, to lay the voice over the clip) and rounds.txt.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeRoundsClip()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_ROUNDS_CLIP");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.RoundsClip(folder));
        }

        private IEnumerator RoundsClip(string folder)
        {
            string frameDir = Path.Combine(folder, "frames");
            Directory.CreateDirectory(frameDir);
            var log = new StringBuilder();
            var lines = new StringBuilder();
            var errors = new List<string>();
            Application.LogCallback grab = (msg, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add($"[{type}] {msg}\n{stack}");
            };
            Application.logMessageReceived += grab;
            Time.captureFramerate = 30;
            int frameNo = 0;
            bool shooting = true;
            bool hud = !Application.isBatchMode;
            // -roundsTouch: record the phone layout (joystick and buttons) instead of the keyboard one.
            if (System.Environment.GetCommandLineArgs().Contains("-roundsTouch")) touch.ForceActive();
            const int W = 1280, H = 720;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            var flat = new Texture2D(W, H, TextureFormat.RGB24, false);

            // Every frame, once it's fully drawn, HUD and all (the Game view). In batch mode there is no
            // Game view, so only the camera's picture is saved (no banners or buttons).
            IEnumerator Shooter()
            {
                var end = new WaitForEndOfFrame();
                while (shooting)
                {
                    yield return end;
                    Texture2D shot;
                    if (hud) shot = ScreenCapture.CaptureScreenshotAsTexture();
                    else
                    {
                        cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                        var prev = RenderTexture.active; RenderTexture.active = rt;
                        flat.ReadPixels(new Rect(0, 0, W, H), 0, 0); flat.Apply();
                        RenderTexture.active = prev;
                        shot = flat;
                    }
                    File.WriteAllBytes(Path.Combine(frameDir, $"f{frameNo:00000}.jpg"), shot.EncodeToJPG(90));
                    if (shot != flat) Destroy(shot);
                    frameNo++;
                }
            }

            announced = line => lines.AppendLine($"{frameNo}|{line}");
            void Note(string what) => log.AppendLine($"{frameNo,5}  {GorillaClock.time,6:0.00}s  {what}  (rounds {playerWins}-{rivalWins}, round {roundNo})");
            IEnumerator Wait(float seconds) { float until = GorillaClock.time + seconds; while (GorillaClock.time < until) yield return null; }
            IEnumerator WaitFor(System.Func<bool> done, float limit) { float until = GorillaClock.time + limit; while (!done() && GorillaClock.time < until) yield return null; }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; } // counts frames, also while paused
            // The knockout blow. A fighter in the middle of a grab or a special can't be hit, so keep trying
            // for up to 4 seconds (it lands as soon as they're hittable).
            IEnumerator KnockOut(GorillaFighter who)
            {
                float until = GorillaClock.time + 4f;
                while (!who.IsKO && !who.Spared && GorillaClock.time < until)
                {
                    who.TakeHit(9999f, true, 0f, who.opponent.transform.position);
                    if (who.IsKO || who.Spared) break;
                    yield return null;
                }
            }

            LeaveHomeScene();
            onHome = false;
            cpuVsCpu = true;
            arenaPick = ArenaKind.BoxingRing;
            playerPick = System.Array.FindIndex(roster, d => d.fighterId == "gorilla");
            rivalPick = System.Array.FindIndex(roster, d => d.fighterId == "hedgehog");
            if (playerPick < 0) playerPick = 0;
            if (rivalPick < 0 || rivalPick == playerPick) rivalPick = (playerPick + 1) % roster.Length;
            StartCoroutine(Shooter());

            // ----- Round 1: Jacke takes it -----
            StartFight();
            Note($"fight starts: {player.displayName} vs {rival.displayName}, best of {RoundsToWin * 2 - 1}, ready text '{ReadyText}'");
            yield return WaitFor(() => !Readying, 5f);
            Note("FIGHT!");
            yield return Wait(3.5f);
            yield return KnockOut(rival);
            Note("round 1 knockout (rival)");
            yield return WaitFor(() => roundNo == 2, 12f);
            Note($"round 2 set up; ready text '{ReadyText}', rival getting up: {rival.IsDown}");

            // ----- Round 2: QUIT, keep fighting, Speed Zinc takes it -----
            yield return WaitFor(() => !Readying, 5f);
            Note("FIGHT!");
            yield return Wait(2f);
            Note($"quit button showing: {QuitAllowed}");
            AskQuit();
            Note("PAUSE pressed: the menu");
            yield return Frames(45);
            ShowMoves();
            Note("MOVES");
            yield return Frames(90);
            pausePage = 0;
            yield return Frames(20);
            KeepFighting();
            Note("RESUME");
            yield return Wait(2.5f);
            yield return KnockOut(player);
            Note("round 2 knockout (player)");
            yield return WaitFor(() => roundNo == 3, 12f);
            Note($"round 3 set up; ready text '{ReadyText}'");

            // ----- Final round: Jacke wins the match -----
            yield return WaitFor(() => !Readying, 5f);
            Note("FIGHT!");
            yield return Wait(3f);
            yield return KnockOut(rival); // the match point: they're left standing, dazed, for the finisher
            Note($"match knockout; finisher state {finishState}, match decided {MatchDecided}");
            yield return WaitFor(() => MatchDecided && slowMo == null && finishState != 1, 25f);
            Note("match over");
            yield return Wait(4.5f);
            Note($"end banner: {KnockoutText()}, reported {matchReported}");

            // ----- A rematch, then quit for real -----
            Rematch();
            Note($"rematch: rounds {playerWins}-{rivalWins}, round {roundNo}");
            yield return WaitFor(() => !Readying, 5f);
            yield return Wait(2f);
            AskQuit();
            Note("PAUSE pressed");
            yield return Frames(30);
            ConfirmQuit();
            Note("QUIT FIGHT: asking");
            yield return Frames(45);
            QuitFight();
            Note($"QUIT confirmed: select screen {selecting}");
            yield return Wait(2f);

            shooting = false;
            yield return null;
            announced = null;
            cpuVsCpu = false;
            Application.logMessageReceived -= grab;
            log.AppendLine($"\n{frameNo} frames ({(hud ? "with HUD" : "batch mode: no HUD")}), {errors.Count} errors");
            foreach (var e in errors.Distinct().Take(20)) log.AppendLine(e);
            File.WriteAllText(Path.Combine(folder, "rounds.txt"), log.ToString());
            File.WriteAllText(Path.Combine(folder, "announcer.txt"), lines.ToString());
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            Debug.Log("ROUNDS CLIP done\n" + log);
            UnityEditor.EditorApplication.isPlaying = false;
            UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
