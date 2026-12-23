#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: a review clip of every fighter's own two specials (keys 1 and 2) for the five fighters who
    /// used to share Pounce and Charge (StageShots.OwnSpecialsClipFromCommandLine, or BUBBA_OWN_CLIP=<folder>).
    /// Each special is used once against Jacke Nelson. Writes frames/f00000.jpg, captions.txt ("frame|text")
    /// and specials.txt (damage dealt and meter spent by each, and any errors).
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeOwnSpecialsClip()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_OWN_CLIP");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.OwnSpecialsClip(folder));
        }

        private IEnumerator OwnSpecialsClip(string folder)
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

            int jacke = System.Array.FindIndex(roster, d => d.fighterId == "gorilla");
            Vector3 To(GorillaFighter f) => (f.opponent.transform.position - f.transform.position).normalized;
            // fighter, special, how far away to start (metres, at their size)
            var plan = new (string fighter, string id, float gap)[]
            {
                ("fireking", "flame-wave", 4.5f), ("fireking", "fire-tornado", 3f), ("fireking", "magma-lunge", 4f),
                ("chromesea", "chrome-whip", 4.5f), ("chromesea", "mercury-geyser", 4f),
                ("megaton", "piston-punch", 4f), ("megaton", "megaton-drop", 4f),
                ("icequeen", "frost-nova", 1.8f), ("icequeen", "blizzard", 3f),
                ("siraurelius", "knights-riposte", 1.6f), ("siraurelius", "javelin-rain", 4f),
            };
            // BUBBA_OWN_ONLY=megaton-drop,piston-punch records just those.
            string only = System.Environment.GetEnvironmentVariable("BUBBA_OWN_ONLY");
            if (!string.IsNullOrEmpty(only)) { var keep = only.Split(','); plan = plan.Where(x => keep.Contains(x.id)).ToArray(); }
            foreach (var p in plan)
            {
                int me = System.Array.FindIndex(roster, d => d.fighterId == p.fighter);
                var a = abilityLibrary.Find(p.id);
                if (me < 0 || a == null) { log.AppendLine($"{p.fighter} {p.id}: missing"); continue; }
                int bars = GorillaFighter.BarsFor(a);
                arenaPick = ArenaKind.BoxingRing; playerPick = me; rivalPick = jacke; testNextArena = -1;
                int step = 0; float at = 0f, hp0 = 0f, bars0 = 0f;
                bool riposte = p.id == "knights-riposte";
                // For the riposte, Jacke swings at him once he's on guard.
                testRivalDriver = null;
                if (riposte)
                    testRivalDriver = f =>
                    {
                        var c = GorillaCommand.None;
                        if (step == 2 && GorillaClock.time - at > 0.25f && GorillaClock.time - at < 0.4f) c.swing = true;
                        return c;
                    };
                testDriver = f =>
                {
                    var c = GorillaCommand.None;
                    f.specials = new[] { a };
                    if (step == 0) { f.SetForTest(3f); step = 1; at = GorillaClock.time; return c; }
                    float gap = f.Distance / Mathf.Max(0.01f, f.scale);
                    if (step == 1)
                    {
                        if (gap > p.gap + 0.4f) { c.worldMove = To(f); return c; }
                        if (gap < p.gap - 0.4f) { c.worldMove = -To(f); return c; }
                        if (GorillaClock.time - at < 0.8f || f.Busy) return c;
                        hp0 = f.opponent.Health; bars0 = f.BarsExact;
                        c.special = 0; step = 2; at = GorillaClock.time;
                        return c;
                    }
                    if (step == 2 && !f.InSpecial && !f.Busy && GorillaClock.time - at > 0.5f)
                    {
                        log.AppendLine($"{roster[me].displayName}: {a.displayName} ({bars} bar{(bars > 1 ? "s" : "")}): {hp0 - f.opponent.Health:0.0} damage, meter {bars0:0.0} -> {f.BarsExact:0.0}, {GorillaClock.time - at:0.0} s");
                        step = 3;
                    }
                    return c;
                };
                StartFight();
                for (int i = 0; i < 360 && step < 3; i++)
                {
                    yield return null;
                    Caption($"{roster[me].displayName.ToUpper()}: {a.displayName.ToUpper()} ({bars} bar{(bars > 1 ? "s" : "")})");
                    Shoot();
                }
                if (step < 3) log.AppendLine($"{roster[me].displayName}: {a.displayName}: did not finish (step {step})");
                for (int i = 0; i < 30; i++) { yield return null; Shoot(); }
            }

            testDriver = testRivalDriver = null;
            testNextArena = -1;
            Application.logMessageReceived -= grab;
            log.AppendLine($"\n{frameNo} frames, {errors.Count} errors");
            foreach (var e in errors.Distinct().Take(20)) log.AppendLine(e);
            File.WriteAllText(Path.Combine(folder, "captions.txt"), captions.ToString());
            File.WriteAllText(Path.Combine(folder, "specials.txt"), log.ToString());
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            Debug.Log("OWN SPECIALS CLIP done\n" + log);
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
