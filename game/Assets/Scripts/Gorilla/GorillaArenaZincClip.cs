#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: a review clip for jump attacks and Metal Zinc's robot specials
    /// (StageShots.ZincClipFromCommandLine, or BUBBA_ZINC_CLIP=<folder>):
    ///   1  Jump attacks: Speed Zinc jumps in and kicks on the way down; Jacke Nelson jumps in with a heavy punch.
    ///   2  Metal Zinc against Jacke Nelson: Saw Frenzy, Frisbee Saws, Gatling Arms, Magnet Pull, Rocket Stomp.
    /// Writes every frame (frames/f00000.jpg), captions.txt ("frame|text" when the caption changes) and zinc.txt.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeZincClip()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_ZINC_CLIP");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.ZincClip(folder));
        }

        private IEnumerator ZincClip(string folder)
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

            int speedZinc = System.Array.FindIndex(roster, d => d.fighterId == "hedgehog");
            int jacke = System.Array.FindIndex(roster, d => d.fighterId == "gorilla");
            int metal = System.Array.FindIndex(roster, d => d.fighterId == "metalzinc");
            Vector3 To(GorillaFighter f) => (f.opponent.transform.position - f.transform.position).normalized;

            // ----- 1: jump attacks -----
            string[] who = { "Speed Zinc", "Jacke Nelson" };
            int[] pick = { speedZinc, jacke };
            for (int round = 0; round < 2; round++)
            {
                arenaPick = ArenaKind.BoxingRing; playerPick = pick[round]; rivalPick = round == 0 ? jacke : speedZinc; testNextArena = -1;
                int step = 0, jumps = 0; float at = 0f, hp0 = 0f;
                bool heavy = round == 1;
                testRivalDriver = null;
                testDriver = f =>
                {
                    var c = GorillaCommand.None;
                    if (step == 0) { at = GorillaClock.time; step = 1; return c; }
                    if (step == 1)
                    {
                        // Back off to jumping range, then jump at them.
                        float gap = f.Distance / Mathf.Max(0.01f, f.scale);
                        if (gap < 3.2f) { c.worldMove = -To(f); return c; }
                        if (GorillaClock.time - at < 0.6f || f.Busy) return c;
                        c.slam = true; c.worldMove = To(f); step = 2; at = GorillaClock.time; hp0 = f.opponent.Health; jumps++;
                        return c;
                    }
                    if (step == 2 && f.IsJumping && GorillaClock.time - at > 0.25f) { if (heavy) c.heavy = true; else c.kick = true; step = 3; return c; }
                    if (step == 3 && !f.IsJumping && !f.Busy && GorillaClock.time - at > 1f)
                    {
                        log.AppendLine($"{who[round]} jump {(heavy ? "punch" : "kick")} #{jumps}: {hp0 - f.opponent.Health:0.0} damage");
                        step = jumps < 2 ? 1 : 4; at = GorillaClock.time;
                    }
                    return c;
                };
                StartFight();
                for (int i = 0; i < 420 && step < 4; i++)
                {
                    yield return null;
                    Caption(step <= 1 ? $"JUMP ATTACKS: {who[round]} jumps in..." : $"...and {(heavy ? "PUNCHES" : "KICKS")} on the way down");
                    Shoot();
                }
                for (int i = 0; i < 25; i++) { yield return null; Shoot(); }
            }

            // ----- 2: Metal Zinc's robot specials -----
            var laughFrames = new List<int>();
            System.Action<GorillaFighter> heard = who => laughFrames.Add(frameNo);
            string[] ids = { "saw-frenzy", "frisbee-saws", "gatling-arms", "magnet-pull", "rocket-stomp" };
            for (int s = 0; s < ids.Length; s++)
            {
                var a = abilityLibrary.Find(ids[s]);
                int bars = GorillaFighter.BarsFor(a);
                arenaPick = ArenaKind.RobotFactory; playerPick = metal; rivalPick = jacke; testNextArena = -1;
                int step = 0; float at = 0f, hp0 = 0f, bars0 = 0f;
                // Magnet Pull and the guns start from across the ring; the rest from close in.
                float want = s == 2 || s == 3 ? 5f : s == 4 ? 3.5f : s == 0 ? 4.5f : 2.6f;
                testRivalDriver = null;
                testDriver = f =>
                {
                    var c = GorillaCommand.None;
                    f.specials = new[] { a };
                    if (step == 0) { f.SetForTest(3f); step = 1; at = GorillaClock.time; return c; }
                    float gap = f.Distance / Mathf.Max(0.01f, f.scale);
                    if (step == 1)
                    {
                        if (gap > want + 0.4f) { c.worldMove = To(f); return c; }
                        if (gap < want - 0.4f) { c.worldMove = -To(f); return c; }
                        if (GorillaClock.time - at < 0.8f || f.Busy) return c;
                        hp0 = f.opponent.Health; bars0 = f.BarsExact;
                        c.special = 0; step = 2; at = GorillaClock.time;
                        return c;
                    }
                    if (step == 2 && !f.InSpecial && !f.Busy && GorillaClock.time - at > 0.5f)
                    {
                        log.AppendLine($"{a.displayName} ({bars} bar{(bars > 1 ? "s" : "")}): {hp0 - f.opponent.Health:0.0} damage, meter {bars0:0.0} -> {f.BarsExact:0.0}");
                        step = 3;
                    }
                    return c;
                };
                StartFight();
                player.Laughed -= heard;
                player.Laughed += heard;
                for (int i = 0; i < 360 && step < 3; i++)
                {
                    yield return null;
                    Caption($"METAL ZINC: {a.displayName.ToUpper()} ({bars} bar{(bars > 1 ? "s" : "")})");
                    Shoot();
                }
                if (step < 3) log.AppendLine($"{a.displayName}: did not finish (step {step})");
                for (int i = 0; i < 30; i++) { yield return null; Shoot(); }
            }

            // ----- 3: a grab takedown on the dino (he used to twist sideways with Metal Zinc inside him) -----
            int dino = System.Array.FindIndex(roster, d => d.fighterId == "dino");
            int megaton = System.Array.FindIndex(roster, d => d.fighterId == "megaton");
            string[] climbers = { "Metal Zinc", "Speed Zinc", "Megaton", "Intaragias on Metal Zinc" };
            for (int round = 0; round < 4; round++)
            {
                arenaPick = ArenaKind.DinoValley; testNextArena = -1;
                playerPick = round == 0 ? metal : round == 1 ? speedZinc : round == 2 ? megaton : dino;
                rivalPick = round == 3 ? metal : dino;
                int step = 0; float at = 0f;
                testRivalDriver = null;
                testDriver = f =>
                {
                    var c = GorillaCommand.None;
                    if (step == 0) { at = GorillaClock.time; step = 1; return c; }
                    if (step == 1)
                    {
                        // Close enough to take hold (within the grab's reach of their skin, whatever the two sizes).
                        if (f.Distance > f.Radius + f.opponent.Radius + 0.3f) { c.worldMove = To(f); return c; }
                        if (GorillaClock.time - at < 0.5f || f.Busy) return c;
                        c.grab = true; step = 2; at = GorillaClock.time; return c;
                    }
                    if (step == 2) { c.swing = Mathf.Repeat(GorillaClock.time, 0.2f) < 0.05f; if (GorillaClock.time - at > 1.2f) step = 3; return c; }
                    if (step == 3 && !f.Busy && GorillaClock.time - at > 4f) step = 4;
                    return c;
                };
                StartFight();
                for (int i = 0; i < 300 && step < 4; i++)
                {
                    yield return null;
                    Caption(round == 3 ? "INTARAGIAS GRABS METAL ZINC: GRAB, then PUNCH" : $"TAKEDOWN ON INTARAGIAS ({climbers[round]}): GRAB, then PUNCH");
                    Shoot();
                }
                for (int i = 0; i < 20; i++) { yield return null; Shoot(); }
            }

            testDriver = testRivalDriver = null;
            testNextArena = -1;
            Application.logMessageReceived -= grab;
            log.AppendLine($"\n{frameNo} frames, {errors.Count} errors");
            foreach (var e in errors.Distinct().Take(20)) log.AppendLine(e);
            File.WriteAllText(Path.Combine(folder, "captions.txt"), captions.ToString());
            // A sound track for the clip: silent but for Metal Zinc's laugh where he laughed.
            {
                int rate = GorillaImpact.LaughRate;
                var laugh = GorillaImpact.RobotLaughSamples();
                var track = new float[(int)((frameNo / 30f + 1f) * rate)];
                foreach (int f in laughFrames)
                {
                    int at = (int)(f / 30f * rate);
                    for (int i = 0; i < laugh.Length && at + i < track.Length; i++) track[at + i] += laugh[i] * 0.9f;
                }
                using (var w = new BinaryWriter(File.Create(Path.Combine(folder, "sound.wav"))))
                {
                    w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + track.Length * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                    w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                    w.Write(Encoding.ASCII.GetBytes("data")); w.Write(track.Length * 2);
                    foreach (float v in track) w.Write((short)(Mathf.Clamp(v, -1f, 1f) * 32000f));
                }
                log.AppendLine($"laughs at frames: {string.Join(", ", laughFrames)}");
            }
            File.WriteAllText(Path.Combine(folder, "zinc.txt"), log.ToString());
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            Debug.Log("ZINC CLIP done\n" + log);
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
