using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using WormArena.Utilities;

namespace WormArena.Network
{
    [Serializable] public class RoomInfoResp { public bool ok; public string roomType; public string ownerId; public int maxPlayers; public string error; }
    [Serializable] public class ProfileInfoResp { public bool ok; public string username; public string selected_skin; }

    /// <summary>Server -> Supabase Edge Functions. Authenticated by SERVER_SHARED_SECRET (never shipped to clients).</summary>
    public static class BackendClient
    {
        static string Env(string k) => Environment.GetEnvironmentVariable(k) ?? "";
        static string FunctionsUrl => !string.IsNullOrEmpty(Env("FUNCTIONS_URL")) ? Env("FUNCTIONS_URL") : Env("SUPABASE_URL").TrimEnd('/') + "/functions/v1";
        public static bool DevAllowUnauth => Env("DEV_ALLOW_UNAUTH") == "1";
        public static bool Configured => !string.IsNullOrEmpty(Env("SUPABASE_URL")) && Env("SERVER_SHARED_SECRET").Length >= 16;

        static Dictionary<string, string> Headers() => new Dictionary<string, string> {
            { "x-server-secret", Env("SERVER_SHARED_SECRET") }, { "apikey", Env("SUPABASE_ANON_KEY") } };

        static Task<HttpResult> Call(string fn, string json) => Http.Send("POST", $"{FunctionsUrl}/{fn}", json, Headers(), 10);

        /// <summary>Ticket format: userId.roomCode.expUnix.hexHmacSha256 (issued by the matchmaking Edge Function).</summary>
        public static bool VerifyTicket(string ticket, out string userId, out string roomCode)
        {
            userId = roomCode = null;
            if (string.IsNullOrEmpty(ticket)) return false;
            var p = ticket.Split('.');
            if (p.Length != 4 || !long.TryParse(p[2], out long exp)) return false;
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > exp) return false;
            using var h = new HMACSHA256(Encoding.UTF8.GetBytes(Env("SERVER_SHARED_SECRET")));
            byte[] mac = h.ComputeHash(Encoding.UTF8.GetBytes($"{p[0]}.{p[1]}.{p[2]}"));
            var sb = new StringBuilder(); foreach (var b in mac) sb.Append(b.ToString("x2"));
            string expect = sb.ToString(), given = p[3];
            if (expect.Length != given.Length) return false;
            int diff = 0; for (int i = 0; i < expect.Length; i++) diff |= expect[i] ^ given[i];
            if (diff != 0) return false;
            userId = p[0]; roomCode = p[1]; return true;
        }

        public static async Task<RoomInfoResp> GetRoom(string code)
        {
            var r = await Call("matchmaking", JsonUtility.ToJson(new Req { action = "server_get_room", roomCode = code }));
            return r.Ok ? JsonUtility.FromJson<RoomInfoResp>(r.text) : null;
        }
        public static async Task<ProfileInfoResp> GetProfile(string userId)
        {
            var r = await Call("matchmaking", JsonUtility.ToJson(new Req { action = "server_get_profile", userId = userId }));
            return r.Ok ? JsonUtility.FromJson<ProfileInfoResp>(r.text) : null;
        }
        public static Task UpdateRoom(string code, int players, string status) =>
            Call("matchmaking", JsonUtility.ToJson(new Req { action = "server_update_room", roomCode = code, players = players, status = status }));

        public static async Task<bool> SubmitMatch(string matchId, int duration, List<SubmitRow> rows)
        {
            string rowsJson = "[" + string.Join(",", rows.ConvertAll(r => JsonUtility.ToJson(r))) + "]";
            string body = "{\"action\":\"submit_match\",\"matchId\":\"" + matchId + "\",\"duration\":" + duration + ",\"results\":" + rowsJson + "}";
            var r = await Call("rewards", body);
            if (!r.Ok) Debug.LogWarning($"[server] submit_match failed {r.code}: {r.text}");
            return r.Ok;
        }

        [Serializable] class Req { public string action, roomCode, userId, status; public int players; }
        [Serializable] public class SubmitRow { public string userId; public int score, rank, kills, length, survival; }
    }
}
