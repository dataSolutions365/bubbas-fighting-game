using System.Linq;
using Bubba.Online;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// PLAY ONLINE: two people fight, each on their own device, in a private room found by a 4-letter code.
    ///
    /// Both devices run the whole fight themselves and only send each other their buttons
    /// (see LockstepSession). So on BOTH screens the one who opened the room is `player`, on the left,
    /// and the one who joined is `rival`, on the right: `Mine` is whichever of them this device plays.
    /// Online fights are level: no fighter-card bonuses, no shop weapons, and nothing is saved.
    ///
    /// Everything here does nothing at all unless somebody pressed PLAY ONLINE.
    public partial class GorillaArena
    {
        private enum OnlineStage { Off, Menu, Joining, Lobby, Starting, Fight }
        private OnlineStage onlineStage;
        private IOnlineTransport net;
        private LockstepSession lockstep;
        private bool onlineHost;
        /// This room came from FIND A MATCH (no code; who is "host" is settled when the other player arrives).
        private bool onlineQuick;
        private string onlineCode = "", onlineTyped = "", onlineNote = "";
        private bool onlineTyping;

        private bool OnlineOpen => onlineStage != OnlineStage.Off;
        private bool OnlineFight => onlineStage == OnlineStage.Fight;
        /// The fighter this device plays.
        private GorillaFighter Mine => OnlineFight && !onlineHost ? rival : player;
        private bool MineBeaten => OnlineFight && !onlineHost ? RivalBeaten : PlayerBeaten;

        // The room before a fight.
        private bool peerHello, peerReady, myReady;
        private int peerPick = -1, myOnlinePick, peerClock, myClockAtHello;
        private string peerSpecial0 = "", peerSpecial1 = "";
        private byte peerFps = 60;
        private float onlineFps = 60f;
        private int pingId, pingMs = -1;
        private double pingSentAt, nextPingAt;

        // The fight.
        private StartInfo onlineStart;
        private int onlineArm; // 1: the clock stops this frame, 2: the fight is built next frame
        private NetInput onlineHostInput = NetInput.None, onlineGuestInput = NetInput.None, onlineLatched = NetInput.None;
        private bool onlinePlays, onlineNextPlays, onlineQueued;
        private Random.State onlineRandom;
        private double onlineLastFrame, onlineCredit, onlineFrozenSince;
        // A device too slow to draw every frame in a tick's time draws fewer of them, so the fight keeps its speed.
        private RenderPacer onlinePacer;
        private bool onlineSkipsDrawing, onlineLighter;
        private ShadowQuality onlineShadowsWere;
        // How fast the fight really runs (1 = full speed), measured each second, for the small line on screen.
        private float onlineSpeed = 1f;
        private double onlineSpeedSince;
        private int onlineSpeedTicks;
        private bool onlineRematchMine, onlineRematchTheirs;

        // Editor check only (GorillaArenaOnlineCheck.cs): scripted buttons per tick, every tick's checksum, a fixed seed and clock.
        private System.Func<int, NetInput> onlineTestInput = null;
        private System.Action<int, uint> onlineTickLog = null;
        private int onlineTestSeed = 0, onlineTestClockBase = 0;

        private const uint HeldButtons = (1u << 3) | (1u << 13) | (1u << 14) | (1u << 15); // low, block, duck, backBlocks
        private const double GiveUpAfter = 10.0;

        private static double Now => Time.realtimeSinceStartupAsDouble;

        /// Both devices must be the very same build, or their fights go different ways.
        private static string OnlineBuild
        {
            get
            {
                string id = Application.version + "-" + (string.IsNullOrEmpty(Application.buildGUID) ? "editor" : Application.buildGUID);
                return id.Length > 30 ? id.Substring(0, 30) : id;
            }
        }

        // ---------------------------------------------------------------- the room

        /// PLAY ONLINE on the home screen.
        private void OpenOnline()
        {
            if (net == null)
            {
                net = OnlineTransports.Create();
                if (net == null) return;
                net.PeerJoined += OnlinePeerJoined;
                net.PeerLeft += () => OnlineStop("The other player left.");
                net.Received += OnlineMessage;
                net.Failed += why => OnlineStop(why == "notfound" ? "No fight with that code. Check the letters and try again."
                    : why == "full" ? "That fight already has two players."
                    : "Couldn't connect. Check the internet and try again.");
                if (GetComponent<GorillaOnlineDriver>() == null) gameObject.AddComponent<GorillaOnlineDriver>().arena = this;
            }
            LeaveHomeScene();
            onHome = false;
            shopOpen = false;
            onlineStage = OnlineStage.Menu;
            onlineNote = "";
            onlineTyping = false;
            onlineTyped = "";
            myOnlinePick = Mathf.Clamp(playerPick, 0, roster.Length - 1);
            if (!OnlineCanPick(myOnlinePick)) myOnlinePick = OnlineStepPick(myOnlinePick, 1);
        }

        /// Leaves the room and online play altogether (HOME).
        private void OnlineClose()
        {
            if (!OnlineOpen) return;
            OnlineEndFight();
            if (net != null && net.Connected) { if (net.HasPeer) net.Send(OnlineProtocol.WriteEmpty(MsgType.Leave)); net.Leave(); }
            onlineStage = OnlineStage.Off;
        }

        /// Something ended it (they left, the connection dropped): back to the first online screen with why.
        private void OnlineStop(string why)
        {
            if (!OnlineOpen) return;
            if (!string.IsNullOrEmpty(why)) Debug.Log("Online stopped: " + why);
            OnlineEndFight();
            if (net != null && net.Connected) net.Leave();
            onlineStage = OnlineStage.Menu;
            onlineTyping = false;
            onlineTyped = "";
            onlineNote = why;
        }

        /// FIND A MATCH: paired with whoever else is looking, in this same version of the game.
#if BUBBA_PRIVATE
        private static readonly bool OnlineSearchAllowed = false; // the private game: only by a code you give someone
#else
        private static readonly bool OnlineSearchAllowed = true;
#endif
        private double onlineSearchAgainAt;
        /// Both are READY: the room opener starts the fight at this moment (0: not counting).
        private double onlineGoAt;

        private void OnlineSearch()
        {
            if (!OnlineSearchAllowed) return;
            onlineHost = false;
            onlineQuick = true;
            onlineCode = "";
            OnlineEnterRoom();
            net.Match($"find-{OnlineProtocol.Version}-{OnlineBuild}");
            onlineStage = OnlineStage.Joining;
            // Two players who start looking in the same instant can each open a room and wait in it for
            // ever. So whoever is still alone after a while (a different while for each) looks again.
            onlineSearchAgainAt = Now + 5.0 + new System.Random().NextDouble() * 8.0;
        }

        private void OnlineCreate()
        {
            onlineHost = true;
            onlineQuick = false;
            onlineCode = RoomCode.New(new System.Random());
            OnlineEnterRoom();
            net.Host(RoomCode.SessionName(onlineCode, OnlineProtocol.Version, OnlineBuild));
            onlineStage = OnlineStage.Lobby;
        }

        private void OnlineJoin()
        {
            if (!RoomCode.TryClean(onlineTyped, out var code)) { onlineNote = "A code is 4 letters."; return; }
            onlineHost = false;
            onlineQuick = false;
            onlineCode = code;
            OnlineEnterRoom();
            net.Join(RoomCode.SessionName(code, OnlineProtocol.Version, OnlineBuild));
            onlineStage = OnlineStage.Joining;
        }

        private void OnlineEnterRoom()
        {
            onlineNote = "";
            peerHello = peerReady = myReady = false;
            peerPick = -1;
            pingMs = -1;
            nextPingAt = 0;
            onlineRematchMine = onlineRematchTheirs = false;
        }

        private void OnlinePeerJoined()
        {
            if (onlineQuick) onlineHost = net.Opener;
            if (onlineStage == OnlineStage.Joining) onlineStage = OnlineStage.Lobby;
            myClockAtHello = Mathf.CeilToInt(GorillaClock.time);
            net.Send(OnlineProtocol.WriteHello(OnlineProtocol.Version, OnlineBuild, myClockAtHello));
            OnlineSendPick();
        }

        private bool OnlineCanPick(int i) => i >= 0 && i < roster.Length && (Session == null || !Session.Ready || Session.Unlocked(roster[i].fighterId));

        private int OnlineStepPick(int from, int step)
        {
            for (int n = 0, i = from; n < roster.Length; n++)
            {
                i = (i + step + roster.Length) % roster.Length;
                if (OnlineCanPick(i)) return i;
            }
            return from;
        }

        /// The two specials this player has equipped for a fighter (or its first two).
        private string[] OnlineSpecialsOf(FighterDef def)
        {
            var ids = def.abilities.Take(2).ToList();
            var profile = Session != null && Session.Ready ? Session.Profile : null;
            System.Collections.Generic.List<string> picked = null;
            if (profile != null && profile.selectedFighter == def.fighterId) picked = profile.equippedAbilities;
            else loadouts.TryGetValue(def.fighterId, out picked);
            if (picked != null)
            {
                var mine = picked.Where(id => def.abilities.Contains(id)).Take(2).ToList();
                if (mine.Count > 0) ids = mine;
            }
            while (ids.Count < 2) ids.Add("");
            return ids.ToArray();
        }

        /// The frames a second this device says it manages. The fight plays 60 ticks a second only when both
        /// say 55 or more. A phone always says 30 at most: the fight is heavier to draw than this screen, and
        /// a fight at 30 that holds its speed beats one at 60 in slow motion.
        private float OnlineFpsToTell => Application.isMobilePlatform || touch.Active ? Mathf.Min(onlineFps, 30f) : onlineFps;

        private void OnlineSendPick()
        {
            if (net == null || !net.HasPeer) return;
            var def = roster[myOnlinePick];
            var sp = OnlineSpecialsOf(def);
            net.Send(OnlineProtocol.WritePick(def.fighterId, sp[0], sp[1], myReady, (byte)Mathf.Clamp(Mathf.RoundToInt(OnlineFpsToTell), 1, 255)));
        }

        private int OnlineRosterIndex(string fighterId)
        {
            for (int i = 0; i < roster.Length; i++) if (roster[i].fighterId == fighterId) return i;
            return -1;
        }

        private void OnlineMessage(byte[] m)
        {
            switch (OnlineProtocol.TypeOf(m))
            {
                case MsgType.Hello:
                    if (!OnlineProtocol.TryReadHello(m, out int protocol, out string build, out int clock)) return;
                    if (protocol != OnlineProtocol.Version || build != OnlineBuild)
                    {
                        OnlineStop("You two have different versions of the game. Both refresh the page, then try again.");
                        return;
                    }
                    peerHello = true;
                    peerClock = clock;
                    myClockAtHello = Mathf.CeilToInt(GorillaClock.time);
                    break;
                case MsgType.Pick:
                    if (!OnlineProtocol.TryReadPick(m, out string fighter, out string s0, out string s1, out bool ready, out byte fps)) return;
                    peerPick = OnlineRosterIndex(fighter);
                    peerSpecial0 = s0; peerSpecial1 = s1;
                    peerReady = ready && peerPick >= 0;
                    peerFps = fps;
                    break;
                case MsgType.Start:
                    // Only the room's opener starts fights, and only when we aren't in the middle of one.
                    if (onlineHost || !OnlineProtocol.TryReadStart(m, out var start)) return;
                    if (onlineStage == OnlineStage.Lobby || (OnlineFight && MatchDecided)) OnlineBegin(start);
                    break;
                case MsgType.Input:
                case MsgType.Hash:
                    lockstep?.Receive(m, Now);
                    break;
                case MsgType.Ping:
                    if (OnlineProtocol.TryReadPing(m, MsgType.Ping, out int id)) net.Send(OnlineProtocol.WritePing(MsgType.Pong, id));
                    break;
                case MsgType.Pong:
                    if (!OnlineProtocol.TryReadPing(m, MsgType.Pong, out int pong) || pong != pingId) return;
                    int ms = (int)((Now - pingSentAt) * 1000.0);
                    pingMs = pingMs < 0 ? ms : (pingMs * 3 + ms) / 4;
                    break;
                case MsgType.Rematch:
                    onlineRematchTheirs = true;
                    break;
                case MsgType.Leave:
                    OnlineStop("The other player left.");
                    break;
            }
        }

        /// Both pressed READY (or both asked for a rematch): the room's opener decides everything both devices
        /// must agree on, tells the other one, and starts.
        private void OnlineHostStart()
        {
            if (!onlineHost || net == null || !net.HasPeer || peerPick < 0) return;
            var mine = OnlineSpecialsOf(roster[myOnlinePick]);
            int tickMicros = Mathf.Min(OnlineFpsToTell, peerFps) >= 55f ? 16667 : 33333;
            // The shared clock starts past both devices' own clocks (theirs has moved on as ours has since they said hello).
            int mineNow = Mathf.CeilToInt(GorillaClock.time);
            int theirsNow = peerClock + Mathf.Max(0, mineNow - myClockAtHello);
            var start = new StartInfo
            {
                seed = onlineTestSeed != 0 ? onlineTestSeed : new System.Random().Next(),
                tickMicros = tickMicros,
                delayTicks = (byte)LockstepSession.DelayFor(pingMs < 0 ? 300 : pingMs, tickMicros, OnlineTransports.SlackMs),
                arena = (byte)arenaPick,
                hostFighter = roster[myOnlinePick].fighterId,
                guestFighter = roster[peerPick].fighterId,
                hostSpecial0 = mine[0], hostSpecial1 = mine[1],
                guestSpecial0 = peerSpecial0, guestSpecial1 = peerSpecial1,
                clockBase = onlineTestClockBase != 0 ? onlineTestClockBase : Mathf.Max(mineNow, theirsNow) + 5,
            };
            net.Send(OnlineProtocol.WriteStart(start));
            OnlineBegin(start);
        }

        private void OnlineBegin(StartInfo start)
        {
            if (OnlineRosterIndex(start.hostFighter) < 0 || OnlineRosterIndex(start.guestFighter) < 0 || start.arena >= GorillaStage.Names.Length
                || start.tickMicros < 8000 || start.tickMicros > 50000 || start.delayTicks < LockstepSession.MinDelay || start.delayTicks > LockstepSession.MaxDelay)
            {
                OnlineStop("You two have different versions of the game. Both refresh the page, then try again.");
                return;
            }
            if (OnlineFight) OnlineEndFight(keepClock: true);
            onlineStart = start;
            onlineStage = OnlineStage.Starting;
            onlineArm = 1;
            onlineRematchMine = onlineRematchTheirs = false;
        }

        // ---------------------------------------------------------------- every frame

        /// The very first thing each frame (GorillaOnlineDriver runs before every other script).
        public void OnlineFrameStart()
        {
            if (net == null || !OnlineOpen) return;
            // The fight's random numbers are the ones as they stood when its last tick ended. Whatever drew
            // more since then (screens drawn in OnGUI, which runs a different number of times on each
            // device, or anything on a frame where the fight stood still) mustn't change them.
            if (OnlineFight) Random.state = onlineRandom;
            net.Poll();
            if (!OnlineOpen) return;

            if (onlineStage == OnlineStage.Starting)
            {
                // Frame 1: stop the clock. Frame 2 (no time passes in it, on either device): build the fight.
                if (onlineArm == 1) { GorillaClock.BeginOnline(onlineStart.clockBase, onlineStart.tickMicros / 1000000f); onlineArm = 2; return; }
                OnlineBuildFight();
            }
            if (!OnlineFight)
            {
                OnlineLobbyTick();
                return;
            }

            onlinePlays = onlineNextPlays && lockstep.CanAdvance;
            if (onlinePlays) lockstep.Advance(out onlineHostInput, out onlineGuestInput);
            onlineQueued = false;
            GorillaClock.StepOnline(onlinePlays);
            // Nothing plays on this frame: what the random numbers are now is what the next tick starts from
            // (this is also where a newly built fight's seed is taken up).
            if (!onlinePlays) onlineRandom = Random.state;
        }

        private void OnlineLobbyTick()
        {
            if (onlineQuick && onlineStage == OnlineStage.Joining && net.Connected && !net.HasPeer && Now >= onlineSearchAgainAt)
            {
                net.Leave();
                OnlineSearch();
                return;
            }
            // How many frames a second this device manages (real time, whatever the fight clock is doing).
            double frame = Now - onlineLastFrame;
            onlineLastFrame = Now;
            if (frame > 0.0005 && frame < 1.0) onlineFps = Mathf.Lerp(onlineFps, Mathf.Min(240f, (float)(1.0 / frame)), 0.05f);
            if (net.HasPeer && Now >= nextPingAt)
            {
                nextPingAt = Now + 1.0;
                pingSentAt = Now;
                net.Send(OnlineProtocol.WritePing(MsgType.Ping, ++pingId));
            }
        }

        private void OnlineBuildFight()
        {
            var s = onlineStart;
            tagMode = false;
            ladderMode = false;
            ladderOrder = new int[0][];
            cpuVsCpu = false;
            flat = true;
            playerPick = OnlineRosterIndex(s.hostFighter);
            rivalPick = OnlineRosterIndex(s.guestFighter);
            arenaPick = (ArenaKind)s.arena;
            onlineStage = OnlineStage.Fight;
            lockstep = new LockstepSession(onlineHost, s.delayTicks, m => net.Send(m));
            lockstep.Start(Now);
            onlineHostInput = onlineGuestInput = onlineLatched = NetInput.None;
            onlineNextPlays = false;
            onlineCredit = 0.0;
            onlineLastFrame = onlineFrozenSince = onlineSpeedSince = Now;
            onlinePacer = new RenderPacer();
            onlineSpeed = 1f;
            onlineSpeedTicks = 0;
            // The arena is built afresh on both devices so both draw the same random numbers doing it,
            // then the fight gets its own seed.
            Random.InitState(s.seed);
            BuildArena();
            Random.InitState(s.seed ^ 0x5bd1e995);
            keepMatch = false;
            orbitYaw = 0f;
            Debug.Log($"Online fight starts: {s.hostFighter} vs {s.guestFighter}, {(onlineHost ? "opened the room" : "joined")}, tick {s.tickMicros} us, delay {s.delayTicks} ticks, ping {pingMs} ms");
            StartFight();
            selecting = false;
        }

        /// Runs at the top of Update. True when the usual fight code must not run this frame.
        private bool OnlineUpdate()
        {
            if (!OnlineOpen) return false;
            if (!OnlineFight)
            {
                if (portraits == null) MakePortraits();
                if (cam != null) OrbitIdleCamera();
                if (Key(KeyCode.Escape, true)) GoHome();
                return true;
            }
            if (!GorillaClock.Frozen) return false;
            // Waiting (for the other player's buttons, or for the next tick's turn): nothing in the fight moves.
            if (player != null && rival != null) touch.Tick(Mine, MatchDecided, ItemInReach(Mine));
            return true;
        }

        /// The buttons that crossed the wire, as the fight's own command.
        private static GorillaCommand OnlineCommand(NetInput n)
        {
            uint b = n.buttons;
            return new GorillaCommand
            {
                worldMove = Vector3.right * n.move,
                swing = (b & 1u) != 0, heavy = (b & 2u) != 0, hammer = (b & 4u) != 0, low = (b & 8u) != 0,
                kick = (b & 16u) != 0, flipKick = (b & 32u) != 0, slam = (b & 64u) != 0, lunge = (b & 128u) != 0,
                taunt = (b & 256u) != 0, signature = (b & 512u) != 0, ultimate = (b & 1024u) != 0, super = (b & 2048u) != 0,
                grab = (b & 4096u) != 0, block = (b & 8192u) != 0, duck = (b & 16384u) != 0, backBlocks = (b & 32768u) != 0,
                pickUp = (b & 65536u) != 0,
                special = n.special,
            };
        }

        private static NetInput OnlineInput(GorillaCommand c)
        {
            uint b = 0;
            if (c.swing) b |= 1u; if (c.heavy) b |= 2u; if (c.hammer) b |= 4u; if (c.low) b |= 8u;
            if (c.kick) b |= 16u; if (c.flipKick) b |= 32u; if (c.slam) b |= 64u; if (c.lunge) b |= 128u;
            if (c.taunt) b |= 256u; if (c.signature) b |= 512u; if (c.ultimate) b |= 1024u; if (c.super) b |= 2048u;
            if (c.grab) b |= 4096u; if (c.block) b |= 8192u; if (c.duck) b |= 16384u; if (c.backBlocks) b |= 32768u;
            if (c.pickUp) b |= 65536u;
            return new NetInput
            {
                move = (sbyte)(c.worldMove.x > 0.3f ? 1 : c.worldMove.x < -0.3f ? -1 : 0),
                buttons = b,
                special = (sbyte)Mathf.Clamp(c.special, -1, 1),
            };
        }

        /// The last thing each frame's Update round (GorillaOnlineDriver.LateUpdate): remember what this
        /// player is pressing, send it if a tick was played, and decide whether the next frame plays one.
        public void OnlineFrameEnd()
        {
            if (!OnlineFight || lockstep == null || player == null || rival == null) { OnlineDrawEveryFrame(); return; }
            if (onlinePlays) onlineRandom = Random.state;
            // A press made while waiting isn't lost: presses add up until they're sent; held buttons are as they are now.
            var now = OnlineInput(ReadKeys());
            onlineLatched.buttons = ((onlineLatched.buttons | now.buttons) & ~HeldButtons) | (now.buttons & HeldButtons);
            onlineLatched.move = now.move;
            if (now.special >= 0) onlineLatched.special = now.special;

            if (onlinePlays && !onlineQueued)
            {
                onlineQueued = true;
                uint hash = OnlineHash();
                lockstep.ReportHash(hash);
                onlineTickLog?.Invoke(lockstep.Tick, hash);
                OnlineTrace(hash);
                // A line every ten seconds or so: with both devices' logs side by side, the checksums must match.
                if (lockstep.Tick % 600 == 0) Debug.Log($"Online fight: tick {lockstep.Tick} checksum {hash:x8} score {playerWins}-{rivalWins} speed {onlineSpeed * 100f:0}% skips {onlinePacer?.Level ?? 0}{(onlineLighter ? " no shadows" : "")} drawn frame {(onlinePacer != null ? onlinePacer.DrawnSeconds * 1000.0 : 0):0} ms");
                if (onlineTestInput != null) onlineLatched = onlineTestInput(lockstep.Tick);
                lockstep.QueueLocal(onlineLatched);
                onlineLatched = NetInput.None;
            }
            if (lockstep.Desynced)
            {
                Debug.LogWarning($"Online: the two fights differed at tick {lockstep.DesyncTick}.");
                OnlineTraceDump(lockstep.DesyncTick);
                OnlineBackToRoom("The two games got out of step. Sorry! Start the fight again.");
                return;
            }

            // One tick per 1/60 s (or 1/30) of real time at most, however fast this screen refreshes. A tick is
            // due from half its time on, and then owes the rest: a frame that comes a hair early still plays, so
            // a 60 Hz screen plays every frame, while the long-run rate stays one tick per tick's time.
            double t = Now, tickSeconds = onlineStart.tickMicros / 1000000.0;
            OnlinePaceDrawing(t - onlineLastFrame, tickSeconds);
            if (onlinePlays) onlineSpeedTicks++;
            if (t - onlineSpeedSince >= 1.0)
            {
                onlineSpeed = (float)(onlineSpeedTicks * tickSeconds / (t - onlineSpeedSince));
                onlineSpeedSince = t;
                onlineSpeedTicks = 0;
            }
            onlineCredit = System.Math.Min(onlineCredit + (t - onlineLastFrame), tickSeconds * 2.0);
            onlineLastFrame = t;
            bool due = onlineCredit >= tickSeconds * 0.5 || onlineTestInput != null; // the check runs as fast as it can
            onlineNextPlays = due && lockstep.CanAdvance;
            if (onlineNextPlays) onlineCredit -= tickSeconds;
            GorillaClock.PlanNext(onlineNextPlays);

            if (lockstep.CanAdvance || onlinePlays) onlineFrozenSince = t;
            else if (t - onlineFrozenSince > GiveUpAfter) OnlineStop("Lost the connection to the other player.");
        }

        /// Is the next frame drawn? Every one, unless this device can't keep the fight at speed that way.
        /// Never skips while waiting for the other player, once the match is won, or in the automatic check.
        private void OnlinePaceDrawing(double lastFrame, double tickSeconds)
        {
            // Only frames that played a tick say how fast this device is: a frame spent waiting for the other
            // player does no fight work, and is always drawn.
            bool busy = onlinePlays && lockstep.CanAdvance && !MatchDecided && onlineTestInput == null;
            bool draw = !busy || onlinePacer == null || onlinePacer.DrawNext(lastFrame, tickSeconds);
            // A device that has to leave frames out also draws without shadows for the rest of the fight:
            // the frames it does draw come sooner. Looks only; the fight itself is the same on both devices.
            if (onlinePacer != null && onlinePacer.Level > 0 && !onlineLighter)
            {
                onlineLighter = true;
                onlineShadowsWere = QualitySettings.shadows;
                QualitySettings.shadows = ShadowQuality.Disable;
            }
            if (draw) { OnlineDrawEveryFrame(); return; }
            // "Draw every Nth frame", with an N that neither this frame's number nor the next one's divides by.
            int n = 1000, frame = Time.frameCount;
            while (frame % n == 0 || (frame + 1) % n == 0) n--;
            UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = n;
            onlineSkipsDrawing = true;
        }

        private void OnlineFullLooks()
        {
            if (!onlineLighter) return;
            onlineLighter = false;
            QualitySettings.shadows = onlineShadowsWere;
        }

        private void OnlineDrawEveryFrame()
        {
            if (!onlineSkipsDrawing) return;
            onlineSkipsDrawing = false;
            UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 1;
        }

        /// Waiting on the other player's buttons for long enough to say so.
        private bool OnlineWaiting => OnlineFight && lockstep != null && !lockstep.CanAdvance && Now - onlineFrozenSince > 0.6;

        // The last ticks in full, kept only so that a fight that got out of step can say where: both
        // devices print theirs, and the first line that differs is the tick it went wrong.
        private const int TraceTicks = 900;
        private readonly string[] onlineTrace = new string[TraceTicks];
        private readonly int[] onlineTraceTick = new int[TraceTicks];

        private void OnlineTrace(uint hash)
        {
            int tick = lockstep.Tick, slot = ((tick % TraceTicks) + TraceTicks) % TraceTicks;
            var sb = new System.Text.StringBuilder(200);
            sb.Append(tick).Append(' ').Append(hash.ToString("x8"))
              .Append(" in ").Append(onlineHostInput.Pack().ToString("x")).Append('/').Append(onlineGuestInput.Pack().ToString("x"))
              .Append(" rnd ").Append(((uint)JsonUtility.ToJson(Random.state).GetHashCode()).ToString("x8"))
              .Append(" t ").Append(Bits(GorillaClock.time));
            foreach (var f in new[] { player, rival })
            {
                var p = f.transform.position;
                sb.Append(" | ").Append(Bits(p.x)).Append(' ').Append(Bits(p.y)).Append(' ').Append(Bits(p.z))
                  .Append(" hp ").Append(Bits(f.Health)).Append(" sp ").Append(Bits(f.Special))
                  .Append(' ').Append(f.Current != null ? f.Current.clip : "-");
            }
            onlineTrace[slot] = sb.ToString();
            onlineTraceTick[slot] = tick;
        }

        private static string Bits(float f) => System.BitConverter.SingleToInt32Bits(f).ToString("x8");

        /// Prints the ticks from the last matching checksum up to the one that differed.
        private void OnlineTraceDump(int badTick)
        {
            var sb = new System.Text.StringBuilder();
            for (int tick = badTick - LockstepSession.HashEvery - 2; tick <= badTick + 2; tick++)
            {
                int slot = ((tick % TraceTicks) + TraceTicks) % TraceTicks;
                if (tick < 0 || onlineTraceTick[slot] != tick || onlineTrace[slot] == null) continue;
                sb.Append("TRACE ").Append(onlineTrace[slot]).Append('\n');
                if (sb.Length > 3000) { Debug.Log(sb.ToString()); sb.Clear(); }
            }
            if (sb.Length > 0) Debug.Log(sb.ToString());
        }

        /// A checksum of the fight: where both fighters are, their health and power, what they're doing, the score.
        private uint OnlineHash()
        {
            uint h = 2166136261u;
            void Add(uint v) { unchecked { h = (h ^ v) * 16777619u; } }
            void AddF(float f) => Add(unchecked((uint)System.BitConverter.SingleToInt32Bits(f)));
            foreach (var f in new[] { player, rival })
            {
                var p = f.transform.position;
                AddF(p.x); AddF(p.y); AddF(p.z);
                AddF(f.Health); AddF(f.Special);
                string clip = f.Current != null ? f.Current.clip : "";
                foreach (char c in clip ?? "") Add(c);
            }
            Add((uint)playerWins); Add((uint)rivalWins); Add((uint)roundNo);
            AddF(GorillaClock.time);
            return h;
        }

        // ---------------------------------------------------------------- the fight's own hooks

        /// Called from StartRound in place of the profile's specials and the match record: both fighters
        /// get the specials named in the start message, the same on both devices. True in an online fight.
        private bool OnlineRoundStart()
        {
            if (!OnlineFight) return false;
            OnlineEquip(player, roster[playerPick], onlineStart.hostSpecial0, onlineStart.hostSpecial1);
            OnlineEquip(rival, roster[rivalPick], onlineStart.guestSpecial0, onlineStart.guestSpecial1);
            return true;
        }

        private void OnlineEquip(GorillaFighter f, FighterDef def, string s0, string s1)
        {
            if (f == null) return;
            var picked = new[] { s0, s1 }.Where(id => !string.IsNullOrEmpty(id) && def.abilities.Contains(id)).Distinct()
                .Select(id => abilityLibrary.Find(id)).Where(a => a != null).ToArray();
            f.specials = picked.Length > 0 ? picked : def.abilities.Take(2).Select(id => abilityLibrary.Find(id)).ToArray();
            f.gear = "";
            f.gearBoost = 1f;
        }

        /// REMATCH after an online match: it starts once both have asked.
        private void OnlineAskRematch()
        {
            if (!OnlineFight || !MatchDecided || onlineRematchMine) return;
            onlineRematchMine = true;
            net.Send(OnlineProtocol.WriteEmpty(MsgType.Rematch));
        }

        private void OnlineRematchTick()
        {
            if (OnlineFight && onlineHost && onlineRematchMine && onlineRematchTheirs && MatchDecided) OnlineHostStart();
        }

        /// The fight is over or broken off: Unity's own clock again, and the room's screens.
        private void OnlineEndFight(bool keepClock = false)
        {
            if (onlineStage != OnlineStage.Fight && onlineStage != OnlineStage.Starting) return;
            if (!keepClock) GorillaClock.EndOnline();
            OnlineDrawEveryFrame();
            OnlineFullLooks();
            lockstep = null;
            onlineArm = 0;
            if (onlineStage == OnlineStage.Fight)
            {
                EndSlowMotion();
                ResetRounds();
                selecting = true;
                if (arenaPick != homeArena) GoToArena(homeArena);
            }
            onlineStage = OnlineStage.Lobby;
        }

        /// Both still in the room, back at its picking screen.
        private void OnlineBackToRoom(string why)
        {
            OnlineEndFight();
            myReady = peerReady = false;
            onlineRematchMine = onlineRematchTheirs = false;
            onlineNote = why;
            OnlineSendPick();
        }
    }

    /// Runs before every other script's Update and LateUpdate, so the online fight's clock and buttons
    /// are settled before anything in the fight looks at them.
    [DefaultExecutionOrder(-10000)]
    public class GorillaOnlineDriver : MonoBehaviour
    {
        public GorillaArena arena;
        private void Update() { if (arena != null) arena.OnlineFrameStart(); }
        private void LateUpdate() { if (arena != null) arena.OnlineFrameEnd(); }
    }
}
