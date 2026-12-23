#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: a review clip for the special meter fixes (StageShots.MeterClipFromCommandLine, or
    /// BUBBA_METER_CLIP=<folder>). Speed Zinc against Jacke Nelson:
    ///   1  2 bars, Punch Flurry (1 bar): 1 bar left.   3 bars, Around the World (2 bars): 1 bar left.
    ///   2  Dizzy Dash on somebody holding their guard: they still get dizzy and can be hit.
    ///   3  2 bars, Speed Kick (2 bars) into the volcano for the knockout: 0 bars left, Speed Zinc leaps in
    ///      over the flames and lands inside; FINISH THEM, then the F5 tornado.
    /// Writes every frame (frames/f00000.jpg), captions.txt ("frame|text" when the caption changes) and meter.txt.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeMeterClip()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_METER_CLIP");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.MeterClip(folder));
        }

        private IEnumerator MeterClip(string folder)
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
            string Bars(GorillaFighter f) => $"{f.BarsExact:0.0}";

            int zinc = System.Array.FindIndex(roster, d => d.fighterId == "hedgehog");
            int jacke = System.Array.FindIndex(roster, d => d.fighterId == "gorilla");
            var flurry = abilityLibrary.Find("punch-flurry");
            var kick = abilityLibrary.Find("speed-kick");

            // ----- 1: the meter only loses what the special costs -----
            arenaPick = ArenaKind.BoxingRing; playerPick = zinc; rivalPick = jacke; testNextArena = -1;
            int step = 0; float at = 0f;
            testRivalDriver = null;
            testDriver = f =>
            {
                var c = GorillaCommand.None;
                f.specials = new[] { flurry, kick };
                if (f.Distance > 2.2f) { c.worldMove = (f.opponent.transform.position - f.transform.position).normalized; return c; }
                if (f.Busy || f.InSpecial) return c;
                if (step == 0) { f.SetForTest(2f); step = 1; at = GorillaClock.time; }
                else if (step == 1 && GorillaClock.time - at > 1.2f) { c.special = 0; step = 2; at = GorillaClock.time; }
                else if (step == 3) { f.SetForTest(3f); step = 4; at = GorillaClock.time; }
                else if (step == 4 && GorillaClock.time - at > 1.2f) { c.ultimate = true; step = 5; at = GorillaClock.time; }
                return c;
            };
            StartFight();
            for (int i = 0; i < 900 && step < 6; i++)
            {
                yield return null;
                if (step == 2 && GorillaClock.time - at > 0.4f && !player.InSpecial && !player.Busy) { log.AppendLine($"Punch Flurry (1 bar) from 2 bars: {Bars(player)} bars left"); step = 3; at = GorillaClock.time; }
                if (step == 5 && GorillaClock.time - at > 0.4f && !player.InSpecial && !player.Busy) { log.AppendLine($"Around the World (2 bars) from 3 bars: {Bars(player)} bars left"); step = 6; }
                Caption(step <= 1 ? $"Speed Zinc has 2 bars. Using PUNCH FLURRY (costs 1 bar)..."
                    : step == 2 ? $"PUNCH FLURRY (1 bar)   meter: {Bars(player)} bars"
                    : step == 3 ? $"2 bars - 1 = {Bars(player)} bar left"
                    : step == 4 ? $"Now 3 bars. Using AROUND THE WORLD (costs 2 bars)..."
                    : $"AROUND THE WORLD (2 bars)   meter: {Bars(player)} bars");
                Shoot();
            }
            Caption($"3 bars - 2 = {Bars(player)} bar left");
            for (int i = 0; i < 40; i++) { yield return null; Shoot(); }

            // ----- 2: Dizzy Dash. Jacke isn't guarding when it starts: he throws his guard up once he
            // sees it coming, too late, and is dizzy for 3 seconds after. Then a guard that was already up: blocked.
            for (int round = 0; round < 2; round++)
            {
                bool guardFirst = round == 1;
                arenaPick = ArenaKind.BoxingRing; step = 0;
                bool everDizzy = false; float hp0 = 0f, dizzyFor = 0f;
                testRivalDriver = f =>
                {
                    var c = GorillaCommand.None;
                    if (f.IsDizzy) return c;
                    if (guardFirst) { c.block = step < 3; return c; }
                    if (f.opponent.IsDashing) { c.block = true; return c; } // reacts to the blur, too late
                    if (step >= 3) { c.worldMove = (f.opponent.transform.position - f.transform.position).normalized; c.swing = f.Distance < 1.8f && Mathf.Repeat(GorillaClock.time, 0.6f) < 0.1f; }
                    return c;
                };
                testDriver = f =>
                {
                    var c = GorillaCommand.None;
                    f.specials = new[] { flurry, kick };
                    if (step == 0) { f.SetForTest(1f); step = 1; at = GorillaClock.time; return c; }
                    if (step == 1 && f.Distance > 2.4f) { c.worldMove = (f.opponent.transform.position - f.transform.position).normalized; return c; }
                    if (step == 1 && GorillaClock.time - at > 0.8f && !f.Busy) { c.signature = true; step = 2; at = GorillaClock.time; return c; }
                    if (step == 2 && !f.InSpecial && GorillaClock.time - at > 0.5f) { step = 3; at = GorillaClock.time; }
                    if (step == 3 && f.opponent.IsDizzy)
                    {
                        if (f.Distance > 1.6f) { c.worldMove = (f.opponent.transform.position - f.transform.position).normalized; return c; }
                        c.swing = Mathf.Repeat(GorillaClock.time, 0.5f) < 0.1f;
                    }
                    return c;
                };
                StartFight();
                for (int i = 0; i < (guardFirst ? 150 : 260); i++)
                {
                    yield return null;
                    if (step == 2 && hp0 == 0f) hp0 = rival.Health;
                    if (rival.IsDizzy) { everDizzy = true; dizzyFor += Time.deltaTime; }
                    Caption(guardFirst
                        ? (step < 2 ? "Now Jacke has his guard up BEFORE the dash..." : player.DizzyNote == "blocked" ? "...so he BLOCKS it (a little chip damage)" : "Dizzy Dash...")
                        : step < 2 ? "Jacke is NOT guarding. DIZZY DASH!"
                        : step == 2 ? (rival.IsDizzy ? "He put his guard up too late: DIZZY" : "Running rings round him...")
                        : rival.IsDizzy ? "Dizzy for 3 seconds after the dash: free hits" : "Dizzy wears off");
                    Shoot();
                }
                log.AppendLine($"Dizzy Dash, guard {(guardFirst ? "up before" : "raised during the dash")}: dizzy={everDizzy} for {dizzyFor:0.0}s, note={player.DizzyNote}, health {hp0:0} -> {rival.Health:0}");
            }

            // ----- 3: Speed Kick into the volcano for the knockout -----
            arenaPick = ArenaKind.BoxingRing; step = 0; testNextArena = (int)ArenaKind.Fire;
            testRivalDriver = null;
            float leapLow = 99f; bool inFire = false; float kickedAt = -1f;
            testDriver = f =>
            {
                var c = GorillaCommand.None;
                f.specials = new[] { flurry, kick };
                if (step == 0) { f.SetForTest(2f); f.opponent.SetForTest(0f, 4f); step = 1; at = GorillaClock.time; return c; }
                if (step == 1 && f.Distance > 2.4f) { c.worldMove = (f.opponent.transform.position - f.transform.position).normalized; return c; }
                if (step == 1 && GorillaClock.time - at > 1f && !f.Busy) { c.special = 1; step = 2; at = GorillaClock.time; return c; }
                if (step == 2 && f.opponent.Spared && !f.InSpecial) { step = 3; at = GorillaClock.time; }
                if (step == 3 && GorillaClock.time - at > 1.2f) { c.swing = true; step = 4; }
                return c;
            };
            StartFight();
            for (int i = 0; i < 420; i++)
            {
                yield return null;
                if (step >= 2 && kickedAt < 0f && player.InSpecial) { kickedAt = GorillaClock.time; log.AppendLine($"Speed Kick (2 bars) from 2 bars: {Bars(player)} bars left"); }
                if (arenaPick == ArenaKind.Fire)
                {
                    float x = Mathf.Max(Mathf.Abs(player.transform.position.x), Mathf.Abs(player.transform.position.z));
                    if (!player.IsTravelling || player.transform.position.sqrMagnitude < 400f)
                        if (x > ringHalfWidth - 0.3f && x < 20f && player.body != null && player.body.localPosition.y < 0.3f) inFire = true;
                    leapLow = Mathf.Min(leapLow, ringHalfWidth - x);
                }
                Caption(step <= 1 ? "2 bars. SPEED KICK costs 2 bars..."
                    : step == 2 ? (arenaPick == ArenaKind.Fire ? $"Into the volcano! Speed Zinc leaps in over the flames   meter: {Bars(player)} bars" : $"SPEED KICK   meter: {Bars(player)} bars")
                    : step == 3 ? "FINISH THEM! (press punch)"
                    : "F5 - Speed Zinc's finisher (only after a knockout)");
                Shoot();
            }
            log.AppendLine($"Speed Kick arrival: arena={arenaPick} winner touched the edge/fire={inFire}, closest to the edge after landing={leapLow:0.00} m, finisher state={finishState}");

            testDriver = testRivalDriver = null;
            testNextArena = -1;
            Application.logMessageReceived -= grab;
            log.AppendLine($"\n{frameNo} frames, {errors.Count} errors");
            foreach (var e in errors.Distinct().Take(20)) log.AppendLine(e);
            File.WriteAllText(Path.Combine(folder, "meter.txt"), log.ToString());
            File.WriteAllText(Path.Combine(folder, "captions.txt"), captions.ToString());
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            Debug.Log("METER CLIP done\n" + log);
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
