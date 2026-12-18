using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using WormArena.Core;

namespace WormArena.Network
{
    /// <summary>One authoritative match room (runs inside the dedicated server process).</summary>
    public class GameRoom
    {
        public readonly string code; public readonly bool isPrivate; public readonly int maxPlayers;
        public string ownerUserId;
        public readonly GameSimulation sim; public readonly ServerHost host; readonly ServerConfig cfg;
        public RoomPhase phase = RoomPhase.Lobby;
        readonly Dictionary<ulong, WormSim> byClient = new Dictionary<ulong, WormSim>();
        readonly HashSet<int> ready = new HashSet<int>();
        float phaseTimer, snapAcc, stateAcc, lobbyAuto, heartbeat, emptyFor, matchClock;
        string matchId = Guid.NewGuid().ToString();
        float realNow => Time.realtimeSinceStartup;
        public int ConnectedCount => byClient.Count;
        public bool IsEmpty => byClient.Count == 0;
        public bool ShouldClose => emptyFor > 60f;
        public bool Full => byClient.Count >= maxPlayers;

        public GameRoom(ServerHost host, ServerConfig cfg, string code, bool isPrivate, int maxPlayers, string ownerUserId)
        {
            this.host = host; this.cfg = cfg; this.code = code; this.isPrivate = isPrivate;
            this.maxPlayers = Mathf.Clamp(maxPlayers, 2, GameConfig.MaxPlayersPerRoom); this.ownerUserId = ownerUserId;
            sim = new GameSimulation(cfg); sim.FillFood(); sim.addedFood.Clear();
        }

        // ----------------------------------------------------------------- membership
        public WormSim Join(ulong clientId, string userId, string name, int skin)
        {
            WormSim w = null;
            foreach (var o in sim.worms.Values) if (!o.connected && o.userId == userId) { w = o; break; }
            if (w != null) { w.connected = true; w.clientId = clientId; }       // reconnection
            else
            {
                w = sim.AddWorm(clientId, userId, name, skin);
                if (phase != RoomPhase.Running) w.alive = false;
                if (string.IsNullOrEmpty(ownerUserId)) ownerUserId = userId;
            }
            byClient[clientId] = w;
            var welcome = new Welcome { wormId = w.id, roomCode = code, isPrivate = isPrivate, maxPlayers = maxPlayers,
                arenaW = cfg.arenaWidth, arenaH = cfg.arenaHeight, matchSeconds = cfg.matchSeconds };
            host.SendJson(Msg.Welcome, clientId, welcome);
            SendFoodFull(clientId);
            BroadcastRoster(); BroadcastState();
            return w;
        }

        public void Leave(ulong clientId)
        {
            if (!byClient.TryGetValue(clientId, out var w)) return;
            byClient.Remove(clientId);
            w.connected = false; w.disconnectedAt = realNow; w.boost = false;
            if (phase != RoomPhase.Running || !w.alive) { sim.RemoveWorm(w, false); ready.Remove(w.id); }
            if (w.userId == ownerUserId) ownerUserId = FirstConnectedUser();
            BroadcastRoster();
        }
        string FirstConnectedUser() { foreach (var w in byClient.Values) return w.userId; return null; }

        // ----------------------------------------------------------------- client commands
        public void OnInput(ulong c, float angle, bool boost) { if (byClient.TryGetValue(c, out var w) && phase == RoomPhase.Running) sim.SetInput(w, angle, boost); }
        public void OnReady(ulong c, bool r)
        {
            if (phase != RoomPhase.Lobby || !byClient.TryGetValue(c, out var w)) return;
            if (r) ready.Add(w.id); else ready.Remove(w.id);
            BroadcastRoster();
        }
        public void OnStart(ulong c)
        {
            if (phase == RoomPhase.Lobby && byClient.TryGetValue(c, out var w) && w.userId == ownerUserId && byClient.Count >= 1) BeginCountdown();
        }
        public void OnRespawn(ulong c)
        {
            if (phase == RoomPhase.Running && byClient.TryGetValue(c, out var w) && !w.alive && sim.time - w.diedAt > 1.2f) sim.Respawn(w);
        }
        public void OnChat(ulong c, byte idx)
        {
            if (idx > 7 || !byClient.TryGetValue(c, out var w)) return;
            var wr = Msg.Writer(8); wr.WriteValueSafe(w.id); wr.WriteValueSafe(idx);
            host.Broadcast(Msg.ChatOut, byClient.Keys, wr, NetworkDelivery.Reliable);
        }

