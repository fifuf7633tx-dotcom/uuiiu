using System;
using System.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using WormArena.Core;
using WormArena.Matchmaking;

namespace WormArena.Network
{
    /// <summary>Client side of the Netcode connection: connect, send input, receive authoritative state, auto-reconnect.</summary>
    public partial class ClientConnection : MonoBehaviour
    {
        public static ClientConnection I { get; private set; }
        public readonly ClientState S = new ClientState();
        public event Action Connected, RosterChanged, StateChanged, Snapshot, ResultReceived, ChatReceived;
        public event Action<int, int> Death;               // victim, killer
        public event Action<string> ConnectFailed, Disconnected;  // reason
        public event Action<byte> Ate;
        public event Action<int, byte> Chat;
        public bool InRoom { get; private set; } bool leaving; NetworkManager nm;
        string host, ticket, roomCode; ushort port; int retries; float pingTimer, inputTimer; float lastAngle; byte lastFlags = 255;

        public static ClientConnection Create() { var go = new GameObject("ClientConnection"); DontDestroyOnLoad(go); return go.AddComponent<ClientConnection>(); }
        void Awake() { I = this; }

        public void Connect(string host, int port, string roomCode, string ticket)
        {
            OfflineReset(); this.host = host; this.port = (ushort)port; this.roomCode = roomCode; this.ticket = ticket; retries = 0; leaving = false;
            StartClient();
        }

        void StartClient()
        {
            TearDown();
            var go = new GameObject("ClientNetworkManager"); go.transform.SetParent(transform);
            nm = go.AddComponent<NetworkManager>(); var ut = go.AddComponent<UnityTransport>();
            nm.NetworkConfig = new NetworkConfig { NetworkTransport = ut, ConnectionApproval = true, EnableSceneManagement = false, TickRate = 30 };
            ut.SetConnectionData(host, port);
            nm.NetworkConfig.ConnectionData = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(new ConnectPayload { ticket = ticket, roomCode = roomCode }));
            nm.OnClientConnectedCallback += OnConnected; nm.OnClientDisconnectCallback += OnDisc;
            S.worms.Clear(); S.food.Clear(); S.roster.Clear(); S.localAlive = false; S.myId = 0;
            if (!nm.StartClient()) { ConnectFailed?.Invoke("Could not start client"); return; }
            var cm = nm.CustomMessagingManager;
            cm.RegisterNamedMessageHandler(Msg.Welcome, (_, r) => { r.ReadValueSafe(out string j); S.welcome = JsonUtility.FromJson<Welcome>(j); S.myId = S.welcome.wormId; });
            cm.RegisterNamedMessageHandler(Msg.Roster, (_, r) => { r.ReadValueSafe(out string j); var m = JsonUtility.FromJson<RosterMsg>(j); S.roster.Clear(); foreach (var p in m.players) S.roster[p.wormId] = p; RosterChanged?.Invoke(); });
            cm.RegisterNamedMessageHandler(Msg.State, (_, r) => { r.ReadValueSafe(out string j); var m = JsonUtility.FromJson<StateMsg>(j); S.phase = (RoomPhase)m.phase; S.phaseTimeLeft = m.timeLeft; S.playerCount = m.players; StateChanged?.Invoke(); });
            cm.RegisterNamedMessageHandler(Msg.Snap, OnSnap);
            cm.RegisterNamedMessageHandler(Msg.FoodFull, (_, r) => { r.ReadValueSafe(out int n); S.food.Clear(); for (int i = 0; i < n; i++) ReadFood(r); });
            cm.RegisterNamedMessageHandler(Msg.FoodAdd, (_, r) => { r.ReadValueSafe(out int n); for (int i = 0; i < n; i++) ReadFood(r); });
            cm.RegisterNamedMessageHandler(Msg.FoodRem, (_, r) => { r.ReadValueSafe(out int n); for (int i = 0; i < n; i++) { r.ReadValueSafe(out int id); S.food.Remove(id); } });
            cm.RegisterNamedMessageHandler(Msg.Evt, OnEvt);
            cm.RegisterNamedMessageHandler(Msg.Ate, (_, r) => { r.ReadValueSafe(out byte n); for (int i = 0; i < n; i++) { r.ReadValueSafe(out byte t); Ate?.Invoke(t); } });
            cm.RegisterNamedMessageHandler(Msg.Result, (_, r) => { r.ReadValueSafe(out string j); S.lastResult = JsonUtility.FromJson<ResultMsg>(j); ResultReceived?.Invoke(); });
            cm.RegisterNamedMessageHandler(Msg.ChatOut, (_, r) => { r.ReadValueSafe(out int id); r.ReadValueSafe(out byte idx); Chat?.Invoke(id, idx); });
            cm.RegisterNamedMessageHandler(Msg.Pong, (_, r) => { r.ReadValueSafe(out long t); S.pingMs = Mathf.RoundToInt((float)((DateTime.UtcNow.Ticks - t) / 10000.0)); });
        }

        void ReadFood(Unity.Netcode.FastBufferReader r)
        {
            r.ReadValueSafe(out int id); r.ReadValueSafe(out float x); r.ReadValueSafe(out float y); r.ReadValueSafe(out byte t);
            S.food[id] = new FoodItem { id = id, pos = new Vector2(x, y), type = t, value = GameConfig.FoodValue(t) };
        }

