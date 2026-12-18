import { admin, authUser, fail, json, rateLimit, readJson, serve } from "../_shared/util.ts";
import { validSkin } from "../_shared/validate.ts";

// GET                      -> catalog + owned + balance + recent transactions
// POST {action:"purchase", skin_id}
serve(async (req) => {
  const user = await authUser(req);
  if (!user) return fail("unauthorized", 401);
  if (!rateLimit(`shop:${user.id}`, 20, 60_000)) return fail("rate_limited", 429);
  const db = admin();
  const body = await readJson(req);

  if (req.method === "POST" && body.action === "purchase") {
    if (!validSkin(body.skin_id)) return fail("invalid_skin");
    const { data, error } = await db.rpc("purchase_skin", { p_user: user.id, p_skin: body.skin_id });
    if (error) return fail("purchase_failed", 500);
    if (data?.error) return fail(data.error, 409);
  }
  const [cat, inv, w, tx] = await Promise.all([
    db.from("worm_skins").select("id,name,price,rarity,is_available").eq("is_available", true).order("price"),
    db.from("player_inventory").select("item_id").eq("user_id", user.id).eq("item_type", "skin"),
    db.from("player_wallet").select("coin_balance").eq("user_id", user.id).single(),
    db.from("coin_transactions").select("amount,reason,created_at").eq("user_id", user.id).order("created_at", { ascending: false }).limit(20),
  ]);
  return json({ ok: true, skins: cat.data ?? [], owned: (inv.data ?? []).map((r) => r.item_id), coins: w.data?.coin_balance ?? 0, transactions: tx.data ?? [] });
});
