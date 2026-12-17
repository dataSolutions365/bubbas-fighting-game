#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Collections;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: a feel check (StageShots.FeelFromCommandLine).
    ///   1. Frame time of a computer-vs-computer fight in every arena, rendered at 1280x720.
    ///   2. A recorded fight (frames + the game's own sound) with the Phantom Warrior, logging how far
    ///      each fighter's body hangs above the floor when it should be standing or lying on it.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeFeel()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_FEEL");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.Feel(folder));
        }

        private IEnumerator Feel(string folder)
        {
            Directory.CreateDirectory(folder);
            var log = new StringBuilder();
            LeaveHomeScene();
            onHome = false;
            cpuVsCpu = true;
            AudioListener.volume = 0f; // silent on the speakers; a recording turns it back up while it captures
            bool profile = System.Environment.GetEnvironmentVariable("BUBBA_FEEL_PROFILE") != "0";
            bool record = System.Environment.GetEnvironmentVariable("BUBBA_FEEL_RECORD") != "0";

            if (profile)
            {
                var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 2 };
                log.AppendLine("arena                 mean ms  p95 ms  worst ms  particles  lights(shadow)  renderers");
                for (int k = 0; k < GorillaStage.Names.Length; k++) if (GorillaStage.Ready((ArenaKind)k))
                {
                    arenaPick = (ArenaKind)k;
                    playerPick = k % roster.Length;
                    rivalPick = (k + 1) % roster.Length;
                    StartFight();
                    cam.targetTexture = rt;
                    for (int i = 0; i < 40; i++) yield return null; // warm up
                    string[] markers = { "PlayerLoop", "Update.ScriptRunBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate", "PreUpdate.ScriptRunBehaviourFixedUpdate", "FixedUpdate.PhysicsFixedUpdate", "PreLateUpdate.DirectorUpdateAnimationBegin", "PreLateUpdate.DirectorUpdateAnimationEnd", "PostLateUpdate.UpdateAllSkinnedMeshes", "PostLateUpdate.UpdateAllRenderers", "ParticleSystem.Update", "PostLateUpdate.PlayerUpdateCanvases", "GUI.Repaint", "PostLateUpdate.UpdateAudio", "GC Allocated In Frame", "Camera.Render" };
                    var recs = markers.Select(m => Unity.Profiling.ProfilerRecorder.StartNew(m.StartsWith("GC") ? Unity.Profiling.ProfilerCategory.Memory : Unity.Profiling.ProfilerCategory.Internal, m, 200)).ToArray();
                    var dts = new List<float>();
                    var watch = new System.Diagnostics.Stopwatch();
                    for (int i = 0; i < 180; i++)
                    {
                        watch.Restart();
                        yield return null;
                        dts.Add((float)watch.Elapsed.TotalMilliseconds);
                    }
                    dts.Sort();
                    var parts2 = new StringBuilder();
                    for (int m = 0; m < markers.Length; m++)
                    {
                        var r = recs[m]; double sum = 0; int cnt = r.Count;
                        for (int s = 0; s < cnt; s++) sum += r.GetSample(s).Value;
                        if (cnt > 0) parts2.Append($"   {markers[m]} {(markers[m] == "GC Allocated In Frame" ? sum / cnt / 1024.0 : sum / cnt / 1e6):0.00}{(markers[m] == "GC Allocated In Frame" ? "KB" : "ms")}");
                        r.Dispose();
                    }
                    int parts = FindObjectsByType<ParticleSystem>().Sum(p => p.particleCount);
                    var lights = FindObjectsByType<Light>().Where(l => l.isActiveAndEnabled).ToArray();
                    int rends = FindObjectsByType<Renderer>().Count(r => r.enabled && r.gameObject.activeInHierarchy);
                    log.AppendLine($"{GorillaStage.Names[k],-20} {dts.Average(),8:0.0} {dts[(int)(dts.Count * 0.95f)],7:0.0} {dts[dts.Count - 1],9:0.0} {parts,10} {lights.Length,7}({lights.Count(l => l.shadows != LightShadows.None)}) {rends,12}");
                    log.AppendLine(parts2.ToString());
                    cam.targetTexture = null;
                }
                rt.Release();
                File.WriteAllText(Path.Combine(folder, "profile.txt"), log.ToString());
                Debug.Log("FEEL profile\n" + log);
            }

            if (System.Environment.GetEnvironmentVariable("BUBBA_FEEL_CAMCHECK") == "1")
            {
                // Camera check: computer-vs-computer fights for every pairing, logging each stretch of
                // time a fighter is out of the camera's view, with what both were doing.
                int fps = int.Parse(System.Environment.GetEnvironmentVariable("BUBBA_FEEL_FPS") ?? "30"); // low = a slow phone or a background tab
                Time.captureFramerate = fps;
                float secs = float.Parse(System.Environment.GetEnvironmentVariable("BUBBA_FEEL_SECONDS") ?? "45");
                string arenas = System.Environment.GetEnvironmentVariable("BUBBA_FEEL_ARENAS") ?? "0";
                var cam2 = new StringBuilder("arena  player vs rival  |  out-of-view stretches (t0-t1 who state...)\n");
                int total = 0, shots = 0, highShots = 0, jawShots = 0;
                RenderTexture jawRt = null; Texture2D jawTex = null;
                string only = System.Environment.GetEnvironmentVariable("BUBBA_FEEL_PAIRS"); // e.g. "0-1,2-0"
                var shotRt = new RenderTexture(960, 540, 24);
                var shotTex = new Texture2D(960, 540, TextureFormat.RGB24, false);
                var probe = gameObject.AddComponent<CamProbe>();
                foreach (var ak in arenas.Split(','))
                for (int pp = 0; pp < roster.Length; pp++)
                for (int rr = 0; rr < roster.Length; rr++)
                {
                    if (pp == rr) continue;
                    if (!string.IsNullOrEmpty(only) && !only.Split(',').Contains($"{pp}-{rr}")) continue;
                    arenaPick = (ArenaKind)int.Parse(ak); playerPick = pp; rivalPick = rr;
                    StartFight();
                    var outSince = new Dictionary<GorillaFighter, float>();
                    var why = new Dictionary<GorillaFighter, string>();
                    cam2.AppendLine($"{GorillaStage.Names[(int)arenaPick]}  {player.fighterId} vs {rival.fighterId}  flat={flat}  fps={fps}");
                    var snapAt = new List<int>();
                    bool highFrames = System.Environment.GetEnvironmentVariable("BUBBA_FEEL_HIGHFRAMES") == "1";
                    bool jawFrames = System.Environment.GetEnvironmentVariable("BUBBA_FEEL_JAWFRAMES") == "1";
                    int highTail = 0;
                    // BUBBA_FEEL_SNAPTIMES="7,9.5": pictures at these seconds whatever happens (for before/after).
                    foreach (var st in (System.Environment.GetEnvironmentVariable("BUBBA_FEEL_SNAPTIMES") ?? "").Split(','))
                        if (float.TryParse(st, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sec)) snapAt.Add(Mathf.RoundToInt(sec * fps));
                    int i = 0;
                    // The check runs after every camera step of the frame (the super's shot is placed in LateUpdate).
                    probe.run = () =>
                    {
                        float t = i / (float)fps;
                        // BUBBA_FEEL_HIGHFRAMES=1: film every frame while someone is up high (frames for a clip).
                        if (highFrames && highShots < 900 && (TopOf(player) > 3.8f || TopOf(rival) > 3.8f || highTail > 0))
                        {
                            highTail = TopOf(player) > 3.8f || TopOf(rival) > 3.8f ? 20 : highTail - 1;
                            var prevT = cam.targetTexture; cam.targetTexture = shotRt; cam.Render(); cam.targetTexture = prevT;
                            var prevA = RenderTexture.active; RenderTexture.active = shotRt;
                            shotTex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); shotTex.Apply(); RenderTexture.active = prevA;
                            Directory.CreateDirectory(Path.Combine(folder, "high"));
                            File.WriteAllBytes(Path.Combine(folder, "high", $"f{highShots++:00000}.jpg"), shotTex.EncodeToJPG(88));
                        }
                        // BUBBA_FEEL_JAWFRAMES=1: film the gorilla's open mouth (every other frame while it is open),
                        // at 1920x1080, and log where his jaw is on screen for close-up crops.
                        if (jawFrames && jawShots < 300 && i % 2 == 0)
                            foreach (var f in new[] { player, rival })
                            {
                                var jw = f != null ? f.GetComponent<GorillaJaw>() : null;
                                if (jw == null || jw.Open < 0.3f || jw.JawBone == null) continue;
                                if (jawRt == null) { jawRt = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 }; jawTex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); }
                                var prevT = cam.targetTexture; cam.targetTexture = jawRt; cam.Render(); cam.targetTexture = prevT;
                                var prevA = RenderTexture.active; RenderTexture.active = jawRt;
                                jawTex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); jawTex.Apply(); RenderTexture.active = prevA;
                                Directory.CreateDirectory(Path.Combine(folder, "jaw"));
                                Vector3 sp = cam.WorldToViewportPoint(jw.JawBone.position);
                                File.WriteAllBytes(Path.Combine(folder, "jaw", $"j{jawShots:00000}.jpg"), jawTex.EncodeToJPG(90));
                                cam2.AppendLine($"   jaw j{jawShots:00000} t={t:0.00} open={jw.Open:0.00} clip={f.anim.CurrentClip} screen=({sp.x:0.000},{sp.y:0.000}) dist={sp.z:0.0}");
                                jawShots++;
                                break;
                            }
                        if (snapAt.Contains(i) && shots < 40)
                        {
                            var prevT = cam.targetTexture; cam.targetTexture = shotRt; cam.Render(); cam.targetTexture = prevT;
                            var prevA = RenderTexture.active; RenderTexture.active = shotRt;
                            shotTex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); shotTex.Apply(); RenderTexture.active = prevA;
                            File.WriteAllBytes(Path.Combine(folder, $"cam_{shots:00}_{player.fighterId}_{rival.fighterId}_{t:00.0}.jpg"), shotTex.EncodeToJPG(85));
                            cam2.AppendLine($"   snapshot cam_{shots:00} at {t:0.0}  cam=({cam.transform.position.x:0.0},{cam.transform.position.y:0.0},{cam.transform.position.z:0.0}) fwd=({cam.transform.forward.x:0.00},{cam.transform.forward.y:0.00},{cam.transform.forward.z:0.00}) p=({player.transform.position.x:0.0},{player.transform.position.y:0.0}) r=({rival.transform.position.x:0.0},{rival.transform.position.y:0.0}) superBlend={superBlend:0.00}");
                            shots++;
                        }
                        var planes = GeometryUtility.CalculateFrustumPlanes(cam);
                        bool camBad = float.IsNaN(cam.transform.position.x) || float.IsNaN(cam.transform.rotation.x);
                        foreach (var f in new[] { player, rival })
                        {
                            if (f == null) continue;
                            var rends = f.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer) && !(r is TrailRenderer)).ToArray();
                            bool seen = false;
                            foreach (var r in rends) if (GeometryUtility.TestPlanesAABB(planes, r.bounds)) { seen = true; break; }
                            if (camBad || f.OnGlobe || (f.opponent != null && f.opponent.OnGlobe)) seen = !camBad; // the trip round the planet is filmed on purpose
                            var o = f == player ? rival : player;
                            string state = $"pos=({f.transform.position.x:0.0},{f.transform.position.y:0.0}) rends={rends.Length} clip={(f.Current != null ? f.Current.clip : "-")} super={f.InSuper}/{o.InSuper} blend={superBlend:0.00} travel={f.IsTravelling} down={f.IsDown} cam=({cam.transform.position.x:0.0},{cam.transform.position.y:0.0},{cam.transform.position.z:0.0}) fwd=({cam.transform.forward.x:0.00},{cam.transform.forward.y:0.00},{cam.transform.forward.z:0.00}){(camBad ? " NaN" : "")} other=({o.transform.position.x:0.0},{o.transform.position.y:0.0})/{(o.Current != null ? o.Current.clip : "-")}";
                            if (!seen && !outSince.ContainsKey(f))
                            {
                                var detail = new StringBuilder();
                                foreach (var r in f.GetComponentsInChildren<Renderer>(true))
                                {
                                    if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
                                    var smr = r as SkinnedMeshRenderer;
                                    detail.Append($"\n        {r.name} en={r.enabled} act={r.gameObject.activeInHierarchy} layer={r.gameObject.layer} inMask={((cam.cullingMask >> r.gameObject.layer) & 1)} shadows={r.shadowCastingMode} visible={r.isVisible} bounds=({r.bounds.center.x:0.0},{r.bounds.center.y:0.0},{r.bounds.center.z:0.0}) size=({r.bounds.size.x:0.0},{r.bounds.size.y:0.0},{r.bounds.size.z:0.0}) mat={(r.sharedMaterial != null ? r.sharedMaterial.shader.name : "-")} alpha={(r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Color") ? r.sharedMaterial.color.a : -1f):0.00} offscreen={(smr != null && smr.updateWhenOffscreen)} root={(smr != null && smr.rootBone != null ? smr.rootBone.name + "@" + smr.rootBone.position.y.ToString("0.0") : "-")} scale={r.transform.lossyScale.x:0.00}");
                                }
                                if (f.pose != null)
                                {
                                    var hb = f.Bone("Hips");
                                    detail.Append($"\n        chain: root=({f.transform.position.x:0.0},{f.transform.position.y:0.0}) model=({f.pose.model.position.x:0.0},{f.pose.model.position.y:0.0},{f.pose.model.position.z:0.0}) push=({f.pose.push.x:0.0},{f.pose.push.z:0.0}) hips={(hb != null ? hb.position.ToString("0.0") : "-")} hipsLocal={(hb != null ? hb.localPosition.ToString("0.00") : "-")}");
                                    for (var tr = f.pose.model.parent; tr != null && tr != f.transform.parent; tr = tr.parent) detail.Append($" | {tr.name}@{tr.position.x:0.0},{tr.position.y:0.0} s{tr.localScale.x:0.00}");
                                    var wt = f.GetComponent<GorillaWeight>();
                                }
                                outSince[f] = t; why[f] = state + detail; snapAt.Add(i + Mathf.Max(1, fps / 5)); snapAt.Add(i + Mathf.Max(2, fps * 4 / 5));
                            }
                            if (seen && outSince.TryGetValue(f, out float t0))
                            {
                                if (t - t0 >= 0.5f) { cam2.AppendLine($"   {t0,5:0.0}-{t,5:0.0}  {f.fighterId,-8} start: {why[f]}"); total++; }
                                outSince.Remove(f);
                            }
                        }
                    };
                    for (i = 0; i < secs * fps; i++)
                    {
                        yield return null;
                        if (player.IsKO || rival.IsKO) break;
                    }
                    foreach (var kv in outSince) { cam2.AppendLine($"   {kv.Value,5:0.0}-end   {kv.Key.fighterId,-8} start: {why[kv.Key]}"); total++; }
                }
                probe.run = null; Destroy(probe);
                Time.captureFramerate = 0;
                File.WriteAllText(Path.Combine(folder, "camcheck.txt"), cam2.ToString());
                Debug.Log($"FEEL camcheck {total} out-of-view stretches");
            }

            if (record)
            {
                // The warrior against the gorilla in the alley, then against the dino on the shrine.
                Time.captureFramerate = 30;
                var rt = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 };
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                var audio = new List<float>();
                AudioListener.volume = 1f; // captured into the recording, not sent to the speakers
                AudioRenderer.Start();
                int frame = 0;
                var floatLog = new StringBuilder("time  fighter  floating(m)  state\n");
                GorillaImpact.VoiceLog = new StringBuilder("game time  fighter  kind  take\n");
                GorillaImpact.HitLog = new StringBuilder("game time  hit  clips played\n");
                var fights = new[] { (ArenaKind)1, (ArenaKind)7 };
                // Phantom Warrior vs Jacke Nelson, then Speed Zinc vs Intaragias: all four get hit.
                var heroes = new[] { 3, 1 };
                var foes = new[] { 0, 2 };
                float seconds = float.Parse(System.Environment.GetEnvironmentVariable("BUBBA_FEEL_SECONDS") ?? "20");
                for (int round = 0; round < fights.Length; round++)
                {
                    arenaPick = fights[round];
                    playerPick = heroes[round];
                    rivalPick = foes[round];
                    StartFight();
                    cam.targetTexture = rt;
                    for (int i = 0; i < seconds * 30; i++)
                    {
                        yield return null;
                        cam.Render();
                        var prev = RenderTexture.active;
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                        tex.Apply();
                        RenderTexture.active = prev;
                        File.WriteAllBytes(Path.Combine(folder, $"f{frame:00000}.jpg"), tex.EncodeToJPG(88));
                        int n = AudioRenderer.GetSampleCountForCaptureFrame();
                        int ch = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
                        using (var buf = new NativeArray<float>(n * ch, Allocator.Temp))
                        {
                            AudioRenderer.Render(buf);
                            for (int s = 0; s < n; s++) { float v = 0f; for (int c = 0; c < ch; c++) v += buf[s * ch + c]; audio.Add(v / ch); }
                        }
                        foreach (var f in new[] { player, rival })
                        {
                            if (f == null || f.pose == null) continue;
                            if (f.pose.Floating > 0.05f)
                                floatLog.AppendLine($"{frame / 30f,5:0.00}  {f.fighterId,-8} {f.pose.Floating,6:0.00}  free={f.pose.free} ko={f.IsKO} clip={(f.Current != null ? f.Current.clip : "-")}");
                        }
                        frame++;
                        if (player.IsKO || rival.IsKO) { if (i > seconds * 30 - 90) break; }
                    }
                    cam.targetTexture = null;
                }
                AudioRenderer.Stop();
                Time.captureFramerate = 0;
                WriteWav(Path.Combine(folder, "intro.wav"), audio, AudioSettings.outputSampleRate);
                File.WriteAllText(Path.Combine(folder, "floating.txt"), floatLog.ToString());
                File.WriteAllText(Path.Combine(folder, "voices.txt"), GorillaImpact.VoiceLog.ToString());
                GorillaImpact.VoiceLog = null;
                File.WriteAllText(Path.Combine(folder, "hits.txt"), GorillaImpact.HitLog.ToString());
                GorillaImpact.HitLog = null;
                float peak = audio.Count > 0 ? audio.Max(Mathf.Abs) : 0f;
                Debug.Log($"FEEL recorded {frame} frames, audio {audio.Count} samples at {AudioSettings.outputSampleRate}, peak {peak:0.000}");
            }

            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }

        private static void WriteWav(string path, List<float> data, int rate)
        {
            float peak = Mathf.Max(0.001f, data.Count > 0 ? data.Max(Mathf.Abs) : 1f);
            float gain = peak > 0.95f ? 0.95f / peak : 1f;
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int n = data.Count;
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
                foreach (var v in data) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * gain * 32767f), -32767, 32767));
            }
        }
    }

    /// Runs a check after every other LateUpdate of the frame (the feel check's camera pass).
    [DefaultExecutionOrder(32000)]
    public class CamProbe : MonoBehaviour
    {
        public System.Action run;
        private void LateUpdate() => run?.Invoke();
    }
}
#endif
