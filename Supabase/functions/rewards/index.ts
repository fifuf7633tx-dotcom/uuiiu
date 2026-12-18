import { admin, authUser, fail, isTrustedServer, json, rateLimit, readJson, serve } from "../_shared/util.ts";
import { validMatchResults } from "../_shared/validate.ts";

// Player:  POST {action:"daily_status"} | {action:"daily_claim"}
// Server:  POST {action:"submit_match", matchId, duration, results:[...]} with header x-server-secret
serve(async (req) => {
  const body = await readJson(req);
  const db = admin();

  if (body.action === "submit_match") {
    if (!isTrustedServer(req)) return fail("forbidden", 403);
    if (typeof body.matchId !== "string" || !/^[0-9a-f-]{36}$/i.test(body.matchId)) return fail("invalid_match");
    if (!Number.isInteger(body.duration) || !validMatchResults(body.results)) return fail("invalid_results");
    const { data, error } = await db.rpc("submit_match_results", { p_match: body.matchId, p_duration: body.duration, p_results: body.results });
    if (error) { console.error(error); return fail("submit_failed", 500); }
    return json(data);
  }

  const user = await authUser(req);
  if (!user) return fail("unauthorized", 401);
  if (!rateLimit(`rewards:${user.id}`, 10, 60_000)) return fail("rate_limited", 429);

  if (body.action === "daily_claim") {
    const { data, error } = await db.rpc("claim_daily_reward", { p_user: user.id });
    if (error) return fail("claim_failed", 500);
    if (data?.error) return fail(data.error, 409);
    return json(data);
  }
  if (body.action === "daily_status") {
    const today = new Date().toISOString().slice(0, 10);
    const { data } = await db.from("daily_rewards").select("reward_date,reward_amount").eq("user_id", user.id).order("reward_date", { ascending: false }).limit(1);
    const last = data?.[0];
    const yesterday = new Date(Date.now() - 86400_000).toISOString().slice(0, 10);
    const claimedToday = last?.reward_date === today;
    const prev = claimedToday ? last!.reward_amount : (last?.reward_date === yesterday ? last!.reward_amount : 0);
    const next = claimedToday ? null : (prev ? Math.min(prev + 10, 110) : 50);
    return json({ ok: true, claimedToday, nextAmount: next });
  }
  return fail("unknown_action");
});
