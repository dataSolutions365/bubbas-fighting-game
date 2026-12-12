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
            bool profile = System.Environment.GetEnvironmentVariable("BUBBA_FEEL_PROFILE") != "0";
            bool record = System.Environment.GetEnvironmentVariable("BUBBA_FEEL_RECORD") != "0";

            if (profile)
            {
                var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 2 };
                log.AppendLine("arena                 mean ms  p95 ms  worst ms  particles  lights(shadow)  renderers");
                for (int k = 0; k < GorillaStage.Names.Length; k++)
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

            if (record)
            {
                // The warrior against the gorilla in the alley, then against the dino on the shrine.
                Time.captureFramerate = 30;
                var rt = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 };
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                var audio = new List<float>();
                AudioRenderer.Start();
                int frame = 0;
                var floatLog = new StringBuilder("time  fighter  floating(m)  state\n");
                GorillaImpact.VoiceLog = new StringBuilder("game time  fighter  kind  take\n");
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
}
#endif
