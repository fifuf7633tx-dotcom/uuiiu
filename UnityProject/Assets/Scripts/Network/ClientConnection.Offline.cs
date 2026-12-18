using System.Collections.Generic;
using UnityEngine;
using WormArena.Core;

namespace WormArena.Network
{
    /// <summary>OFFLINE practice mode: runs the same authoritative GameSimulation locally (no network, no Supabase),
    /// fills ClientState exactly like server snapshots do, so WorldView and HUD are reused unchanged.</summary>
    public partial class ClientConnection
    {
        public bool Offline { get; private set; }
        GameSimulation osim; WormSim omine; ServerConfig ocfg; System.Random orng;
        readonly List<BotBrain> bots = new List<BotBrain>(); float oacc, oclock, oend; bool oended;
        static readonly string[] BotNames = { "Slinky", "Noodle", "Zigzag", "Wiggles", "Sir Hiss", "Squiggle", "Coily", "Nibbles", "Twister", "Bendy", "Slithero", "Pepper", "Mochi", "Ziggy", "Python", "Zippy", "Comet", "Pixel" };

        /// <param name="difficulty">0 easy (8 bots), 1 normal (12), 2 hard (18, faster reactions)</param>
        public void StartOffline(string name, int skin, int difficulty)
        {
            TearDown(); leaving = false; Offline = true; InRoom = true; orng = new System.Random();
            ocfg = new ServerConfig { foodCount = 450, arenaWidth = 140f, arenaHeight = 140f, matchSeconds = 300 };
            osim = new GameSimulation(ocfg); osim.FillFood(); osim.addedFood.Clear();
            S.worms.Clear(); S.food.Clear(); S.roster.Clear(); bots.Clear();
            omine = osim.AddWorm(0, "local", string.IsNullOrWhiteSpace(name) ? "Player" : name, skin);
            int count = difficulty == 0 ? 8 : difficulty == 1 ? 12 : 18;
            for (int i = 0; i < count; i++)
            {
                string bn = BotNames[i % BotNames.Length] + (i >= BotNames.Length ? (i / BotNames.Length + 1).ToString() : "");
                var bw = osim.AddWorm((ulong)(i + 1), "bot" + i, bn, orng.Next(SkinCatalog.All.Length));
                bots.Add(new BotBrain { w = bw, interval = difficulty == 0 ? .35f : difficulty == 1 ? .2f : .1f, aggression = .1f + difficulty * .4f, nextThink = (float)orng.NextDouble() * .3f });
            }
            osim.events.Clear();
            foreach (var f in osim.food.Values) S.food[f.id] = f;
            foreach (var w in osim.worms.Values) S.roster[w.id] = new PlayerInfo { wormId = w.id, name = w.name, skin = w.skin, owner = w == omine };
            S.welcome = new Welcome { wormId = omine.id, roomCode = "OFFLINE", isPrivate = true, maxPlayers = 30, arenaW = ocfg.arenaWidth, arenaH = ocfg.arenaHeight, matchSeconds = ocfg.matchSeconds };
            S.myId = omine.id; S.phase = RoomPhase.Running; S.phaseTimeLeft = ocfg.matchSeconds; S.playerCount = osim.worms.Count;
            S.localAlive = true; S.localDeathTime = 0; S.pingMs = 0; oclock = 0; oended = false; oacc = 0;
            RosterChanged?.Invoke(); StateChanged?.Invoke();
        }

        void OfflineInput(float angle, bool boost) { if (osim != null && omine != null && !oended) osim.SetInput(omine, angle, boost); }
        void OfflineSimple(string msg)
        {
            if (osim == null || msg != Msg.Respawn || omine.alive || oended) return;
            if (osim.time - omine.diedAt > 1.2f) osim.Respawn(omine);
        }

        void OfflineUpdate()
        {
            if (osim == null) return;
            oacc += Mathf.Min(Time.deltaTime, .1f); float step = 1f / GameConfig.ServerTickRate; int n = 0;
            while (oacc >= step && n++ < 4)
            {
                oacc -= step;
                if (!oended)
                {
                    foreach (var b in bots)
                    {
                        if (!b.w.alive) { if (osim.time - b.w.diedAt > 3f) osim.Respawn(b.w); continue; }
                        b.nextThink -= step;
                        if (b.nextThink <= 0f) { b.nextThink = b.interval * (.7f + (float)orng.NextDouble() * .6f); OfflineBots.Think(osim, b, orng); }
                    }
                    osim.Tick(step); oclock += step; if (oclock >= ocfg.matchSeconds) EndOffline();
                }
                else { oend += step; if (oend >= 10f) RestartOffline(); }
            }
            OfflineSync();
        }

        void OfflineSync()
        {
            foreach (var f in osim.addedFood) S.food[f.id] = f; osim.addedFood.Clear();
            foreach (var id in osim.removedFood) S.food.Remove(id); osim.removedFood.Clear();
            foreach (var e in osim.events)
            {
                if (e.type == SimEventType.Death)
                {
                    if (e.wormId == omine.id) { S.localAlive = false; S.localDeathTime = Time.time; S.killerId = e.otherId; }
                    Death?.Invoke(e.wormId, e.otherId);
                }
                else if (e.type == SimEventType.Ate && e.wormId == omine.id) Ate?.Invoke((byte)e.otherId);
            }
            osim.events.Clear();
            foreach (var w in osim.worms.Values)
            {
                if (!w.alive) { S.worms.Remove(w.id); continue; }
                if (!S.worms.TryGetValue(w.id, out var nw)) { nw = new NetWorm { id = w.id, pos = w.head, angle = w.angle }; S.worms[w.id] = nw; }
                nw.serverPos = w.head; nw.serverAngle = Mathf.Repeat(w.angle, 360f); nw.mass = w.mass; nw.score = w.score;
                nw.flags = (byte)(SnapFlags.Alive | (w.boost && w.mass > GameConfig.MinBoostMass ? SnapFlags.Boost : 0) | (osim.time < w.protectedUntil ? SnapFlags.Protected : 0));
            }
            S.localAlive = omine.alive; S.serverTime = osim.time; S.phaseTimeLeft = Mathf.Max(0f, ocfg.matchSeconds - oclock);
            Snapshot?.Invoke();
        }

        void EndOffline()
        {
            oended = true; oend = 0; var rank = osim.Ranking(); var rows = new List<ResultRow>();
            for (int i = 0; i < rank.Count; i++) rows.Add(new ResultRow { wormId = rank[i].id, name = rank[i].name, score = rank[i].score, kills = rank[i].kills, length = rank[i].maxLength, rank = i + 1 });
            S.lastResult = new ResultMsg { rows = rows.ToArray(), duration = Mathf.RoundToInt(oclock), rewarded = false };
            S.phase = RoomPhase.Ended; ResultReceived?.Invoke(); StateChanged?.Invoke();
        }
        void RestartOffline() { osim.ResetScores(); osim.events.Clear(); oclock = 0; oended = false; S.phase = RoomPhase.Running; S.localAlive = true; StateChanged?.Invoke(); }

        void OfflineReset() { Offline = false; osim = null; omine = null; bots.Clear(); }
    }
}
