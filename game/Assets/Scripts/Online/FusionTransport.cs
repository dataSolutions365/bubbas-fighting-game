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
        }

        private static string appId;

        // First int of every key we send, so stray data from anything else is ignored.
        private const int KeyMagic = 0x42554241; // "BUBA"

        private enum Phase { Idle, Starting, InRoom, Done }

        private Phase phase = Phase.Idle;
        private NetworkRunner runner;
        private PlayerRef peer = PlayerRef.None;
        private bool peerAnnounced;

        // Each message carries a running number in its key, and is handed out strictly in that order.
        private int sendSeq;
        private int nextReceiveSeq;
        private readonly Dictionary<int, byte[]> early = new Dictionary<int, byte[]>();

        private readonly Queue<Action> pending = new Queue<Action>();

        public bool Connected => phase == Phase.InRoom && runner != null && runner.IsRunning;
        public bool HasPeer => Connected && peer != PlayerRef.None;

        public event Action PeerJoined;
        public event Action PeerLeft;
        public event Action<byte[]> Received;
        public event Action<string> Failed;

        public void Host(string sessionName) => Start(sessionName, true);
        public void Join(string sessionName) => Start(sessionName, false);

        private async void Start(string sessionName, bool host)
        {
            Leave();
            pending.Clear();
            peer = PlayerRef.None;
            peerAnnounced = false;
            sendSeq = 0;
            nextReceiveSeq = 0;
            early.Clear();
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
                result = await r.StartGame(new StartGameArgs
                {
                    GameMode = GameMode.Shared,
                    SessionName = sessionName,
                    PlayerCount = 2,
                    IsVisible = false,
                    IsOpen = true,
                    // A joiner must find an open room; it may never make one.
                    EnableClientSessionCreation = host,
                    CustomPhotonAppSettings = settings,
                });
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

            phase = Phase.InRoom;
            FindPeer();
        }

        public void Leave()
        {
            var r = runner;
            runner = null;
            peer = PlayerRef.None;
            peerAnnounced = false;
            early.Clear();
            if (phase != Phase.Idle) phase = Phase.Done;
            if (r) r.Shutdown(true, ShutdownReason.Ok);
        }

        public void Send(byte[] message)
        {
            if (!HasPeer || message == null) return;
            var key = ReliableKey.FromInts(KeyMagic, sendSeq++, 0, 0);
            runner.SendReliableDataToPlayer(peer, key, message);
        }

        public void Poll()
        {
            // Players already in the room aren't always reported to a newcomer as joining, so the
            // room's own list of players is the truth, checked here once a frame.
            if (Connected) FindPeer();
            while (pending.Count > 0) pending.Dequeue()();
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
            if (r != runner || from != peer) return;
            key.GetInts(out int magic, out int seq, out _, out _);
            if (magic != KeyMagic || seq < nextReceiveSeq) return;

            var copy = data.ToArray();
            early[seq] = copy;
            while (early.TryGetValue(nextReceiveSeq, out var next))
            {
                early.Remove(nextReceiveSeq);
                nextReceiveSeq++;
                pending.Enqueue(() => Received?.Invoke(next));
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
