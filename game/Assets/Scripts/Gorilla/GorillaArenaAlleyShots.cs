#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: the Street Fight arena up close, for checking its trash cans, dumpsters and painted
    /// backdrop (StageShots.AlleyFromCommandLine). Saves two stills, then a 9 second run of frames at 30 fps
    /// in which the camera pans left and right and the player picks up a trash can and throws it.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeAlleyShots()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_ALLEY");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.AlleyShots(folder));
        }

        private IEnumerator AlleyShots(string folder)
        {
            Directory.CreateDirectory(folder);
            QualitySettings.antiAliasing = 4;
            LeaveHomeScene();
            onHome = false;
            cpuVsCpu = true;
            arenaPick = ArenaKind.Street;
            playerPick = 0;
            rivalPick = 1 % roster.Length;
            Random.InitState(7);
            float t0 = 0f;
            bool thrown = false;
            testDriver = f =>
            {
                var c = GorillaCommand.None;
                float t = GorillaClock.time - t0;
                if (t < 2.2f) c.worldMove = Vector3.left;              // back off to the left: the camera follows
                else if (t < 4.6f) c.worldMove = Vector3.right;        // and over to the right
                else if (t < 5.2f) { }
                else if (f.held == null && !thrown)
                {
                    // Put a trash can at their feet and pick it up.
                    var can = stage.items.Find(i => i != null && i.heavy && i.Free);
                    if (can != null) can.transform.position = new Vector3(f.transform.position.x + 0.3f, can.restHeight, f.transform.position.z);
                    c.pickUp = Mathf.Repeat(t, 0.2f) < 0.1f;
                }
                else if (f.held != null && t > 6.2f) { c.pickUp = true; thrown = true; }
                return c;
            };
            StartFight();
            // Make sure a trash can is lying around for the shots.
            for (int i = 0; i < 6 && !stage.items.Exists(x => x != null && x.heavy); i++) stage.SendMessage("SpawnItem");
            t0 = GorillaClock.time;
            yield return Snap(folder, "alley_still_wide.jpg", 1920, 1080, 1.0f);
            zoom = 0.6f;
            yield return Snap(folder, "alley_still_close.jpg", 1920, 1080, 1.0f);
            zoom = 1f;

            // Restart and record.
            StartFight();
            for (int i = 0; i < 6 && !stage.items.Exists(x => x != null && x.heavy); i++) stage.SendMessage("SpawnItem");
            thrown = false;
            var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            Time.captureFramerate = 30;
            t0 = GorillaClock.time;
            for (int n = 0; n < 270; n++)
            {
                yield return null;
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(folder, $"frame_{n:0000}.jpg"), tex.EncodeToJPG(88));
            }
            Time.captureFramerate = 0;
            rt.Release();
            testDriver = null;
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
