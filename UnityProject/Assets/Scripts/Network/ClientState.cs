using System.Collections.Generic;
using UnityEngine;

namespace WormArena.Network
{
    public class NetWorm
    {
        public int id; public Vector2 pos, serverPos; public float angle, serverAngle, mass; public byte flags; public int score; public float lastSeen;
        public bool Alive => (flags & SnapFlags.Alive) != 0; public bool Boosting => (flags & SnapFlags.Boost) != 0; public bool Protected => (flags & SnapFlags.Protected) != 0;
    }

    /// <summary>Latest replicated state on the client (read by views and HUD).</summary>
    public class ClientState
    {
        public Welcome welcome; public int myId; public RoomPhase phase; public float phaseTimeLeft; public int playerCount;
        public readonly Dictionary<int, NetWorm> worms = new Dictionary<int, NetWorm>();
        public readonly Dictionary<int, FoodItem> food = new Dictionary<int, FoodItem>();
        public readonly Dictionary<int, PlayerInfo> roster = new Dictionary<int, PlayerInfo>();
        public ResultMsg lastResult; public bool localAlive; public float localDeathTime; public int killerId;
        public float serverTime; public int pingMs;
        public NetWorm Me => worms.TryGetValue(myId, out var w) ? w : null;
        public bool AmOwner => roster.TryGetValue(myId, out var p) && p.owner;
        public string NameOf(int id) => roster.TryGetValue(id, out var p) ? p.name : "?";
        public int SkinOf(int id) => roster.TryGetValue(id, out var p) ? p.skin : 0;
        public int RankOf(int id)
        {
            if (!worms.TryGetValue(id, out var me)) return 0; int r = 1;
            foreach (var w in worms.Values) if (w.id != id && w.score > me.score) r++; return r;
        }
    }
}
