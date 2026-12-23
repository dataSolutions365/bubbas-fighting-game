#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: the specials check (StageShots.SpecialsFromCommandLine, or BUBBA_SPECIALS=<folder>).
    /// Each new fighter fights the gorilla (who just stands there) and uses its Q, G and V specials, one
    /// fresh fight each. Saves a frame strip per special and a log of everything that looks wrong:
    /// errors, a special that never ends, anyone thrown out of the ring, feet off (or through) the
    /// floor, where the separate sword is, and how tall everyone is.
    ///   BUBBA_SPECIALS_WHO="fireking,chromesea,megaton,warrior"  (default: all four)
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeSpecials()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_SPECIALS");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.SpecialsCheck(folder));
        }

        private IEnumerator SpecialsCheck(string folder)
        {
            Directory.CreateDirectory(folder);
            var log = new StringBuilder();
            var errors = new List<string>();
            Application.LogCallback grab = (msg, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    errors.Add($"[{type}] {msg}\n{stack}");
            };
            Application.logMessageReceived += grab;
            LeaveHomeScene();
            onHome = false;
            AudioListener.volume = 0f;
            Time.captureFramerate = 30;
            const int W = 640, H = 360;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 2 };
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            var closeRt = new RenderTexture(320, 320, 24) { antiAliasing = 2 };
            var closeTex = new Texture2D(320, 320, TextureFormat.RGB24, false);
            RenderTexture stillRt = null;
            var closeCam = new GameObject("Hand close-up").AddComponent<Camera>();
            closeCam.enabled = false;
            closeCam.fieldOfView = 30f;
            closeCam.nearClipPlane = 0.05f;

            string who = System.Environment.GetEnvironmentVariable("BUBBA_SPECIALS_WHO") ?? "fireking,chromesea,megaton,warrior";
            int gorilla = System.Array.FindIndex(roster, d => d.fighterId == "gorilla");
            log.AppendLine("roster: " + string.Join(", ", roster.Select((d, i) => $"{i}={d.fighterId}({d.folder})")));

            // Sizes first: everyone stands in the ring next to the gorilla.
            log.AppendLine("\n== Sizes (standing, top of the model above the floor) ==");
            foreach (var id in who.Split(','))
            {
                int k = System.Array.FindIndex(roster, d => d.fighterId == id);
                if (k < 0) { log.AppendLine($"{id}: NOT ON THE ROSTER (model missing?)"); continue; }
                arenaPick = ArenaKind.BoxingRing; playerPick = k; rivalPick = gorilla;
                testDriver = f => GorillaCommand.None;
                StartFight();
                for (int i = 0; i < 45; i++) yield return null;
                log.AppendLine($"{player.fighterId,-10} top={TopOf(player):0.00} m  lowest={Lowest(player):0.00}   vs {rival.fighterId} top={TopOf(rival):0.00} lowest={Lowest(rival):0.00}");
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                Save(rt, tex, Path.Combine(folder, $"size_{id}.jpg"));
            }

            var sigs = new[] { "Q", "G", "V", "H" }; // H: two hammer swings (HammerSmash, then HammerSide), for a fighter with the hammer
            foreach (var id in who.Split(','))
            {
                int k = System.Array.FindIndex(roster, d => d.fighterId == id);
                if (k < 0) continue;
                for (int s = 0; s < (roster[k].hasHammer ? 4 : 3); s++)
                {
                    arenaPick = ArenaKind.BoxingRing; playerPick = k; rivalPick = gorilla;
                    int phase = 0; float pressedAt = -1f, quietSince = -1f;
                    float t0 = GorillaClock.time;
                    string tag = $"{id}_{sigs[s]}";
                    testDriver = f =>
                    {
                        var c = GorillaCommand.None;
                        if (phase == 0)
                        {
                            // Walk in to a good distance, then press it.
                            float want = 2.2f * Mathf.Max(1f, f.scale);
                            if (f.Distance > want && GorillaClock.time - t0 < 4f) { c.worldMove = (f.opponent.transform.position - f.transform.position).normalized; return c; }
                            if (f.Busy) return c;
                            f.FillSpecial();
                            if (s == 0) c.signature = true; else if (s == 1) c.ultimate = true; else if (s == 2) c.super = true; else c.hammer = true;
                            phase = 1; pressedAt = GorillaClock.time;
                        }
                        else if (phase == 1 && s == 3 && GorillaClock.time - pressedAt > 0.35f && GorillaClock.time - pressedAt < 0.7f)
                        {
                            c.hammer = true; // the second press chains into the side swing
                        }
                        return c;
                    };
                    StartFight();
                    int errs0 = errors.Count;
                    float hp0 = rival.Health;
                    var frames = new List<Texture2D>();
                    var closeFrames = new List<Texture2D>();
                    var notes = new StringBuilder();
                    bool started = false, outOfRing = false, sank = false, floated = false;
                    float worstSink = 0f, worstFloat = 0f, maxX = 0f, minHover = 99f, maxHover = 0f;
                    string sigName = "-";
                    int frame = 0;
                    int stills = 0, lastStill = -99;
                    float limit = 14f;
                    for (; frame < limit * 30; frame++)
                    {
                        yield return null;
                        if (player == null || rival == null) break;
                        bool swinging = s == 3 && player.Current != null && player.Current.clip.StartsWith("Hammer");
                        if (swinging && !sigName.Contains(player.Current.clip)) sigName = (sigName == "-" ? "" : sigName + ",") + player.Current.clip;
                        if (phase == 1 && (player.InSpecial || player.InSuper || swinging)) { started = true; if (sigName == "-") sigName = player.Current != null ? player.Current.clip : "?"; }
                        // Done once the special is over and both are back on their feet for a moment.
                        bool quiet = phase == 1 && GorillaClock.time - pressedAt > 0.3f && !player.InSpecial && !player.InSuper && !rival.Busy && !player.Busy;
                        if (quiet) { if (quietSince < 0f) quietSince = GorillaClock.time; } else quietSince = -1f;

                        foreach (var f in new[] { player, rival })
                        {
                            float x = Mathf.Max(Mathf.Abs(f.transform.position.x), Mathf.Abs(f.transform.position.z));
                            maxX = Mathf.Max(maxX, x);
                            if (x > ringHalfWidth + 0.6f && !outOfRing) { outOfRing = true; notes.AppendLine($"   t={frame / 30f:0.0} {f.fighterId} outside the ring at ({f.transform.position.x:0.0},{f.transform.position.z:0.0}), ring half width {ringHalfWidth:0.0}"); }
                            float low = Lowest(f);
                            bool standing = f.Current == null || (!f.IsDown && !f.IsKO && !f.IsAirborne && !f.IsJumping && f.pose != null && !f.pose.free && f.heldBy == null && !f.InSuper && !(f.opponent != null && f.opponent.InSuper));
                            if (low < -0.12f * f.scale) { worstSink = Mathf.Min(worstSink, low); if (!sank) { sank = true; notes.AppendLine($"   t={frame / 30f:0.0} {f.fighterId} below the floor by {-low:0.00} m (clip {(f.Current != null ? f.Current.clip : "idle")})"); } }
                            if (f.fighterId == "chromesea" && standing) { minHover = Mathf.Min(minHover, FeetOf(f)); maxHover = Mathf.Max(maxHover, FeetOf(f)); }
                            else if (standing && FeetOf(f) > 0.15f * f.scale) { worstFloat = Mathf.Max(worstFloat, FeetOf(f)); if (!floated) { floated = true; notes.AppendLine($"   t={frame / 30f:0.0} {f.fighterId} feet {FeetOf(f):0.00} m above the floor while standing (clip {(f.Current != null ? f.Current.clip : "idle")})"); } }
                        }

                        // The separate sword: where is it, and which way does the blade point?
                        var hs = player.GetComponentInChildren<GorillaHeldSword>();
                        if (hs != null && hs.sword != null && frame % 3 == 0)
                        {
                            var rend = hs.sword.GetComponentInChildren<Renderer>();
                            Vector3 c = rend != null ? rend.bounds.center : hs.sword.position;
                            float toHand = hs.hand != null ? Vector3.Distance(hs.sword.position, hs.hand.position) : -1f;
                            float toBack = hs.back != null ? Vector3.Distance(c, hs.back.position) : -1f;
                            if (frame % 15 == 0 || (player.SwordOut && frame % 6 == 0))
                                notes.AppendLine($"   t={frame / 30f:0.0} sword out={player.SwordOut} clip={(player.Current != null ? player.Current.clip : "idle")} gripToHand={toHand:0.00} centreToBack={toBack:0.00} {hs.Report()}");
                        }

                        if (frame % 3 == 0 && frames.Count < 140)
                        {
                            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                            frames.Add(Grab(rt, W, H));
                            // A close-up of the right hand while the sword is out (or the fist on a punch).
                            var hand = player.Bone("RightHand");
                            if (hand != null && (player.SwordOut || player.InSpecial || s == 3 || frame < 6) && closeFrames.Count < 48)
                            {
                                // From where the game camera is (nothing in the way), zoomed in on the upper body and the hand.
                                Vector3 look = Vector3.Lerp(hand.position, player.transform.position + Vector3.up * player.height * 0.7f, 0.5f);
                                closeCam.transform.position = cam.transform.position;
                                closeCam.transform.LookAt(look);
                                float dist = Vector3.Distance(cam.transform.position, look);
                                closeCam.fieldOfView = 2f * Mathf.Atan(0.6f * player.height / dist) * Mathf.Rad2Deg;
                                closeCam.targetTexture = closeRt; closeCam.Render(); closeCam.targetTexture = null;
                                closeFrames.Add(Grab(closeRt, 320, 320));
                            }
                            // Sharp stills of the separate sword: in the hand (from the game camera's side) and on the back (from behind).
                            var held = player.GetComponentInChildren<GorillaHeldSword>();
                            if (held != null && hand != null && stills < 8 && (frame == 3 || (player.SwordOut && held.Report().StartsWith("drawn=1.0") && frame - lastStill >= 9)))
                            {
                                lastStill = frame;
                                if (stillRt == null) { stillRt = new RenderTexture(512, 512, 24) { antiAliasing = 4 }; }
                                Vector3 fwd = player.Forward, side = Vector3.Cross(Vector3.up, fwd).normalized;
                                Vector3 focus = frame == 3 ? player.transform.position + Vector3.up * player.height * 0.62f : hand.position;
                                Vector3 from = frame == 3 ? focus - fwd * 1.9f - side * 0.8f + Vector3.up * 0.3f : focus + (cam.transform.position - focus).normalized * 1.5f;
                                closeCam.transform.position = from; closeCam.transform.LookAt(focus); closeCam.fieldOfView = 42f;
                                closeCam.targetTexture = stillRt; closeCam.Render(); closeCam.targetTexture = null;
                                var st = Grab(stillRt, 512, 512);
                                File.WriteAllBytes(Path.Combine(folder, $"sword_{tag}_{stills++}_{(frame == 3 ? "back" : player.Current != null ? player.Current.clip : "idle")}.jpg"), st.EncodeToJPG(90));
                                Destroy(st);
                            }
                        }
                        if (quietSince > 0f && GorillaClock.time - quietSince > 1.2f) break;
                        if (rival.IsKO && frame > 60 && GorillaClock.time - pressedAt > 4f) break;
                    }
                    float dealt = hp0 - (rival != null ? rival.Health : hp0);
                    bool stuck = frame >= limit * 30 - 1;
                    log.AppendLine($"\n== {tag}: {(player != null ? player.displayName : id)} vs Jacke Nelson ==");
                    log.AppendLine($"   special={(player != null ? SigNameOf(player, s) : "-")} clips={sigName} started={started} damage={dealt:0.0} seconds={frame / 30f:0.0} {(stuck ? "NEVER FINISHED (freeze?)" : "finished")} furthest from centre={maxX:0.0}");
                    if (id == "chromesea") log.AppendLine($"   hover: feet between {minHover:0.00} and {maxHover:0.00} m above the floor while upright");
                    if (worstSink < 0f) log.AppendLine($"   lowest point below the floor: {worstSink:0.00} m");
                    log.Append(notes);
                    for (int e = errs0; e < errors.Count; e++) log.AppendLine("   ERROR " + errors[e].Split('\n')[0]);
                    WriteStrip(frames, W, H, 8, Path.Combine(folder, $"strip_{tag}.jpg"));
                    if (closeFrames.Count > 0) WriteStrip(closeFrames, 320, 320, 8, Path.Combine(folder, $"hand_{tag}.jpg"));
                    // Every frame too, for a clip.
                    string clipDir = Path.Combine(folder, "frames", tag);
                    Directory.CreateDirectory(clipDir);
                    for (int i = 0; i < frames.Count; i++) File.WriteAllBytes(Path.Combine(clipDir, $"f{i:000}.jpg"), frames[i].EncodeToJPG(85));
                    foreach (var f in frames) Destroy(f);
                    foreach (var f in closeFrames) Destroy(f);
                    File.WriteAllText(Path.Combine(folder, "specials.txt"), log.ToString());
                }
            }
            testDriver = null;
            Application.logMessageReceived -= grab;
            log.AppendLine($"\n== {errors.Count} errors in all ==");
            foreach (var e in errors.Distinct().Take(30)) log.AppendLine(e);
            File.WriteAllText(Path.Combine(folder, "specials.txt"), log.ToString());
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            Debug.Log("SPECIALS done\n" + log);
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }

        private static string SigNameOf(GorillaFighter f, int s) => s == 3 ? "Hammer" : (s == 0 ? f.signature : s == 1 ? f.ultimate : f.superMove).ToString();

        /// The lowest point of the fighter's body (skinned mesh bounds), above the floor.
        private static float Lowest(GorillaFighter f)
        {
            float low = 99f;
            foreach (var r in f.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (r.enabled && r.gameObject.activeInHierarchy) low = Mathf.Min(low, r.bounds.min.y);
            return low == 99f ? 0f : low;
        }

        /// The lower foot's height (the foot bone, minus the ankle-to-sole height the bind pose had).
        private static float FeetOf(GorillaFighter f)
        {
            var l = f.Bone("LeftToeBase") ?? f.Bone("LeftFoot");
            var r = f.Bone("RightToeBase") ?? f.Bone("RightFoot");
            if (l == null || r == null) return 0f;
            return Mathf.Min(l.position.y, r.position.y) - 0.04f * f.scale;
        }

        private static Texture2D Grab(RenderTexture rt, int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            RenderTexture.active = prev;
            return t;
        }

        private static void Save(RenderTexture rt, Texture2D tex, string path)
        {
            var prev = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToJPG(88));
        }

        /// A contact sheet: up to 32 evenly spread frames, `cols` across, at half size.
        private static void WriteStrip(List<Texture2D> frames, int w, int h, int cols, string path)
        {
            if (frames.Count == 0) return;
            int n = Mathf.Min(32, frames.Count);
            int cw = w / 2, ch = h / 2, rows = (n + cols - 1) / cols;
            var sheet = new Texture2D(cw * cols, ch * rows, TextureFormat.RGB24, false);
            var black = new Color32[sheet.width * sheet.height];
            sheet.SetPixels32(black);
            for (int i = 0; i < n; i++)
            {
                var src = frames[Mathf.RoundToInt(i * (frames.Count - 1) / (float)Mathf.Max(1, n - 1))];
                int ox = (i % cols) * cw, oy = (rows - 1 - i / cols) * ch;
                for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                    sheet.SetPixel(ox + x, oy + y, src.GetPixel(x * 2, y * 2));
            }
            sheet.Apply();
            File.WriteAllBytes(path, sheet.EncodeToJPG(85));
            Object.Destroy(sheet);
        }
    }
}
#endif
