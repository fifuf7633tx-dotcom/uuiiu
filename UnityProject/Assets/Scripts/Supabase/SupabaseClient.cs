using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using WormArena.Utilities;

namespace WormArena.Supa
{
    [Serializable] class SupaConfig { public string url, anonKey; }
    [Serializable] public class SessionData { public string access, refresh, userId; public long expiresAt; public bool isAnonymous; public string email; }
    [Serializable] class AuthUser { public string id, email; public bool is_anonymous; }
    [Serializable] class AuthResp { public string access_token, refresh_token; public long expires_in, expires_at; public AuthUser user; public string msg, error_description, error, message; }
    public struct ApiResult { public bool ok; public string error; public string raw; }

    /// <summary>Supabase Auth (GoTrue REST) + Edge Function caller. Uses ONLY the publishable anon key.
    /// The service_role key never exists in client code.</summary>
    public static class SupabaseClient
    {
        static SupaConfig cfg; public static SessionData Session { get; private set; }
        public static bool Configured => Cfg != null && !string.IsNullOrEmpty(Cfg.url) && !Cfg.url.Contains("YOUR-PROJECT");
        static SupaConfig Cfg
        {
            get
            {
                if (cfg != null) return cfg;
                var ta = Resources.Load<TextAsset>("supabase_config");
                if (ta != null) cfg = JsonUtility.FromJson<SupaConfig>(ta.text);
                return cfg;
            }
        }
        public static string Url => Cfg?.url?.TrimEnd('/');
        const string PrefKey = "wa_session";

        static Dictionary<string, string> Hdr(bool authed)
        {
            var h = new Dictionary<string, string> { { "apikey", Cfg.anonKey } };
            h["Authorization"] = "Bearer " + (authed && Session != null ? Session.access : Cfg.anonKey);
            return h;
        }

        // ---------------- session persistence
        public static async Task<bool> RestoreSession()
        {
            if (!Configured) return false;
            var json = PlayerPrefs.GetString(PrefKey, "");
            if (string.IsNullOrEmpty(json)) return false;
            try { Session = JsonUtility.FromJson<SessionData>(json); } catch { return false; }
            if (Session == null || string.IsNullOrEmpty(Session.refresh)) return false;
            return await Refresh();
        }
        static void Save() { PlayerPrefs.SetString(PrefKey, Session == null ? "" : JsonUtility.ToJson(Session)); PlayerPrefs.Save(); }

        static ApiResult Apply(HttpResult r)
        {
            var a = JsonUtility.FromJson<AuthResp>(r.text);
            if (!r.Ok || a == null || string.IsNullOrEmpty(a.access_token))
                return new ApiResult { ok = false, raw = r.text, error = a?.msg ?? a?.error_description ?? a?.message ?? a?.error ?? "Network error" };
            Session = new SessionData { access = a.access_token, refresh = a.refresh_token, userId = a.user?.id, email = a.user?.email,
                isAnonymous = a.user != null && a.user.is_anonymous, expiresAt = a.expires_at > 0 ? a.expires_at : DateTimeOffset.UtcNow.ToUnixTimeSeconds() + a.expires_in };
            Save(); return new ApiResult { ok = true };
        }

        // ---------------- auth
        public static async Task<ApiResult> SignUp(string email, string password) =>
            Apply(await Http.Send("POST", Url + "/auth/v1/signup", JsonUtility.ToJson(new Cred { email = email, password = password }), Hdr(false)));
        public static async Task<ApiResult> SignIn(string email, string password) =>
            Apply(await Http.Send("POST", Url + "/auth/v1/token?grant_type=password", JsonUtility.ToJson(new Cred { email = email, password = password }), Hdr(false)));
        /// <summary>Guest login = Supabase anonymous sign-in (enable it in Auth settings).</summary>
        public static async Task<ApiResult> Guest() =>
            Apply(await Http.Send("POST", Url + "/auth/v1/signup", "{}", Hdr(false)));
        public static async Task<ApiResult> Recover(string email)
        {
            var r = await Http.Send("POST", Url + "/auth/v1/recover", JsonUtility.ToJson(new Cred { email = email }), Hdr(false));
            return new ApiResult { ok = r.Ok, error = r.Ok ? null : "Could not send recovery email", raw = r.text };
        }
        /// <summary>Upgrade a guest account to an email account (keeps all progress).</summary>
        public static async Task<ApiResult> UpgradeGuest(string email, string password)
        {
            var r = await Http.Send("PUT", Url + "/auth/v1/user", JsonUtility.ToJson(new Cred { email = email, password = password }), Hdr(true));
            if (r.Ok && Session != null) { Session.email = email; Session.isAnonymous = false; Save(); }
            return new ApiResult { ok = r.Ok, error = r.Ok ? null : "Upgrade failed (email in use or weak password)", raw = r.text };
        }
        public static async Task<bool> Refresh()
        {
            if (Session == null) return false;
            var r = Apply(await Http.Send("POST", Url + "/auth/v1/token?grant_type=refresh_token", "{\"refresh_token\":\"" + Session.refresh + "\"}", Hdr(false)));
            if (!r.ok) { Session = null; Save(); }
            return r.ok;
        }
        public static void SignOut() { Session = null; Save(); }
        [Serializable] class Cred { public string email, password; }

        // ---------------- edge functions
        public static async Task<ApiResult> CallFunction(string fn, string jsonBody = null, string method = "POST")
        {
            if (!Configured) return new ApiResult { ok = false, error = "Backend not configured" };
            if (Session != null && DateTimeOffset.UtcNow.ToUnixTimeSeconds() > Session.expiresAt - 30) await Refresh();
            if (Session == null) return new ApiResult { ok = false, error = "Not signed in" };
            var r = await Http.Send(method, $"{Url}/functions/v1/{fn}", method == "GET" ? null : (jsonBody ?? "{}"), Hdr(true));
            if (r.Ok) return new ApiResult { ok = true, raw = r.text };
            var e = JsonUtility.FromJson<ErrResp>(r.text);
            return new ApiResult { ok = false, raw = r.text, error = e != null && !string.IsNullOrEmpty(e.error) ? e.error : "Network error" };
        }
        [Serializable] class ErrResp { public string error; }
    }
}
