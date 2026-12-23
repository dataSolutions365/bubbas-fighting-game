#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: close-ups of Jacke Nelson's mouth (BUBBA_JAWSHOTS=<folder>, or StageShots.JawFromCommandLine).
    /// He idles (mouth shut), plays his RoarMutant roar, then lands Canopy Crash and does the victory roar.
    /// Two cameras follow his face (three-quarter and side). Saves the shut mouth, the widest moment of each
    /// roar, frame strips, and a log of how far the jaw opened.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeJawShots()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_JAWSHOTS");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.JawShots(folder));
        }

        /// Keeps a camera on the fighter's mouth, after everything else has moved the head this frame.
        [DefaultExecutionOrder(30000)]
        private class JawShotCam : MonoBehaviour
        {
            public GorillaFighter f;
            public float yaw; // degrees round from straight in front
            private Transform head;
            private Vector3 mouth, fwd, up; // in the head's space, measured standing
            private float k;

            public void Measure()
            {
                head = f.Bone("Head");
                // From the bind pose, not the fight stance (which turns the head). The imported mesh keeps Blender's
                // axes (Z up, face toward -Y); the mouth is 1.455 m up and 0.215 m in front (8_gorilla_jaw.py, JackeNelson2).
                var smr = f.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.bones.Contains(head));
                var bp = smr.sharedMesh.bindposes[System.Array.IndexOf(smr.bones, head)];
                Vector3 m0 = new Vector3(0f, -0.215f, 1.455f);
                mouth = bp.MultiplyPoint3x4(m0);
                fwd = bp.MultiplyVector(Vector3.down);
                up = bp.MultiplyVector(Vector3.forward);
                k = (head.TransformPoint(bp.MultiplyPoint3x4(m0 + Vector3.forward)) - head.TransformPoint(mouth)).magnitude;
            }

            private void LateUpdate()
            {
                if (f == null || head == null) return;
                Vector3 m = head.TransformPoint(mouth), F = head.TransformDirection(fwd).normalized, U = head.TransformDirection(up).normalized;
                Vector3 dir = Quaternion.AngleAxis(yaw, U) * F;
                transform.position = m + dir * 1.1f * k;
                transform.rotation = Quaternion.LookRotation(-dir, U);
                // His guard (fists and hammer up in front of his face) would hide the mouth: start drawing 14 cm in front of it.
                GetComponent<Camera>().nearClipPlane = 0.96f * k;
            }
        }

        private IEnumerator JawShots(string folder)
        {
            Directory.CreateDirectory(folder);
            var log = new StringBuilder();
            LeaveHomeScene();
            onHome = false;
            AudioListener.volume = 0f;
            Time.captureFramerate = 30;
            const int S = 640;
            string[] views = { "three", "side" };
            float[] yaws = { 35f, 90f };
            var rts = views.Select(v => new RenderTexture(S, S, 24) { antiAliasing = 4 }).ToArray();
            var cams = new JawShotCam[views.Length];
            for (int v = 0; v < views.Length; v++)
            {
                var go = new GameObject("Jaw close-up " + views[v]);
                var c = go.AddComponent<Camera>();
                c.fieldOfView = 24f; c.nearClipPlane = 0.02f; c.targetTexture = rts[v];
                cams[v] = go.AddComponent<JawShotCam>();
                cams[v].yaw = yaws[v];
            }
            int gorilla = System.Array.FindIndex(roster, d => d.fighterId == "gorilla");
            int other = System.Array.FindIndex(roster, d => d.fighterId == "hedgehog");
            log.AppendLine($"Jacke Nelson = roster {gorilla}, folder {roster[gorilla].folder}");

            for (int pass = 0; pass < 2; pass++)
            {
                string tag = pass == 0 ? "roarmutant" : "canopycrash";
                arenaPick = ArenaKind.BoxingRing; playerPick = gorilla; rivalPick = other;
                int phase = 0; float t0 = GorillaClock.time;
                testDriver = f =>
                {
                    var c = GorillaCommand.None;
                    if (pass == 1 && phase == 0 && GorillaClock.time - t0 > 1.5f)
                    {
                        float want = 2.2f * Mathf.Max(1f, f.scale);
                        if (f.Distance > want && GorillaClock.time - t0 < 5f) { c.worldMove = (f.opponent.transform.position - f.transform.position).normalized; return c; }
                        if (f.Busy) return c;
                        f.FillSpecial();
                        c.super = true;
                        phase = 1;
                    }
                    return c;
                };
                StartFight();
                for (int i = 0; i < 40; i++) yield return null;
                var jaw = player.GetComponent<GorillaJaw>();
                log.AppendLine($"\n== {tag}: jaw bone {(jaw != null && jaw.JawBone != null ? "found" : "MISSING (mouth can't open)")}");
                foreach (var jc in cams) { jc.f = player; jc.Measure(); }
                yield return null; yield return null;
                for (int v = 0; v < views.Length; v++) Save(rts[v], new Texture2D(S, S, TextureFormat.RGB24, false), Path.Combine(folder, $"{tag}_shut_{views[v]}.jpg"));

                if (pass == 0)
                {
                    var begin = typeof(GorillaFighter).GetMethod("Begin", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    begin.Invoke(player, new object[] { player.moves.roar, false });
                }
                var strips = views.Select(v => new List<Texture2D>()).ToArray();
                float best = -1f, prevOpen = 0f;
                int victoryFrame = -1;
                int frames = pass == 0 ? 90 : 420;
                for (int i = 0; i < frames; i++)
                {
                    yield return null;
                    if (player == null) break;
                    // The render targets hold last frame's picture, and the jaw's opening from the same LateUpdate.
                    float open = jaw != null ? jaw.Open : 0f;
                    string clip = player.anim != null ? player.anim.CurrentClip : "-";
                    if (i % 6 == 0) log.AppendLine($"   t={i / 30f:0.00} clip={clip} open={prevOpen:0.00} super={player.InSuper}");
                    bool show = pass == 0 || prevOpen > 0.05f || (i % 10 == 0 && player.InSuper);
                    if (show && i % 2 == 0 && strips[0].Count < 64)
                        for (int v = 0; v < views.Length; v++) strips[v].Add(Grab(rts[v], S, S));
                    if (prevOpen > best + 0.002f && prevOpen > 0.3f)
                    {
                        best = prevOpen;
                        for (int v = 0; v < views.Length; v++)
                        {
                            var t = Grab(rts[v], S, S);
                            File.WriteAllBytes(Path.Combine(folder, $"{tag}_open_{views[v]}.jpg"), t.EncodeToJPG(92));
                            Destroy(t);
                        }
                    }
                    // The same moments every time, jaw or not: the middle of RoarMutant, and the victory roar 0.6 s in.
                    if (clip != null && clip.EndsWith("Victory") && victoryFrame < 0) victoryFrame = i;
                    if ((pass == 0 && i == 40) || (pass == 1 && victoryFrame >= 0 && i == victoryFrame + 18))
                        for (int v = 0; v < views.Length; v++) Save(rts[v], new Texture2D(S, S, TextureFormat.RGB24, false), Path.Combine(folder, $"{tag}_roar_{views[v]}.jpg"));
                    prevOpen = open;
                    if (pass == 1 && phase == 1 && !player.InSuper && i > 60 && prevOpen < 0.01f && (best > 0f || jaw == null) && victoryFrame >= 0 && i > victoryFrame + 30) break;
                }
                log.AppendLine($"   widest open = {Mathf.Max(0f, best):0.00} (1 = {(jaw != null ? jaw.wide : 0f):0} degrees)");
                for (int v = 0; v < views.Length; v++)
                {
                    WriteStrip(strips[v], S, S, 8, Path.Combine(folder, $"{tag}_strip_{views[v]}.jpg"));
                    foreach (var t in strips[v]) Destroy(t);
                }
            }
            testDriver = null;
            File.WriteAllText(Path.Combine(folder, "jaw_log.txt"), log.ToString());
            Debug.Log("JAWSHOTS DONE " + folder);
            UnityEditor.EditorApplication.isPlaying = false;
            UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
