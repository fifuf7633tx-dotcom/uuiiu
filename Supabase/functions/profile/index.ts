import { admin, authUser, fail, json, rateLimit, readJson, serve } from "../_shared/util.ts";
import { validSkin, validUsername } from "../_shared/validate.ts";

// GET            -> full profile bundle for the caller
// POST {action:"update", username?, selected_skin?}
serve(async (req) => {
  const user = await authUser(req);
  if (!user) return fail("unauthorized", 401);
  if (!rateLimit(`profile:${user.id}`, 30, 60_000)) return fail("rate_limited", 429);
  const db = admin();
  const body = await readJson(req);

  if (req.method === "POST" && body.action === "update") {
    const patch: Record<string, unknown> = {};
    if (body.username !== undefined) {
      if (!validUsername(body.username)) return fail("invalid_username");
      patch.username = body.username;
    }
    if (body.selected_skin !== undefined) {
      if (!validSkin(body.selected_skin)) return fail("invalid_skin");
      patch.selected_skin = body.selected_skin; // DB trigger verifies ownership
    }
    if (Object.keys(patch).length === 0) return fail("nothing_to_update");
    const { error } = await db.from("profiles").update(patch).eq("id", user.id);
    if (error) return fail(error.message.includes("duplicate") ? "username_taken" : error.message.includes("not owned") ? "skin_not_owned" : "update_failed");
  }

  const [p, s, w, inv] = await Promise.all([
    db.from("profiles").select("id,username,avatar_url,selected_skin,created_at").eq("id", user.id).single(),
    db.from("player_stats").select("*").eq("user_id", user.id).single(),
    db.from("player_wallet").select("coin_balance").eq("user_id", user.id).single(),
    db.from("player_inventory").select("item_id").eq("user_id", user.id).eq("item_type", "skin"),
  ]);
  if (p.error) return fail("profile_missing", 404);
  return json({
    ok: true, isGuest: user.isAnonymous, profile: p.data, stats: s.data,
    coins: w.data?.coin_balance ?? 0, inventory: (inv.data ?? []).map((r) => r.item_id),
  });
});
