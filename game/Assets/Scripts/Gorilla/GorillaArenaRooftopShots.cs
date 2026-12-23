#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: the Rooftop arena, painted picture (before) against the real 3D city (after)
    /// (StageShots.RooftopFromCommandLine). Saves matching stills of both, wide and at phone size,
    /// a 5 second camera sweep of each (where the parallax shows), then 5 seconds of the fight in the 3D city,
    /// and stats.txt with draw calls, triangles and build time for both.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeRooftopShots()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_ROOFTOP");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.RooftopShots(folder));
        }

        private IEnumerator RooftopShots(string folder)
        {
            Directory.CreateDirectory(folder);
            QualitySettings.antiAliasing = 4;
            LeaveHomeScene();
            onHome = false;
            cpuVsCpu = true;
            // Which arena: BUBBA_ARENA3D names one (Rooftop, Street); Rooftop if not set.
            arenaPick = System.Enum.TryParse(System.Environment.GetEnvironmentVariable("BUBBA_ARENA3D") ?? "", out ArenaKind pick) ? pick : ArenaKind.Rooftop;
            playerPick = 0;
            rivalPick = 1 % roster.Length;
            var stats = new System.Text.StringBuilder();
            float t0 = 0f;

            foreach (bool painted in new[] { true, false })
            {
                string tag = painted ? "before" : "after";
                GorillaStage.PaintedRooftop = GorillaStage.PaintedStreet = GorillaStage.PaintedHalls = GorillaStage.PaintedOutdoor = GorillaStage.PaintedWild = painted;
                Random.InitState(7);
                testDriver = f => GorillaCommand.None;
                if (stage != null) stage.kind = arenaPick == ArenaKind.BoxingRing ? ArenaKind.Cliff : ArenaKind.BoxingRing; // StartFight only rebuilds when the arena changes
                var sw = System.Diagnostics.Stopwatch.StartNew();
                StartFight();
                sw.Stop();
                yield return Snap(folder, tag + "_still_wide.jpg", 1920, 1080, 1.2f);
                yield return Snap(folder, tag + "_still_phone.jpg", 1688, 780, 0.3f);
                yield return null;
                long tris = 0; int meshes = 0;
                foreach (var mf in stage.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) { meshes++; tris += mf.sharedMesh.triangles.Length / 3; }
                stats.AppendLine($"{tag}: arena meshes {meshes}, arena triangles {tris}");
                stats.AppendLine($"{tag}: build {sw.ElapsedMilliseconds} ms, renderers {stage.GetComponentsInChildren<Renderer>().Length}");

                // The camera sweep: across the roof from left to right, rising a little, looking at the fight.
                yield return Record(folder, tag + "_sweep", 150, n =>
                {
                    float k = Mathf.SmoothStep(0f, 1f, n / 149f);
                    cam.transform.position = new Vector3(Mathf.Lerp(-10f, 10f, k), Mathf.Lerp(2.2f, 3.6f, k), -12.5f);
                    cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1.6f, 4f) - cam.transform.position);
                });
            }

            // Then the fight itself in the 3D city, the player walking left and right so the camera follows.
            GorillaStage.PaintedRooftop = GorillaStage.PaintedStreet = GorillaStage.PaintedHalls = GorillaStage.PaintedOutdoor = GorillaStage.PaintedWild = false;
            Random.InitState(7);
            testDriver = f =>
            {
                var c = GorillaCommand.None;
                float t = GorillaClock.time - t0;
                if (t < 2f) c.worldMove = Vector3.left;
                else if (t < 4.2f) c.worldMove = Vector3.right;
                return c;
            };
            if (stage != null) stage.kind = arenaPick == ArenaKind.BoxingRing ? ArenaKind.Cliff : ArenaKind.BoxingRing;
            StartFight();
            yield return new WaitForSeconds(0.5f);
            t0 = GorillaClock.time;
            yield return Record(folder, "after_fight", 150, null);

            testDriver = null;
            File.WriteAllText(Path.Combine(folder, "stats.txt"), stats.ToString());
            File.WriteAllText(Path.Combine(folder, "done.txt"), "ok");
            UnityEditor.EditorApplication.isPlaying = false;
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }

        /// Frames at 30 fps into folder/name/frame_0000.jpg; <paramref name="place"/> may put the camera somewhere first.
        private IEnumerator Record(string folder, string name, int frames, System.Action<int> place)
        {
            string dir = Path.Combine(folder, name);
            Directory.CreateDirectory(dir);
            var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            Time.captureFramerate = 30;
            for (int n = 0; n < frames; n++)
            {
                yield return null;
                if (place != null)
                {
                    place(n);
                    // The arena's own camera moved it this frame; put the painted picture and the sky back round ours.
                    foreach (var b in stage.GetComponentsInChildren<GorillaBackdrop>()) b.Place(cam);
                    var city = stage.GetComponentInChildren<GorillaCity>();
                    if (city != null) city.Follow(cam);
                }
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(dir, $"frame_{n:0000}.jpg"), tex.EncodeToJPG(88));
            }
            Time.captureFramerate = 0;
            rt.Release();
            Destroy(tex);
        }
    }
}
#endif
