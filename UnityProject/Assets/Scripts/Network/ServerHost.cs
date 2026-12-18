using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using WormArena.Core;

namespace WormArena.Network
{
    /// <summary>Dedicated-server entry: owns the NetworkManager, rooms, message routing and the fixed tick.
    /// Uses Netcode custom named messages (no spawned NetworkObjects) so the server simulation stays fully authoritative.</summary>
    public class ServerHost : MonoBehaviour
    {
        class Approved { public string userId, name, roomCode; public int skin; public RoomInfoResp room; }
        NetworkManager nm; ServerConfig cfg;
        readonly Dictionary<string, GameRoom> rooms = new Dictionary<string, GameRoom>();
        readonly Dictionary<ulong, GameRoom> clientRoom = new Dictionary<ulong, GameRoom>();
        readonly Dictionary<ulong, Approved> approved = new Dictionary<ulong, Approved>();
        float acc;

        public void Begin()
        {
            cfg = ServerConfig.Load();
            Application.targetFrameRate = 60; QualitySettings.vSyncCount = 0;
            var go = new GameObject("ServerNetworkManager"); DontDestroyOnLoad(go);
            nm = go.AddComponent<NetworkManager>(); var ut = go.AddComponent<UnityTransport>();
            nm.NetworkConfig = new NetworkConfig { NetworkTransport = ut, ConnectionApproval = true, EnableSceneManagement = false, TickRate = 30 };
            ut.SetConnectionData("0.0.0.0", (ushort)cfg.port, "0.0.0.0");
            nm.ConnectionApprovalCallback = Approve;
            nm.OnClientConnectedCallback += OnConnected;
            nm.OnClientDisconnectCallback += OnDisconnected;
            if (!nm.StartServer()) { Debug.LogError("[server] StartServer failed"); return; }
            var cm = nm.CustomMessagingManager;
            cm.RegisterNamedMessageHandler(Msg.Input, (id, r) => { r.ReadValueSafe(out float a); r.ReadValueSafe(out byte f); if (clientRoom.TryGetValue(id, out var rm)) rm.OnInput(id, a, (f & 1) != 0); });
            cm.RegisterNamedMessageHandler(Msg.Ready, (id, r) => { r.ReadValueSafe(out byte f); if (clientRoom.TryGetValue(id, out var rm)) rm.OnReady(id, f != 0); });
            cm.RegisterNamedMessageHandler(Msg.Start, (id, r) => { if (clientRoom.TryGetValue(id, out var rm)) rm.OnStart(id); });
            cm.RegisterNamedMessageHandler(Msg.Respawn, (id, r) => { if (clientRoom.TryGetValue(id, out var rm)) rm.OnRespawn(id); });
            cm.RegisterNamedMessageHandler(Msg.Chat, (id, r) => { r.ReadValueSafe(out byte i); if (clientRoom.TryGetValue(id, out var rm)) rm.OnChat(id, i); });
            cm.RegisterNamedMessageHandler(Msg.Ping, (id, r) => { r.ReadValueSafe(out long t); var w = Msg.Writer(16); w.WriteValueSafe(t); Send(Msg.Pong, id, w, NetworkDelivery.Unreliable); });
            Debug.Log($"[server] listening on UDP {cfg.port}; backend configured={BackendClient.Configured}; devUnauth={BackendClient.DevAllowUnauth}");
        }

        // ------------------------------------------------------------ connection approval
        void Approve(NetworkManager.ConnectionApprovalRequest req, NetworkManager.ConnectionApprovalResponse resp)
        {
            resp.CreatePlayerObject = false; resp.Approved = false; resp.Pending = true;
            _ = ApproveAsync(req.ClientNetworkId, req.Payload, resp);
        }

