#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Text;
using Bubba.Online;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Editor only: is an online fight the same every time (BUBBA_ONLINE_CHECK=<folder>, StageShots.OnlineCheckFromCommandLine)?
    ///
    /// Online play only works if the same buttons on the same ticks always give the same fight. Here this
    /// one program plays a whole online fight against a scripted second player joined through a loopback
    /// (no network): both sides' buttons are a fixed script per tick, while the waits between ticks are
    /// shuffled by BUBBA_ONLINE_STALLS. Every tick's checksum goes to ticks.txt. Two runs with the same
    /// seed and different stalls must write the same file; the first line that differs is the tick where
    /// something in the fight depended on more than the buttons.
    public partial class GorillaArena
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeOnlineCheck()
        {
            string folder = System.Environment.GetEnvironmentVariable("BUBBA_ONLINE_CHECK");
            if (string.IsNullOrEmpty(folder)) return;
            var arena = FindAnyObjectByType<GorillaArena>();
            if (arena != null) arena.StartCoroutine(arena.OnlineCheck(folder));
        }

        private static int OnlineCheckInt(string name, int fallback) =>
            int.TryParse(System.Environment.GetEnvironmentVariable(name), out int v) ? v : fallback;

        /// A scripted player: mostly walks in and attacks. Depends on nothing but the tick.
        private static NetInput OnlineCheckButtons(int seed, int tick, int toward)
        {
            var rng = new System.Random(unchecked(seed * 7919 + tick * 104729));
            var n = NetInput.None;
            int walk = rng.Next(100);
            n.move = (sbyte)(walk < 55 ? toward : walk < 68 ? -toward : 0);
            uint b = 0;
            int a = rng.Next(1000);
            if (a < 110) b |= 1u;            // swing
            else if (a < 170) b |= 2u;       // heavy
            else if (a < 230) b |= 16u;      // kick
            else if (a < 255) b |= 4096u;    // grab
            else if (a < 275) b |= 64u;      // jump / slam
            else if (a < 295) b |= 512u;     // signature
            else if (a < 310) b |= 1024u;    // ultimate
            else if (a < 325) b |= 2048u;    // super
            else if (a < 335) b |= 128u;     // lunge
            else if (a < 345) b |= 65536u;   // pick up
            else if (a < 355) n.special = (sbyte)rng.Next(2);
            if ((tick / 40 + seed) % 5 == 0) b |= 8192u; // block, in stretches
            if ((tick / 25 + seed) % 9 == 0) b |= 8u | 16384u; // duck, in stretches
            b |= 32768u; // backBlocks, as the real controls always send it
            n.buttons = b;
            return n;
        }

        private IEnumerator OnlineCheck(string folder)
        {
            Directory.CreateDirectory(folder);
            int seed = OnlineCheckInt("BUBBA_ONLINE_SEED", 7), stalls = OnlineCheckInt("BUBBA_ONLINE_STALLS", 1), maxTicks = OnlineCheckInt("BUBBA_ONLINE_TICKS", 5400);
            string[] picks = (System.Environment.GetEnvironmentVariable("BUBBA_ONLINE_PICKS") ?? "gorilla,megaton").Split(',');
            var log = new StringBuilder();
            var ticks = new StringBuilder();
            AudioListener.volume = 0f;
            onTitle = false;

            LoopbackTransport.Pair(out var mine, out var theirs);
            OnlineTransports.Factory = () => mine;
            OpenOnline();
            OnlineCreate();

            // The second player: says hello, picks, readies up, then sends its scripted buttons tick by tick.
            LockstepSession bot = null;
            string theirPick = picks.Length > 1 ? picks[1] : "megaton";
            theirs.Received += m =>
            {
                switch (OnlineProtocol.TypeOf(m))
                {
                    case MsgType.Hello:
                        theirs.Send(OnlineProtocol.WriteHello(OnlineProtocol.Version, OnlineBuild, 0));
                        theirs.Send(OnlineProtocol.WritePick(theirPick, "", "", true, 60));
                        break;
                    case MsgType.Start:
                        if (OnlineProtocol.TryReadStart(m, out var start)) bot = new LockstepSession(false, start.delayTicks, theirs.Send);
                        break;
                    case MsgType.Ping:
                        if (OnlineProtocol.TryReadPing(m, MsgType.Ping, out int id)) theirs.Send(OnlineProtocol.WritePing(MsgType.Pong, id));
                        break;
                    default:
                        bot?.Receive(m, 0);
                        break;
                }
            };
            theirs.Join("check");

            for (int i = 0; i < 600 && !(peerHello && peerReady); i++) { theirs.Poll(); yield return null; }
            if (!peerHello || !peerReady) log.AppendLine("FAIL: the second player never got ready");
            else
            {
                int me = OnlineRosterIndex(picks[0]);
                myOnlinePick = me >= 0 ? me : 0;
                myReady = true;
                arenaPick = ArenaKind.BoxingRing;
                pingMs = 60;
                onlineTestSeed = seed;
                onlineTestClockBase = 1000;
                onlineTestInput = tick => OnlineCheckButtons(seed, tick, +1);
                onlineTickLog = (tick, hash) => ticks.Append(tick).Append(' ').Append(hash.ToString("x8")).Append(' ')
                    .Append(player.Health.ToString("0.00")).Append(' ').Append(rival.Health.ToString("0.00")).Append(' ')
                    .Append(player.Current != null ? player.Current.clip : "-").Append(' ').Append(rival.Current != null ? rival.Current.clip : "-").Append('\n');
                OnlineHostStart();

                // Shuffle how long messages take each way, so the fight waits at different moments in different runs.
                var shuffle = new System.Random(stalls);
                int frames = 0, lastTick = -1, stuck = 0, doneAt = -1;
                // Until the match is won (and three seconds more, for the knockout to play out), or the tick limit.
                while (OnlineOpen && (lockstep == null || lockstep.Tick < maxTicks) && (doneAt < 0 || lastTick < doneAt + 180))
                {
                    if (doneAt < 0 && OnlineFight && matchReported) doneAt = lastTick;
                    if (stalls != 0 && frames % 7 == 0) { mine.delayPolls = shuffle.Next(4); theirs.delayPolls = shuffle.Next(4); }
                    theirs.Poll();
                    while (bot != null && bot.CanAdvance)
                    {
                        bot.Advance(out _, out _);
                        bot.QueueLocal(OnlineCheckButtons(seed + 1, bot.Tick, -1));
                    }
                    frames++;
                    int at = lockstep != null ? lockstep.Tick : -1;
                    stuck = at == lastTick ? stuck + 1 : 0;
                    lastTick = at;
                    if (stuck > 2000) { log.AppendLine($"FAIL: stuck at tick {at}"); break; }
                    yield return null;
                }
                log.AppendLine($"seed {seed}  stalls {stalls}  {picks[0]} vs {theirPick}");
                log.AppendLine($"played {lastTick + 1} ticks in {frames} frames; score {playerWins}-{rivalWins}; online still open: {OnlineOpen}; note: \"{onlineNote}\"");
            }
            File.WriteAllText(Path.Combine(folder, "ticks.txt"), ticks.ToString());
            File.WriteAllText(Path.Combine(folder, "online_check.txt"), log.ToString());
            Debug.Log("Online check:\n" + log);
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        }
    }
}
#endif
