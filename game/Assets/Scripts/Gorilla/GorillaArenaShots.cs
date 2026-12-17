#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: pictures of the home screen and every arena with a computer-vs-computer fight in it,
    /// wide and tall, for checking the painted backdrops (Bubba > Stage Screenshots, or StageShots.FromCommandLine).
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeTakeStageShots()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_STAGE_SHOTS");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            Debug.Log("STAGE shots: arena " + (arena != null));
            if (arena != null) arena.StartCoroutine(arena.StageShots(folder));
        }

        private IEnumerator StageShots(string folder)
        {
            Directory.CreateDirectory(folder);
            QualitySettings.antiAliasing = 4;
            var sizes = new[] { (1920, 1080, "wide"), (1200, 1500, "tall") };
            foreach (var (w, h, tag) in sizes) yield return Snap(folder, $"00_home_{tag}.jpg", w, h, 3f);
            LeaveHomeScene();
            onHome = false;
            cpuVsCpu = true;
            for (int k = 0; k < GorillaStage.Names.Length; k++) if (GorillaStage.Ready((ArenaKind)k))
            {
                arenaPick = (ArenaKind)k;
                playerPick = k % roster.Length;
                rivalPick = (k + 1) % roster.Length;
                StartFight();
                foreach (var (w, h, tag) in sizes)
                    yield return Snap(folder, $"{k + 1:00}_{GorillaStage.Names[k].ToLower().Replace(' ', '_')}_{tag}.jpg", w, h, tag == "wide" ? 3.5f : 1.5f);
            }
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }

        /// Gives the game a moment on a screen of this shape, then saves what the camera sees.
        private IEnumerator Snap(string folder, string name, int w, int h, float wait)
        {
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            float until = Time.realtimeSinceStartup + wait;
            while (Time.realtimeSinceStartup < until) yield return null;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(folder, name), tex.EncodeToJPG(90));
            Destroy(tex);
            cam.targetTexture = null;
            rt.Release();
            Debug.Log("STAGE shot " + name);
        }
    }
}
#endif
