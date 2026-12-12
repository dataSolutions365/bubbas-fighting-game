#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: films every kind of grab up close, for checking that hands and jaws really land
    /// (GrabShots.FromCommandLine). Each grab is filmed from the side and from a three-quarter angle,
    /// 60 frames a second of game time, as numbered JPGs in one folder per grab.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeGrabShots()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_GRAB_SHOTS");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.GrabShots(folder));
        }

        // roster: 0 Jacke Nelson (gorilla), 1 Speed Zinc (hedgehog), 2 Intaragias (dino), 3 Phantom Warrior
        private static readonly (string name, int who, int foe, string then)[] GrabScenes =
        {
            ("1_gorilla_slams_warrior", 0, 3, "grab"),
            ("2_warrior_takes_down_gorilla", 3, 0, "fling"),
            ("3_gorilla_takedown", 0, 1, "swing"),
            ("4_gorilla_choke_slam", 0, 3, "heavy"),
            ("5_dino_jaw_clamp_gorilla", 2, 0, ""),
            ("6_dino_jaw_clamp_hedgehog", 2, 1, ""),
            ("7_hedgehog_takes_down_dino", 1, 2, "grab"),
            ("8_hedgehog_climbs_gorilla", 1, 0, "heavy"),
            ("9_warrior_climbs_dino", 3, 2, "heavy"),
            ("10_warrior_climbs_gorilla", 3, 0, "heavy"),
            ("11_gorilla_slams_hedgehog", 0, 1, "grab"),
            ("12_warrior_ground_pound", 3, 3, "swing"),
            ("13_warrior_chest_slam", 3, 3, "grab"),
        };

        private static readonly float[] StillTimes = { 0.3f, 0.6f, 0.9f, 1.2f, 1.4f, 1.6f, 1.9f, 2.2f, 2.6f, 3.0f, 3.6f };
        /// For the climbs: a still every 0.05 s, from 1.5 s to 3.5 s after the press (to catch the punches).
        private static bool DenseStill(string scene, float st) => (scene.Contains("climbs") || scene.Contains("slams")) && st >= 1.5f && st <= (scene.Contains("climbs_gorilla") ? 4.6f : 3.5f);

        private IEnumerator GrabShots(string folder)
        {
            Directory.CreateDirectory(folder);
            var log = new StringBuilder();
            LeaveHomeScene();
            onHome = false;
            cpuVsCpu = true;
            AudioListener.volume = 0f;
            const int fps = 60;
            Time.captureFramerate = fps;
            const int w = 1280, h = 720;
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var shotCam = new GameObject("Grab camera").AddComponent<Camera>();
            shotCam.enabled = false;
            string only = System.Environment.GetEnvironmentVariable("BUBBA_GRAB_ONLY"); // e.g. "1,5"

            for (int n = 0; n < GrabScenes.Length; n++)
            {
                var sc = GrabScenes[n];
                if (!string.IsNullOrEmpty(only) && System.Array.IndexOf(only.Split(','), (n + 1).ToString()) < 0) continue;
                arenaPick = ArenaKind.BoxingRing;
                playerPick = sc.who;
                rivalPick = sc.foe;
                // Both stand still while the round starts (no computer fighting before the grab).
                playerCpu.script = cpu.script = me => GorillaCommand.None;
                StartFight();
                for (int i = 0; i < fps * 2; i++) yield return null;
                // The recorded moves travel about 3 m: start them off to one side so the pair stays clear of the ropes.
                if (sc.name.Contains("ground_pound") || sc.name.Contains("chest_slam"))
                {
                    player.transform.position += Vector3.left * 1.5f;
                    rival.transform.position += Vector3.left * 1.5f;
                }
                float grabAt = -1f, heldAt = -1f, followAt = -1f, clock = 0f;
                playerCpu.script = me =>
                {
                    var cmd = GorillaCommand.None;
                    var foe = me.opponent;
                    if (foe == null) return cmd;
                    if (grabAt < 0f)
                    {
                        if (me.Distance > me.Radius + foe.Radius + 0.3f * me.scale) { cmd.worldMove = me.ToOpponent; return cmd; }
                        if (me.Current != null) return cmd; // let a step finish first
                        grabAt = clock;
                    }
                    if (clock - grabAt < 0.1f) { cmd.grab = true; return cmd; } // held a few frames, like a real press
                    if (heldAt < 0f && me.IsHolding) heldAt = clock;
                    if (heldAt >= 0f && followAt < 0f && clock - heldAt > 0.9f) followAt = clock; // a good look at the lock-up first
                    if (followAt >= 0f && clock - followAt < 0.1f && me.IsHolding)
                    {
                        if (sc.then == "grab") cmd.grab = true;
                        else if (sc.then == "fling") { cmd.grab = true; cmd.worldMove = -me.ToOpponent; }
                        else if (sc.then == "swing") cmd.swing = true;
                        else if (sc.then == "heavy") cmd.heavy = true;
                    }
                    return cmd;
                };
                cpu.script = me => GorillaCommand.None;
                string dir = Path.Combine(folder, sc.name);
                Directory.CreateDirectory(Path.Combine(dir, "side"));
                Directory.CreateDirectory(Path.Combine(dir, "angle"));
                int frame = 0;
                for (int i = 0; i < fps * 10; i++)
                {
                    clock += 1f / fps;
                    yield return null; // (WaitForEndOfFrame never comes in batch mode)
                    if (grabAt < 0f && clock > 5f) break; // never got there
                    if (grabAt >= 0f && clock - grabAt > 6.6f) break;
                    if (grabAt < 0f && i % 3 != 0) continue; // walking in: fewer pictures
                    // This runs before LateUpdate: do the fighters' late fixes now so the picture is the finished frame.
                    player.LateFix();
                    rival.LateFix();
                    Vector3 a = player.transform.position, b = rival.transform.position, mid = (a + b) * 0.5f;
                    float tall = Mathf.Max(player.height, rival.height);
                    // Side: square on to the line between them, from the arena camera's side.
                    // Angle: from behind the grabbed fighter, so the hands on their back show.
                    Vector3 line = b - a; line.y = 0f;
                    if (line.sqrMagnitude < 1e-4f) line = Vector3.right;
                    line.Normalize();
                    Vector3 side = Vector3.Cross(Vector3.up, line);
                    Vector3 camFwd = cam.transform.forward; camFwd.y = 0f;
                    if (Vector3.Dot(side, camFwd) < 0f) side = -side;
                    for (int view = 0; view < 2; view++)
                    {
                        // behind the grabbed fighter's back (where a climber hangs and the hands hold on)
                        Vector3 back = rival.body != null ? rival.body.forward : -line; back.y = 0f;
                        // (in front of them instead when a small fighter is up on a big one's chest)
                        if (sc.name.Contains("climbs_gorilla")) back = -back;
                        Vector3 look = view == 0 ? side : (side * 0.55f + back.normalized).normalized;
                        shotCam.CopyFrom(cam);
                        shotCam.fieldOfView = 35f;
                        // (higher and further back for the slams: the body goes up over the big fighter's head)
                        bool high = sc.name.Contains("slams");
                        Vector3 focus = mid + Vector3.up * tall * (high ? 0.68f : 0.5f);
                        shotCam.transform.position = focus - look * (tall * (high ? 2.5f : 2.1f) + Vector3.Distance(a, b) * 0.8f) + Vector3.up * tall * 0.12f;
                        shotCam.transform.rotation = Quaternion.LookRotation(focus - shotCam.transform.position);
                        shotCam.targetTexture = rt;
                        shotCam.Render();
                        shotCam.targetTexture = null;
                        var prev = RenderTexture.active;
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                        tex.Apply();
                        RenderTexture.active = prev;
                        File.WriteAllBytes(Path.Combine(dir, view == 0 ? "side" : "angle", $"f{frame:00000}.jpg"), tex.EncodeToJPG(88));
                        // Stills at set times after the grab press, for checking contact.
                        if (grabAt >= 0f && DenseStill(sc.name, clock - grabAt) && frame % 3 == 0)
                        {
                            Directory.CreateDirectory(Path.Combine(folder, "stills"));
                            File.WriteAllBytes(Path.Combine(folder, "stills", $"{n + 1}_{(view == 0 ? "side" : "angle")}_d{clock - grabAt:0.00}.jpg"), tex.EncodeToJPG(85));
                        }
                        if (grabAt >= 0f)
                            foreach (float st in StillTimes)
                                if (Mathf.Abs(clock - grabAt - st) < 0.5f / fps)
                                {
                                    Directory.CreateDirectory(Path.Combine(folder, "stills"));
                                    File.WriteAllBytes(Path.Combine(folder, "stills", $"{n + 1}_{(view == 0 ? "side" : "angle")}_{st:0.0}.jpg"), tex.EncodeToJPG(85));
                                }
                    }
                    if (grabAt >= 0f && frame % (sc.name.Contains("climbs_gorilla") ? 2 : 6) == 0)
                        log.AppendLine($"{sc.name} t={clock - grabAt:0.00} me={(player.Current != null ? player.Current.clip : player.anim.CurrentClip)} holding={player.IsHolding} grappling={player.IsGrappling} foe={rival.anim.CurrentClip} dist={player.Distance:0.00} hands=({player.pose.holdLeft:0.0},{player.pose.holdRight:0.0}) theirHands=({rival.pose.holdLeft:0.0},{rival.pose.holdRight:0.0}) pin={rival.pose.pin:0.0} aim={player.pose.aimWeight:0.0} {player.grabNote}");
                    frame++;
                }
                log.AppendLine($"{sc.name}: grabbed={(grabAt >= 0f)} held={(heldAt >= 0f)} frames={frame}");
                playerCpu.script = null;
                cpu.script = null;
            }
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "grabs.txt"), log.ToString());
            Debug.Log("GRAB shots done\n" + log);
            UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
