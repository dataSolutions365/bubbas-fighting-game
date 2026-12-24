#if FUSION2
using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Photon.Realtime;
using Fusion.Sockets;
using UnityEngine;

namespace Bubba.Online
{
    /// The real relay: Photon Fusion in Shared mode, used only as a pipe for our own small messages.
    /// Fusion doesn't simulate anything here; the lockstep fight runs on both machines by itself.
    /// Everything Fusion tells us (players coming and going, data, failures) is queued and handed
    /// out from Poll(), so the game only ever hears about it at one fixed point of its frame.
    public sealed class FusionTransport : IOnlineTransport
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            // No App ID in this build: no online play, and the ONLINE button isn't drawn.
            var id = Resources.Load<TextAsset>("OnlineAppId");
            if (id == null || string.IsNullOrWhiteSpace(id.text)) return;
            appId = id.text.Trim();
            OnlineTransports.Factory = () => new FusionTransport();
            OnlineTransports.SlackMs = SlackMs;
        }

        // How late a message can be beyond half the ping: it waits up to two Fusion ticks (62 ms) for the
        // next bundle, and the relay hands it on at its own next send. Measured with two browsers through
        // the "us" region (ping about 310 ms): 70 gave 57.5 ticks a second, 90 and 110 both about 58.6.
        private const int SlackMs = 90;

        private static string appId;

        // First int of every key we send, so stray data from anything else is ignored.
        private const int KeyMagic = 0x42554241; // "BUBA"

        private enum Phase { Idle, Starting, InRoom, Done }

        private Phase phase = Phase.Idle;
        private NetworkRunner runner;
        private PlayerRef peer = PlayerRef.None;
        private bool peerAnnounced;

        // Each bundle carries a running number in its key, and is handed out strictly in that order.
        private int sendSeq;
        private int nextReceiveSeq;
        private readonly Dictionary<int, byte[]> early = new Dictionary<int, byte[]>();

        // The relay passes on about one reliable buffer per send (every 2nd Fusion tick: 16 a second at
        // 32 ticks). A fight sends one message per tick (60 a second), so one buffer each would queue up
        // and hold the fight to 16 ticks a second. Instead everything sent between two sends travels in
        // one bundle: [count: u16] then per message [length: u16][bytes].
        private const int TicksPerBundle = 2;
        private readonly List<byte[]> outbox = new List<byte[]>();
        private int outboxBytes;
        private int lastBundleTick;
        private bool bundleSent; // a bundle has gone out on this runner, at lastBundleTick

        private readonly Queue<Action> pending = new Queue<Action>();

        public bool Connected => phase == Phase.InRoom && runner != null && runner.IsRunning;
        public bool Opener { get; private set; }
        public bool HasPeer => Connected && peer != PlayerRef.None;

        public event Action PeerJoined;
        public event Action PeerLeft;
        public event Action<byte[]> Received;
        public event Action<string> Failed;

        public void Host(string sessionName) => Start(sessionName, true);
        public void Join(string sessionName) => Start(sessionName, false);
        public void Match(string pool) => Start(null, false, pool);

        /// pool: null for a room with a name (a code); otherwise any open room of that pool will do,
        /// and if there is none this player opens one and waits in it.
        private async void Start(string sessionName, bool host, string pool = null)
        {
            Leave();
            pending.Clear();
            peer = PlayerRef.None;
            peerAnnounced = false;
            sendSeq = 0;
            nextReceiveSeq = 0;
            early.Clear();
            ClearOutbox();
            bundleSent = false;
            phase = Phase.Starting;

            var go = new GameObject("Online relay");
            UnityEngine.Object.DontDestroyOnLoad(go);
            var r = go.AddComponent<NetworkRunner>();
            r.ProvideInput = false;
            var cb = new Callbacks(this);
            r.AddCallbacks(cb);
            runner = r;

            // The App ID goes into a copy of the settings, made here at runtime, so it is never saved into an asset.
            var settings = PhotonAppSettings.Global.AppSettings.GetCopy();
            settings.AppIdFusion = appId;
            // One fixed region, so both players always land on the same servers (left to itself Photon picked
            // "asia" for a laptop in the US, with slow round trips). "us" = US East.
            settings.FixedRegion = "us";

            StartGameResult result;
            try
            {
                var args = new StartGameArgs
                {
                    GameMode = GameMode.Shared,
                    SessionName = sessionName,
                    PlayerCount = 2,
                    IsVisible = false,
                    IsOpen = true,
                    // A joiner must find an open room; it may never make one.
                    EnableClientSessionCreation = host,
                    CustomPhotonAppSettings = settings,
                };
                if (pool != null)
                {
                    // Looking for anyone: rooms of this pool live in a lobby of their own, are listed there
                    // (which is what lets a stranger land in one) and have no name to ask for. Rooms with a
                    // code stay unlisted in the default lobby, so nobody looking here can end up in one.
                    args.SessionName = null;
                    args.CustomLobbyName = pool;
                    args.IsVisible = true;
                    args.EnableClientSessionCreation = true;
                    args.MatchmakingMode = global::Photon.Realtime.MatchmakingMode.FillRoom;
                }
                result = await r.StartGame(args);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Online relay: couldn't start: " + e.Message);
                if (runner == r) Fail("offline");
                return;
            }

            // Left (or started again) while we were connecting: this attempt no longer matters.
            if (runner != r) return;

            if (!result.Ok)
            {
                Fail(result.ShutdownReason == ShutdownReason.GameNotFound ? "notfound"
                   : result.ShutdownReason == ShutdownReason.GameIsFull ? "full"
                   : "offline");
                return;
            }

            // Opening a room should make us its first player. If somebody was already in it, two
            // people picked the same code: get out rather than land in a stranger's fight.
            if (host && !r.IsSharedModeMasterClient)
            {
                Fail("offline");
                return;
            }

            // The one who was here first (asked now: later the answer changes if that player leaves).
            Opener = pool != null ? r.IsSharedModeMasterClient : host;
            phase = Phase.InRoom;
            FindPeer();
        }

        public void Leave()
        {
            SendBundle(true); // a last "leave" message mustn't wait for the next send
            var r = runner;
            runner = null;
            peer = PlayerRef.None;
            peerAnnounced = false;
            early.Clear();
            ClearOutbox();
            if (phase != Phase.Idle) phase = Phase.Done;
            if (r) r.Shutdown(true, ShutdownReason.Ok);
        }

        public void Send(byte[] message)
        {
            if (!HasPeer || message == null) return;
            if (message.Length > ushort.MaxValue) { Debug.LogWarning("Online relay: message too long, not sent."); return; }
            outbox.Add(message);
            outboxBytes += 2 + message.Length;
            SendBundle(false);
        }

        public void Poll()
        {
            // Players already in the room aren't always reported to a newcomer as joining, so the
            // room's own list of players is the truth, checked here once a frame.
            if (Connected) FindPeer();
            SendBundle(false);
            while (pending.Count > 0) pending.Dequeue()();
        }

        /// Sends what's waiting as one bundle, unless one already went out in the last TicksPerBundle ticks.
        private void SendBundle(bool now)
        {
            if (outbox.Count == 0 || !HasPeer) return;
            int tick = runner.Tick.Raw;
            if (!now && bundleSent && tick >= lastBundleTick && tick - lastBundleTick < TicksPerBundle) return;
            lastBundleTick = tick;
            bundleSent = true;

            var bundle = new byte[2 + outboxBytes];
            int at = 0;
            Put(bundle, ref at, outbox.Count);
            foreach (var m in outbox)
            {
                Put(bundle, ref at, m.Length);
                Buffer.BlockCopy(m, 0, bundle, at, m.Length);
                at += m.Length;
            }
            ClearOutbox();
            var key = ReliableKey.FromInts(KeyMagic, sendSeq++, 0, 0);
            runner.SendReliableDataToPlayer(peer, key, bundle);
        }

        private void ClearOutbox()
        {
            outbox.Clear();
            outboxBytes = 0;
        }

        private static void Put(byte[] b, ref int at, int v)
        {
            b[at++] = (byte)v;
            b[at++] = (byte)(v >> 8);
        }

        /// The messages in a bundle, in the order they were sent; null if it isn't a whole bundle.
        private static List<byte[]> Unbundle(byte[] b)
        {
            if (b.Length < 2) return null;
            int count = b[0] | (b[1] << 8), at = 2;
            var list = new List<byte[]>(count);
            for (int i = 0; i < count; i++)
            {
                if (at + 2 > b.Length) return null;
                int len = b[at] | (b[at + 1] << 8);
                at += 2;
                if (at + len > b.Length) return null;
                var m = new byte[len];
                Buffer.BlockCopy(b, at, m, 0, len);
                at += len;
                list.Add(m);
            }
            return at == b.Length ? list : null;
        }

        private void FindPeer()
        {
            if (runner == null || !runner.IsRunning) return;
            var me = runner.LocalPlayer;
            var found = PlayerRef.None;
            foreach (var p in runner.ActivePlayers)
                if (p != me) { found = p; break; }

            if (found != PlayerRef.None && peer == PlayerRef.None)
            {
                peer = found;
                if (!peerAnnounced) { peerAnnounced = true; pending.Enqueue(() => PeerJoined?.Invoke()); }
                DeliverInOrder();
            }
            else if (found == PlayerRef.None && peer != PlayerRef.None)
            {
                PeerGone();
            }
        }

        private void PeerGone()
        {
            if (peer == PlayerRef.None) return;
            peer = PlayerRef.None;
            bool told = peerAnnounced;
            peerAnnounced = false;
            if (told) pending.Enqueue(() => PeerLeft?.Invoke());
        }

        /// Ends this attempt: shuts the relay down, then tells the game why from the next Poll().
        private void Fail(string why)
        {
            if (phase == Phase.Done && runner == null) return;
            Leave();
            pending.Enqueue(() => Failed?.Invoke(why));
        }

        private void OnData(NetworkRunner r, PlayerRef from, ReliableKey key, ReadOnlySpan<byte> data)
        {
            // In Shared mode the relay hands data over marked with *our own* PlayerRef, not the sender's
            // (seen with SDK 2.1.4 in the browser). The room holds two players, so data marked as ours
            // is the other player's; only a third PlayerRef would be a stranger's.
            if (r != runner || (from != peer && from != r.LocalPlayer && peer != PlayerRef.None)) return;
            key.GetInts(out int magic, out int seq, out _, out _);
            if (magic != KeyMagic || seq < nextReceiveSeq) return;

            early[seq] = data.ToArray();
            DeliverInOrder();
        }

        /// Hands out the messages that are next in line. Data can arrive before the other player shows up
        /// in the room's list; it waits here until they do, so the game hears PeerJoined first and no
        /// message is lost (one lost number would hold back every later one).
        private void DeliverInOrder()
        {
            if (peer == PlayerRef.None) return;
            while (early.TryGetValue(nextReceiveSeq, out var bundle))
            {
                early.Remove(nextReceiveSeq);
                nextReceiveSeq++;
                var messages = Unbundle(bundle);
                if (messages == null) { Debug.LogWarning("Online relay: a broken bundle was dropped."); continue; }
                foreach (var m in messages) pending.Enqueue(() => Received?.Invoke(m));
            }
        }

        private void OnPlayerLeft(NetworkRunner r, PlayerRef p)
        {
            if (r == runner && p == peer) PeerGone();
        }

        private void OnShutdown(NetworkRunner r, ShutdownReason reason)
        {
            // Only a shutdown we didn't ask for is news; StartGame's own failures are handled where it's awaited.
            if (r == runner && phase == Phase.InRoom) Fail("offline");
        }

        private void OnDisconnected(NetworkRunner r)
        {
            if (r == runner && phase == Phase.InRoom) Fail("offline");
        }

        /// Fusion's callbacks, passed back to the transport for the runner they belong to.
        private sealed class Callbacks : INetworkRunnerCallbacks
        {
            private readonly FusionTransport owner;

            public Callbacks(FusionTransport owner)
            {
                this.owner = owner;
            }

            public void OnReliableDataReceived(NetworkRunner r, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) => owner.OnData(r, player, key, data);
            public void OnPlayerLeft(NetworkRunner r, PlayerRef player) => owner.OnPlayerLeft(r, player);
            public void OnShutdown(NetworkRunner r, ShutdownReason reason) => owner.OnShutdown(r, reason);
            public void OnDisconnectedFromServer(NetworkRunner r, NetDisconnectReason reason) => owner.OnDisconnected(r);

            // Players joining are read from the room's list in Poll(); the rest isn't used.
            public void OnPlayerJoined(NetworkRunner r, PlayerRef player) { }
            public void OnReliableDataProgress(NetworkRunner r, PlayerRef player, ReliableKey key, float progress) { }
            public void OnObjectExitAOI(NetworkRunner r, NetworkObject obj, PlayerRef player) { }
            public void OnObjectEnterAOI(NetworkRunner r, NetworkObject obj, PlayerRef player) { }
            public void OnInput(NetworkRunner r, NetworkInput input) { }
            public void OnInputMissing(NetworkRunner r, PlayerRef player, NetworkInput input) { }
            public void OnConnectedToServer(NetworkRunner r) { }
            public void OnConnectRequest(NetworkRunner r, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
            public void OnConnectFailed(NetworkRunner r, NetAddress remoteAddress, NetConnectFailedReason reason) { }
            public void OnUserSimulationMessage(NetworkRunner r, SimulationMessagePtr message) { }
            public void OnSessionListUpdated(NetworkRunner r, List<SessionInfo> sessionList) { }
            public void OnCustomAuthenticationResponse(NetworkRunner r, Dictionary<string, object> data) { }
            public void OnHostMigration(NetworkRunner r, HostMigrationToken hostMigrationToken) { }
            public void OnSceneLoadDone(NetworkRunner r) { }
            public void OnSceneLoadStart(NetworkRunner r) { }
        }
    }
}
#endif