        // ----------------------------------------------------------------- tick
        public void Tick(float dt)
        {
            emptyFor = byClient.Count == 0 ? emptyFor + dt : 0f;
            ExpireDisconnected();
            phaseTimer += dt; stateAcc += dt; heartbeat += dt;
            switch (phase)
            {
                case RoomPhase.Lobby:
                    if (byClient.Count >= 2)
                    {
                        lobbyAuto += dt;
                        bool allReady = ready.Count >= byClient.Count;
                        if (allReady || (!isPrivate && lobbyAuto >= cfg.autoStartSeconds)) BeginCountdown();
                    }
                    else lobbyAuto = 0;
                    break;
                case RoomPhase.Countdown:
                    if (phaseTimer >= cfg.countdownSeconds) BeginMatch();
                    break;
                case RoomPhase.Running:
                    sim.Tick(dt); matchClock += dt; snapAcc += dt;
                    if (snapAcc >= 1f / GameConfig.SnapshotRate) { snapAcc = 0; FlushNetwork(); }
                    if (matchClock >= cfg.matchSeconds) EndMatch();
                    break;
                case RoomPhase.Ended:
                    if (phaseTimer >= cfg.intermissionSeconds) { SetPhase(RoomPhase.Lobby); lobbyAuto = cfg.autoStartSeconds - 3; ready.Clear(); BroadcastRoster(); }
                    break;
            }
            if (stateAcc >= 1f) { stateAcc = 0; BroadcastState(); }
            if (heartbeat >= 15f) { heartbeat = 0; if (BackendClient.Configured) _ = BackendClient.UpdateRoom(code, byClient.Count, phase == RoomPhase.Running ? "in_progress" : "open"); }
        }

        void ExpireDisconnected()
        {
            List<WormSim> gone = null;
            foreach (var w in sim.worms.Values)
                if (!w.connected && realNow - w.disconnectedAt > cfg.reconnectGraceSeconds) (gone ??= new List<WormSim>()).Add(w);
            if (gone != null) { foreach (var w in gone) { sim.RemoveWorm(w, true); ready.Remove(w.id); } BroadcastRoster(); }
        }

        void SetPhase(RoomPhase p) { phase = p; phaseTimer = 0; BroadcastState(); }
        void BeginCountdown() { SetPhase(RoomPhase.Countdown); }
        void BeginMatch()
        {
            matchId = Guid.NewGuid().ToString(); matchClock = 0; sim.ResetScores();
            foreach (var w in sim.worms.Values) w.alive = true;
            sim.addedFood.Clear(); sim.removedFood.Clear(); sim.events.Clear();
            foreach (var c in byClient.Keys) SendFoodFull(c);
            SetPhase(RoomPhase.Running);
            if (BackendClient.Configured) _ = BackendClient.UpdateRoom(code, byClient.Count, "in_progress");
        }

        void EndMatch()
        {
            var rank = sim.Ranking(); var rows = new List<ResultRow>(); var submit = new List<BackendClient.SubmitRow>();
            int duration = Mathf.RoundToInt(matchClock);
            for (int i = 0; i < rank.Count; i++)
            {
                var w = rank[i];
                rows.Add(new ResultRow { wormId = w.id, name = w.name, score = w.score, kills = w.kills, length = w.maxLength, rank = i + 1 });
                if (!string.IsNullOrEmpty(w.userId) && !w.userId.StartsWith("dev-"))
                {
                    float end = w.alive ? sim.time : w.diedAt;
                    submit.Add(new BackendClient.SubmitRow { userId = w.userId, score = w.score, rank = i + 1, kills = w.kills,
                        length = w.maxLength, survival = Mathf.Clamp(Mathf.RoundToInt(end - w.spawnTime), 0, duration) });
                }
            }
            // anti-farming: rewards only when at least two distinct players finished the match
            bool reward = BackendClient.Configured && rank.Count >= 2 && submit.Count >= 1 && duration >= 30;
            if (reward) _ = BackendClient.SubmitMatch(matchId, duration, submit);
            host.BroadcastJson(Msg.Result, byClient.Keys, new ResultMsg { rows = rows.ToArray(), duration = duration, rewarded = reward });
            SetPhase(RoomPhase.Ended);
            if (BackendClient.Configured) _ = BackendClient.UpdateRoom(code, byClient.Count, "open");
        }

