#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: films the raised Boxing Ring (BUBBA_RING_SHOTS=folder). A power punch and a throw
    /// at the ropes send the rival out of the ring onto the floor; they get up and climb back in.
    /// Filmed through the game's own camera, phone shaped, 30 frames a second, as numbered JPGs.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeRingOutShots()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_RING_SHOTS");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.RingOutShots(folder));
        }

        // roster: 0 Jacke Nelson, 1 Speed Zinc, 2 Intaragias, 3 Phantom Warrior, 4 Fire King, 5 Chrome Sea, 6 Megaton
        private static readonly (string name, int who, int foe, string how, float meX, float foeX)[] RingScenes =
        {
            ("1_power_punch", 0, 4, "heavy", 3.9f, 5.8f),
            ("2_throw", 3, 1, "fling", 4.3f, 5.4f),
            ("3_throw_from_the_middle", 0, 5, "fling", 0.6f, 1.7f),
        };

        private IEnumerator RingOutShots(string folder)
        {
            Directory.CreateDirectory(folder);
            var log = new StringBuilder();
            LeaveHomeScene();
            onHome = false;
            cpuVsCpu = true;
            AudioListener.volume = 0f;
            const int fps = 30;
            Time.captureFramerate = fps;
            const int w = 1280, h = 592; // an iPhone held sideways
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            string only = System.Environment.GetEnvironmentVariable("BUBBA_RING_ONLY");

            for (int n = 0; n < RingScenes.Length; n++)
            {
                var sc = RingScenes[n];
                if (!string.IsNullOrEmpty(only) && System.Array.IndexOf(only.Split(','), (n + 1).ToString()) < 0) continue;
                flat = true;
                arenaPick = ArenaKind.BoxingRing;
                playerPick = sc.who;
                rivalPick = sc.foe;
                playerCpu.script = cpu.script = me => GorillaCommand.None;
                StartFight();
                for (int i = 0; i < fps; i++) yield return null;
                player.transform.position = new Vector3(sc.meX, 0f, 0f);
                rival.transform.position = new Vector3(sc.foeX, 0f, 0f);
                player.FaceOpponentNow();
                rival.FaceOpponentNow();
                for (int i = 0; i < fps / 2; i++) yield return null;

                float clock = 0f, pressAt = -1f;
                bool wasOut = false, freed = false;
                var attacker = sc.how == "knocked" ? rival : player;
                var victim = sc.how == "knocked" ? player : rival;
                victim.FillSpecial(); // a full power meter, so the loss on the floor shows
                System.Func<GorillaFighter, GorillaCommand> attack = me =>
                {
                    var cmd = GorillaCommand.None;
                    var foe = me.opponent;
                    if (foe == null || foe.IsOutside) return cmd;
                    if (pressAt < 0f)
                    {
                        if (me.Distance > me.Radius + foe.Radius + 0.5f * me.scale) { cmd.worldMove = me.ToOpponent; return cmd; }
                        if (me.Current != null) return cmd;
                        pressAt = clock;
                    }
                    float since = clock - pressAt;
                    if (sc.how == "fling")
                    {
                        if (since < 0.1f) cmd.grab = true;
                        else if (since > 0.6f && since < 0.7f) { cmd.grab = true; cmd.worldMove = Vector3.right * Mathf.Sign(foe.transform.position.x); }
                    }
                    else if (since < 0.1f) cmd.heavy = true;
                    return cmd;
                };
                if (attacker == player) playerCpu.script = attack; else cpu.script = attack;

                string dir = Path.Combine(folder, sc.name);
                Directory.CreateDirectory(dir);
                int frame = 0;
                for (int i = 0; i < fps * 11; i++)
                {
                    clock += 1f / fps;
                    yield return null;
                    // A power punch that didn't put them down by itself: one clean knockdown hit, the same as the game's.
                    if (pressAt >= 0f && clock - pressAt > 0.7f && clock - pressAt < 0.74f && sc.how != "fling" && !victim.IsOutside && !victim.IsDown)
                    {
                        victim.TakeHit(12f, true, 0f, attacker.transform.position);
                        log.AppendLine($"{sc.name}: extra knockdown hit at {clock:0.00}");
                    }
                    if (victim.IsOutside) wasOut = true;
                    // Once they're on the floor, the computer runs the one that went out (the attacker waits in the ring).
                    if (wasOut && !freed)
                    {
                        freed = true;
                        if (victim == rival) cpu.script = null;
                        else playerCpu.script = me => new GorillaCommand { special = -1, worldMove = Vector3.right * -Mathf.Sign(me.transform.position.x) };
                        if (attacker == player) playerCpu.script = me => GorillaCommand.None; else cpu.script = me => GorillaCommand.None;
                    }
                    player.LateFix();
                    rival.LateFix();
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(dir, $"f{frame:00000}.jpg"), tex.EncodeToJPG(90));
                    if (frame % 3 == 0)
                        log.AppendLine($"{sc.name} t={clock:0.00} victim power={victim.Special:0} x={victim.transform.position.x:0.00} y={victim.transform.position.y:0.00} out={victim.IsOutside} clip={victim.anim.CurrentClip} hp={victim.Health:0} | attacker x={attacker.transform.position.x:0.00} y={attacker.transform.position.y:0.00}");
                    frame++;
                }
                log.AppendLine($"{sc.name}: went out={wasOut} back in={!victim.IsOutside} frames={frame}");
                playerCpu.script = null;
                cpu.script = null;
            }
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "ringout.txt"), log.ToString());
            Debug.Log("RING shots done\n" + log);
            UnityEditor.EditorApplication.Exit(0);
        }

    }
}
#endif
