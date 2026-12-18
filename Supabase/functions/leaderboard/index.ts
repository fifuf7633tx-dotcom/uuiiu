import { admin, authUser, fail, json, rateLimit, readJson, serve } from "../_shared/util.ts";
import { PERIODS } from "../_shared/validate.ts";

// GET ?period=global|daily|weekly|monthly|friends&limit=50
serve(async (req) => {
  const user = await authUser(req);
  if (!user) return fail("unauthorized", 401);
  if (!rateLimit(`lb:${user.id}`, 30, 60_000)) return fail("rate_limited", 429);
  const q = await readJson(req);
  const period = String(q.period ?? "global");
  if (!(PERIODS as readonly string[]).includes(period)) return fail("invalid_period");
  const limit = Math.min(100, Math.max(1, Number(q.limit ?? 50) | 0));
  const { data, error } = await admin().rpc("get_leaderboard", { p_period: period, p_limit: limit, p_user: user.id });
  if (error) return fail("query_failed", 500);
  return json({ ok: true, period, entries: data ?? [] });
});