        // ----------------------------------------------------------------- network out
        void FlushNetwork()
        {
            var clients = byClient.Keys; if (byClient.Count == 0) { sim.addedFood.Clear(); sim.removedFood.Clear(); sim.events.Clear(); return; }
            // snapshot (unreliable): alive worms only. Bodies are rebuilt client-side from head + mass.
            int alive = 0; foreach (var w in sim.worms.Values) if (w.alive) alive++;
            var wr = Msg.Writer(16 + alive * 24);
            wr.WriteValueSafe(sim.time); wr.WriteValueSafe((byte)alive);
            foreach (var w in sim.worms.Values)
            {
                if (!w.alive) continue;
                byte flags = (byte)(SnapFlags.Alive | (w.boost && w.mass > GameConfig.MinBoostMass ? SnapFlags.Boost : 0) | (sim.time < w.protectedUntil ? SnapFlags.Protected : 0));
                wr.WriteValueSafe((ushort)w.id); wr.WriteValueSafe(w.head.x); wr.WriteValueSafe(w.head.y);
                wr.WriteValueSafe((ushort)(Mathf.Repeat(w.angle, 360f) / 360f * 65535f));
                wr.WriteValueSafe((ushort)Mathf.Min(65535, w.mass * 10f)); wr.WriteValueSafe(flags); wr.WriteValueSafe(w.score);
            }
            host.Broadcast(Msg.Snap, clients, wr, NetworkDelivery.UnreliableSequenced);

            if (sim.addedFood.Count > 0)
            {
                var fw = Msg.Writer(8 + sim.addedFood.Count * 13); fw.WriteValueSafe(sim.addedFood.Count);
                foreach (var f in sim.addedFood) WriteFood(fw, f);
                host.Broadcast(Msg.FoodAdd, clients, fw, NetworkDelivery.ReliableFragmentedSequenced); sim.addedFood.Clear();
            }
            if (sim.removedFood.Count > 0)
            {
                var rw = Msg.Writer(8 + sim.removedFood.Count * 4); rw.WriteValueSafe(sim.removedFood.Count);
                foreach (var id in sim.removedFood) rw.WriteValueSafe(id);
                host.Broadcast(Msg.FoodRem, clients, rw, NetworkDelivery.ReliableFragmentedSequenced); sim.removedFood.Clear();
            }
            if (sim.events.Count > 0)
            {
                var ate = new Dictionary<int, List<byte>>(); var shared = new List<SimEvent>();
                foreach (var e in sim.events) { if (e.type == SimEventType.Ate) { if (!ate.TryGetValue(e.wormId, out var l)) ate[e.wormId] = l = new List<byte>(); l.Add((byte)e.otherId); } else shared.Add(e); }
                if (shared.Count > 0)
                {
                    var ew = Msg.Writer(8 + shared.Count * 9); ew.WriteValueSafe((byte)shared.Count);
                    foreach (var e in shared) { ew.WriteValueSafe((byte)e.type); ew.WriteValueSafe(e.wormId); ew.WriteValueSafe(e.otherId); }
                    host.Broadcast(Msg.Evt, clients, ew, NetworkDelivery.Reliable);
                }
                foreach (var kv in ate)
                    foreach (var pair in byClient) if (pair.Value.id == kv.Key)
                    { var aw = Msg.Writer(8 + kv.Value.Count); aw.WriteValueSafe((byte)Mathf.Min(255, kv.Value.Count)); for (int i = 0; i < Mathf.Min(255, kv.Value.Count); i++) aw.WriteValueSafe(kv.Value[i]); host.Send(Msg.Ate, pair.Key, aw, NetworkDelivery.Reliable); }
                sim.events.Clear();
            }
        }

        static void WriteFood(FastBufferWriter w, FoodItem f) { w.WriteValueSafe(f.id); w.WriteValueSafe(f.pos.x); w.WriteValueSafe(f.pos.y); w.WriteValueSafe(f.type); }

        void SendFoodFull(ulong client)
        {
            var w = Msg.Writer(8 + sim.food.Count * 13); w.WriteValueSafe(sim.food.Count);
            foreach (var f in sim.food.Values) WriteFood(w, f);
            host.Send(Msg.FoodFull, client, w, NetworkDelivery.ReliableFragmentedSequenced);
        }

        public void BroadcastRoster()
        {
            var list = new List<PlayerInfo>();
            foreach (var w in sim.worms.Values) list.Add(new PlayerInfo { wormId = w.id, name = w.name, skin = w.skin, ready = ready.Contains(w.id), owner = w.userId == ownerUserId });
            host.BroadcastJson(Msg.Roster, byClient.Keys, new RosterMsg { players = list.ToArray() });
        }
        public void BroadcastState()
        {
            float left = phase == RoomPhase.Running ? Mathf.Max(0, cfg.matchSeconds - matchClock)
                : phase == RoomPhase.Countdown ? Mathf.Max(0, cfg.countdownSeconds - phaseTimer)
                : phase == RoomPhase.Lobby ? (byClient.Count >= 2 && !isPrivate ? Mathf.Max(0, cfg.autoStartSeconds - lobbyAuto) : -1) : Mathf.Max(0, cfg.intermissionSeconds - phaseTimer);
            host.BroadcastJson(Msg.State, byClient.Keys, new StateMsg { phase = (int)phase, timeLeft = left, players = byClient.Count });
        }
    }
}
