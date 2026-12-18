using System;

namespace WormArena.Supa
{
    [Serializable] public class ProfileDto { public string id, username, avatar_url, selected_skin; }
    [Serializable] public class StatsDto { public int total_matches, total_kills, highest_score, longest_worm, total_playtime, best_rank; }
    [Serializable] public class ProfileResp { public bool ok, isGuest; public ProfileDto profile; public StatsDto stats; public long coins; public string[] inventory; }
    [Serializable] public class SkinDto { public string id, name, rarity; public int price; }
    [Serializable] public class TxDto { public int amount; public string reason, created_at; }
    [Serializable] public class ShopResp { public bool ok; public SkinDto[] skins; public string[] owned; public long coins; public TxDto[] transactions; }
    [Serializable] public class LbEntry { public int rank, score, worm_length; public string user_id, username; }
    [Serializable] public class LbResp { public bool ok; public LbEntry[] entries; }
    [Serializable] public class DailyResp { public bool ok, claimedToday; public int nextAmount, amount; public long balance; }
    [Serializable] public class ConnectResp { public bool ok; public string roomCode, roomType, host, ticket; public int port, maxPlayers; }
}
