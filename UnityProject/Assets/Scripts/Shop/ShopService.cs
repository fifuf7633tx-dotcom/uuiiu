using System.Threading.Tasks;
using UnityEngine;
using WormArena.Supa;

namespace WormArena.Shop
{
    /// <summary>Client facade for the `shop` Edge Function. All balance changes happen server-side.</summary>
    public static class ShopService
    {
        public static async Task<ShopResp> Load()
        {
            var r = await SupabaseClient.CallFunction("shop", null, "GET");
            return r.ok ? JsonUtility.FromJson<ShopResp>(r.raw) : null;
        }
        public static async Task<ShopResp> Purchase(string skinId)
        {
            var r = await SupabaseClient.CallFunction("shop", "{\"action\":\"purchase\",\"skin_id\":\"" + skinId + "\"}");
            return r.ok ? JsonUtility.FromJson<ShopResp>(r.raw) : null;
        }
    }
}