        async Task ApproveAsync(ulong clientId, byte[] payload, NetworkManager.ConnectionApprovalResponse resp)
        {
            try
            {
                var p = JsonUtility.FromJson<ConnectPayload>(System.Text.Encoding.UTF8.GetString(payload ?? Array.Empty<byte>()));
                string userId, name = null, code; int skin = 0; RoomInfoResp info = null;
                if (p != null && p.ticket != null && p.ticket.StartsWith("dev:") && BackendClient.DevAllowUnauth)
                { userId = "dev-" + clientId; name = p.ticket.Substring(4); code = (p.roomCode ?? "DEVRM").ToUpperInvariant(); info = new RoomInfoResp { roomType = "public", maxPlayers = 30 }; }
                else if (p == null || !BackendClient.VerifyTicket(p.ticket, out userId, out code) || !string.Equals(code, p.roomCode, StringComparison.OrdinalIgnoreCase))
                { resp.Reason = "bad_ticket"; return; }
                else
                {
                    code = code.ToUpperInvariant();
                    if (!rooms.ContainsKey(code))
                    {
                        if (rooms.Count >= cfg.maxRooms) { resp.Reason = "server_full"; return; }
                        info = await BackendClient.GetRoom(code);
                        if (info == null) { resp.Reason = "room_not_found"; return; }
                    }
                    var prof = await BackendClient.GetProfile(userId);
                    if (prof == null) { resp.Reason = "profile_missing"; return; }
                    name = prof.username; skin = SkinCatalog.IndexOf(prof.selected_skin);
                }
                if (!rooms.TryGetValue(code, out var room))
                {
                    if (rooms.Count >= cfg.maxRooms) { resp.Reason = "server_full"; return; }
                    room = new GameRoom(this, cfg, code, info.roomType == "private", info.maxPlayers > 0 ? info.maxPlayers : 30, info.ownerId);
                    rooms[code] = room;
                }
                bool rejoin = false; foreach (var w in room.sim.worms.Values) if (!w.connected && w.userId == userId) rejoin = true;
                if (room.Full && !rejoin) { resp.Reason = "room_full"; return; }
                approved[clientId] = new Approved { userId = userId, name = name, skin = skin, roomCode = code };
                resp.Approved = true;
            }
            catch (Exception e) { Debug.LogWarning("[server] approval error: " + e.Message); resp.Reason = "error"; }
            finally { resp.Pending = false; }
        }

        void OnConnected(ulong clientId)
        {
            if (clientId == NetworkManager.ServerClientId || !approved.TryGetValue(clientId, out var a)) return;
            approved.Remove(clientId);
            var room = rooms[a.roomCode]; clientRoom[clientId] = room;
            room.Join(clientId, a.userId, a.name, a.skin);
            Debug.Log($"[server] {a.name} joined {a.roomCode} ({room.ConnectedCount}/{room.maxPlayers})");
        }

        void OnDisconnected(ulong clientId)
        {
            approved.Remove(clientId);
            if (clientRoom.TryGetValue(clientId, out var room)) { clientRoom.Remove(clientId); room.Leave(clientId); }
        }

        // ------------------------------------------------------------ send helpers
        public void Send(string name, ulong client, FastBufferWriter w, NetworkDelivery d)
        { using (w) nm.CustomMessagingManager.SendNamedMessage(name, client, w, d); }
        public void Broadcast(string name, IEnumerable<ulong> clients, FastBufferWriter w, NetworkDelivery d)
        { using (w) foreach (var c in clients) nm.CustomMessagingManager.SendNamedMessage(name, c, w, d); }
        public void SendJson<T>(string name, ulong client, T obj) { var s = JsonUtility.ToJson(obj); var w = Msg.Writer(s.Length * 3 + 16); w.WriteValueSafe(s); Send(name, client, w, NetworkDelivery.ReliableFragmentedSequenced); }
        public void BroadcastJson<T>(string name, IEnumerable<ulong> clients, T obj) { var s = JsonUtility.ToJson(obj); var w = Msg.Writer(s.Length * 3 + 16); w.WriteValueSafe(s); Broadcast(name, clients, w, NetworkDelivery.ReliableFragmentedSequenced); }

        // ------------------------------------------------------------ main loop
        void Update()
        {
            if (nm == null || !nm.IsServer) return;
            acc += Mathf.Min(Time.unscaledDeltaTime, 0.2f); float step = 1f / GameConfig.ServerTickRate; int n = 0;
            List<string> close = null;
            while (acc >= step && n++ < 5)
            {
                acc -= step;
                foreach (var kv in rooms) { kv.Value.Tick(step); if (kv.Value.ShouldClose) (close ??= new List<string>()).Add(kv.Key); }
                if (close != null) { foreach (var c in close) { rooms.Remove(c); if (BackendClient.Configured) _ = BackendClient.UpdateRoom(c, 0, "closed"); } close = null; }
            }
        }
        void OnApplicationQuit() { if (nm != null) nm.Shutdown(); }
    }
}
