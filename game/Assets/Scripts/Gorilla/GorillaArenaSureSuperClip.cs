#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: every fighter's super (V) against someone trying hard to stop it
    /// (StageShots.SureSuperClipFromCommandLine, or BUBBA_SURE_SUPER=<folder>).
    /// The other fighter stands 6 m away holding block, and starts its own special the moment the super
    /// is pressed. The super must still land. Then Fire King's Eruption and Ice Queen's Glacier Spikes
    /// with the other fighter right up against them, punching. Writes frames/f00000.jpg, captions.txt
    /// ("frame|text") and supers.txt (damage dealt by each, LANDED or MISSED, and any errors).
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeSureSuperClip()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_SURE_SUPER");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.SureSuperClip(folder));
        }

        private IEnumerator SureSuperClip(string folder)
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
            int frameNo = 0, landed = 0, tried = 0;
            string caption = "";
            void Caption(string c) { if (c == caption) return; caption = c; captions.AppendLine($"{frameNo}|{c}"); }
            void Shoot()
            {
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                var prev = RenderTexture.active; RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(frameDir, $"f{frameNo:00000}.jpg"), tex.EncodeToJPG(85));
                frameNo++;
            }
            Vector3 To(GorillaFighter f) => (f.opponent.transform.position - f.transform.position).normalized;

            int jacke = System.Array.FindIndex(roster, d => d.fighterId == "gorilla");
            int dino = System.Array.FindIndex(roster, d => d.fighterId == "dino");
            var ids = new[] { "gorilla", "hedgehog", "dino", "warrior", "fireking", "chromesea", "megaton", "icequeen", "metalzinc", "siraurelius" };
            string only = System.Environment.GetEnvironmentVariable("BUBBA_SURE_ONLY");
            if (!string.IsNullOrEmpty(only)) { var keep = only.Split(','); ids = ids.Where(keep.Contains).ToArray(); }

            // 1. Supers: far away, blocking, and firing back.
            foreach (var id in ids)
            {
                int me = System.Array.FindIndex(roster, d => d.fighterId == id);
                if (me < 0) continue;
                int them = id == "gorilla" ? dino : jacke;
                arenaPick = ArenaKind.BoxingRing; playerPick = me; rivalPick = them; testNextArena = -1;
                int step = 0; float at = 0f, hp0 = 0f; bool sawSuper = false;
                testRivalDriver = r =>
                {
                    var c = GorillaCommand.None;
                    if (step <= 1) { r.SetForTest(3f); c.block = true; } // on guard, with a full meter
                    if (step == 2 && GorillaClock.time - at < 0.1f) c.signature = true; // fires back the moment the super is pressed
                    return c;
                };
                testDriver = f =>
                {
                    var c = GorillaCommand.None;
                    if (f.InSuper) sawSuper = true;
                    if (step == 0) { f.SetForTest(3f); step = 1; at = GorillaClock.time; return c; }
                    if (step == 1)
                    {
                        float gap = f.Distance / Mathf.Max(0.01f, f.scale);
                        if (gap < 5.5f && GorillaClock.time - at < 3f) { c.worldMove = -To(f); return c; }
                        if (GorillaClock.time - at < 1.2f || f.Busy) return c;
                        hp0 = f.opponent.Health;
                        c.super = true; step = 2; at = GorillaClock.time;
                        return c;
                    }
                    if (step == 2 && GorillaClock.time - at > 0.5f && !f.InSuper && !f.Busy)
                    {
                        float dealt = hp0 - f.opponent.Health;
                        bool ok = sawSuper && dealt >= 15f;
                        tried++; if (ok) landed++;
                        log.AppendLine($"{roster[me].displayName}: {GorillaFighter.SuperName(f.superMove)} vs {roster[them].displayName} (blocking, 6 m away, firing back): {(ok ? "LANDED" : "MISSED")}, {dealt:0.0} damage, {GorillaClock.time - at:0.0} s");
                        step = 3;
                    }
                    return c;
                };
                StartFight();
                for (int i = 0; i < 420 && step < 3; i++)
                {
                    yield return null;
                    Caption($"{roster[me].displayName.ToUpper()}: SUPER vs a guard 6 m away firing back");
                    Shoot();
                }
                if (step < 3) log.AppendLine($"{roster[me].displayName}: super did not finish (step {step})");
                for (int i = 0; i < 25; i++) { yield return null; Shoot(); }
            }

            // 2. Fire King's Eruption and Ice Queen's Glacier Spikes (G) with the other fighter right up close, punching.
            foreach (var id in new[] { "fireking", "icequeen" })
            {
                if (!string.IsNullOrEmpty(only) && !only.Split(',').Contains(id)) continue;
                int me = System.Array.FindIndex(roster, d => d.fighterId == id);
                if (me < 0) continue;
                arenaPick = ArenaKind.BoxingRing; playerPick = me; rivalPick = jacke; testNextArena = -1;
                int step = 0; float at = 0f, hp0 = 0f, near = 0f;
                testRivalDriver = r =>
                {
                    var c = GorillaCommand.None;
                    if (r.Distance / Mathf.Max(0.01f, r.scale) > 1.0f) c.worldMove = To(r);
                    else if (step == 2 && GorillaClock.time - at > 0.05f) c.swing = GorillaClock.frame % 12 == 0;
                    return c;
                };
                testDriver = f =>
                {
                    var c = GorillaCommand.None;
                    if (step == 0) { f.SetForTest(3f); step = 1; at = GorillaClock.time; return c; }
                    if (step == 1)
                    {
                        if (GorillaClock.time - at < 2.5f || f.Busy) return c; // Jacke has walked right up to him by now
                        hp0 = f.opponent.Health; near = f.Distance;
                        c.ultimate = true; step = 2; at = GorillaClock.time;
                        return c;
                    }
                    if (step == 2 && GorillaClock.time - at > 0.5f && !f.InSpecial && !f.Busy)
                    {
                        float dealt = hp0 - f.opponent.Health;
                        log.AppendLine($"{roster[me].displayName}: {GorillaFighter.SignatureName(f.ultimate)} with Jacke {near:0.00} m away, punching: {(dealt > 5f ? "HIT" : "MISSED")}, {dealt:0.0} damage, {GorillaClock.time - at:0.0} s");
                        step = 3;
                    }
                    return c;
                };
                StartFight();
                for (int i = 0; i < 300 && step < 3; i++)
                {
                    yield return null;
                    Caption($"{roster[me].displayName.ToUpper()}: {GorillaFighter.SignatureName(roster[me].ultimate).ToUpper()} UP CLOSE");
                    Shoot();
                }
                if (step < 3) log.AppendLine($"{roster[me].displayName}: ultimate did not finish (step {step})");
                for (int i = 0; i < 25; i++) { yield return null; Shoot(); }
            }

            testDriver = testRivalDriver = null;
            testNextArena = -1;
            Application.logMessageReceived -= grab;
            log.Insert(0, $"Supers landed: {landed} of {tried}\n\n");
            log.AppendLine($"\n{frameNo} frames, {errors.Count} errors");
            foreach (var e in errors.Distinct().Take(20)) log.AppendLine(e);
            File.WriteAllText(Path.Combine(folder, "captions.txt"), captions.ToString());
            File.WriteAllText(Path.Combine(folder, "supers.txt"), log.ToString());
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            Debug.Log("SURE SUPER CLIP done\n" + log);
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