        void OnSnap(ulong _, FastBufferReader r)
        {
            r.ReadValueSafe(out float time); r.ReadValueSafe(out byte n); S.serverTime = time;
            var seen = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < n; i++)
            {
                r.ReadValueSafe(out ushort id); r.ReadValueSafe(out float x); r.ReadValueSafe(out float y); r.ReadValueSafe(out ushort a);
                r.ReadValueSafe(out ushort m); r.ReadValueSafe(out byte flags); r.ReadValueSafe(out int score);
                if (!S.worms.TryGetValue(id, out var w)) { w = new NetWorm { id = id, pos = new Vector2(x, y), angle = a / 65535f * 360f }; S.worms[id] = w; }
                w.serverPos = new Vector2(x, y); w.serverAngle = a / 65535f * 360f; w.mass = m / 10f; w.flags = flags; w.score = score; w.lastSeen = Time.time; seen.Add(id);
            }
            var gone = new System.Collections.Generic.List<int>();
            foreach (var id in S.worms.Keys) if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone) S.worms.Remove(id);
            if (S.myId != 0) S.localAlive = seen.Contains(S.myId);
            Snapshot?.Invoke();
        }

        void OnEvt(ulong _, FastBufferReader r)
        {
            r.ReadValueSafe(out byte n);
            for (int i = 0; i < n; i++)
            {
                r.ReadValueSafe(out byte t); r.ReadValueSafe(out int worm); r.ReadValueSafe(out int other);
                if (t == (byte)SimEventType.Death)
                {
                    if (worm == S.myId) { S.localAlive = false; S.localDeathTime = Time.time; S.killerId = other; }
                    Death?.Invoke(worm, other);
                }
            }
        }

        void OnConnected(ulong id) { if (id != nm.LocalClientId) return; InRoom = true; retries = 0; Connected?.Invoke(); }

        void OnDisc(ulong id)
        {
            string reason = nm != null ? nm.DisconnectReason : "";
            bool wasIn = InRoom; InRoom = false;
            if (leaving) return;
            if (!wasIn) { ConnectFailed?.Invoke(string.IsNullOrEmpty(reason) ? "Could not reach server" : MatchmakingService.Friendly(reason)); return; }
            StartCoroutine(Reconnect());
        }

        IEnumerator Reconnect()
        {
            Disconnected?.Invoke("Connection lost - reconnecting...");
            while (!leaving && retries < 3)
            {
                retries++; yield return new WaitForSeconds(1.5f * retries);
                var t = MatchmakingService.Join(roomCode); while (!t.IsCompleted) yield return null;
                var (conn, err) = t.Result;
                if (conn == null) { if (err == "Room not found" || err == "Room is full") break; continue; }
                ticket = conn.ticket; StartClient();
                float wait = 0; while (!InRoom && wait < 8f && !leaving) { wait += Time.deltaTime; yield return null; }
                if (InRoom) yield break;
            }
            if (!leaving) { TearDown(); Disconnected?.Invoke("Disconnected from server"); }
        }

        // ---------------- sending
        FastBufferWriter W(int n) => Msg.Writer(n);
        public void SendInput(float angleDeg, bool boost)
        {
            if (Offline) { OfflineInput(angleDeg, boost); return; }
            if (!InRoom) return; byte f = (byte)(boost ? 1 : 0);
            inputTimer += Time.unscaledDeltaTime;
            if (f == lastFlags && Mathf.Abs(Mathf.DeltaAngle(angleDeg, lastAngle)) < 1.5f && inputTimer < 0.2f) return;
            if (inputTimer < 1f / 30f && f == lastFlags) return;
            inputTimer = 0; lastFlags = f; lastAngle = angleDeg;
            using var w = W(8); w.WriteValueSafe(angleDeg); w.WriteValueSafe(f);
            nm.CustomMessagingManager.SendNamedMessage(Msg.Input, NetworkManager.ServerClientId, w, NetworkDelivery.UnreliableSequenced);
        }
        void SendSimple(string name, byte b) { if (Offline) { OfflineSimple(name); return; } if (!InRoom) return; using var w = W(4); w.WriteValueSafe(b); nm.CustomMessagingManager.SendNamedMessage(name, NetworkManager.ServerClientId, w, NetworkDelivery.Reliable); }
        public void SendReady(bool r) => SendSimple(Msg.Ready, (byte)(r ? 1 : 0));
        public void SendStart() => SendSimple(Msg.Start, 0);
        public void SendRespawn() => SendSimple(Msg.Respawn, 0);
        public void SendChat(byte idx) => SendSimple(Msg.Chat, idx);

        void Update()
        {
            if (Offline) { OfflineUpdate(); return; }
            if (!InRoom || !Settings_NetDiagOrPing()) return;
            pingTimer += Time.unscaledDeltaTime;
            if (pingTimer > 2f) { pingTimer = 0; using var w = W(16); w.WriteValueSafe(DateTime.UtcNow.Ticks); nm.CustomMessagingManager.SendNamedMessage(Msg.Ping, NetworkManager.ServerClientId, w, NetworkDelivery.Unreliable); }
        }
        static bool Settings_NetDiagOrPing() => true;

        public void Leave() { leaving = true; InRoom = false; OfflineReset(); TearDown(); }
        void TearDown()
        {
            if (nm != null) { nm.OnClientConnectedCallback -= OnConnected; nm.OnClientDisconnectCallback -= OnDisc; nm.Shutdown(); Destroy(nm.gameObject); nm = null; }
            InRoom = false;
        }
        void OnDestroy() { TearDown(); }
    }
}
