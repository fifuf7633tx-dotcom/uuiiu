using System.Threading.Tasks;
using UnityEngine;
using WormArena.Supa;

namespace WormArena.Matchmaking
{
    /// <summary>Talks to the `matchmaking` Edge Function; returns server address + signed join ticket.</summary>
    public static class MatchmakingService
    {
        public static async Task<(ConnectResp conn, string error)> Request(string action, string roomCode = null, bool isPrivate = false, int max = 30)
        {
            string body = "{\"action\":\"" + action + "\"" + (roomCode != null ? ",\"roomCode\":\"" + roomCode + "\"" : "") +
                          ",\"roomType\":\"" + (isPrivate ? "private" : "public") + "\",\"maxPlayers\":" + max + "}";
            var r = await SupabaseClient.CallFunction("matchmaking", body);
            if (!r.ok) return (null, Friendly(r.error));
            var c = JsonUtility.FromJson<ConnectResp>(r.raw);
            return c != null && c.ok ? (c, null) : (null, "Matchmaking failed");
        }
        public static Task<(ConnectResp, string)> Quick() => Request("quick");
        public static Task<(ConnectResp, string)> Create(bool isPrivate, int max) => Request("create", null, isPrivate, max);
        public static Task<(ConnectResp, string)> Join(string code) => Request("join", code.Trim().ToUpperInvariant());
        public static string Friendly(string e) => e switch
        {
            "room_not_found" => "Room not found", "room_full" => "Room is full", "invalid_room" => "Invalid room code",
            "rate_limited" => "Too many requests, wait a moment", "bad_ticket" => "Connection ticket rejected",
            "server_full" => "Server is full", _ => e ?? "Error"
        };
    }
}
