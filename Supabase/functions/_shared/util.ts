import { createClient, SupabaseClient } from "https://esm.sh/@supabase/supabase-js@2";

export const cors = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Headers": "authorization, x-client-info, apikey, content-type, x-server-secret",
  "Access-Control-Allow-Methods": "GET, POST, OPTIONS",
};

export function json(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), { status, headers: { ...cors, "Content-Type": "application/json" } });
}
export const fail = (msg: string, status = 400) => json({ error: msg }, status);

let _admin: SupabaseClient | null = null;
/** Service-role client. Lives ONLY inside Edge Functions (secret env), never in the APK. */
export function admin(): SupabaseClient {
  if (!_admin) _admin = createClient(Deno.env.get("SUPABASE_URL")!, Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!,
    { auth: { persistSession: false, autoRefreshToken: false } });
  return _admin;
}

/** Validates the caller's JWT with Supabase Auth and returns the trusted identity. */
export async function authUser(req: Request): Promise<{ id: string; isAnonymous: boolean } | null> {
  const h = req.headers.get("authorization") ?? "";
  const token = h.toLowerCase().startsWith("bearer ") ? h.slice(7).trim() : "";
  if (!token) return null;
  const { data, error } = await admin().auth.getUser(token);
  if (error || !data.user) return null;
  return { id: data.user.id, isAnonymous: !!data.user.is_anonymous };
}

/** Constant-time compare of x-server-secret against SERVER_SHARED_SECRET (dedicated server only). */
export function isTrustedServer(req: Request): boolean {
  const secret = Deno.env.get("SERVER_SHARED_SECRET") ?? "";
  const given = req.headers.get("x-server-secret") ?? "";
  if (secret.length < 16 || given.length !== secret.length) return false;
  let diff = 0;
  for (let i = 0; i < secret.length; i++) diff |= secret.charCodeAt(i) ^ given.charCodeAt(i);
  return diff === 0;
}

// Per-isolate sliding window limiter (defence in depth; add gateway limits for production scale).
const hits = new Map<string, number[]>();
export function rateLimit(key: string, max: number, windowMs: number): boolean {
  const now = Date.now();
  const arr = (hits.get(key) ?? []).filter((t) => now - t < windowMs);
  if (arr.length >= max) { hits.set(key, arr); return false; }
  arr.push(now); hits.set(key, arr);
  if (hits.size > 5000) for (const k of hits.keys()) { if (!(hits.get(k)!.some((t) => now - t < windowMs))) hits.delete(k); }
  return true;
}

export async function readJson(req: Request): Promise<Record<string, unknown>> {
  if (req.method === "GET") return Object.fromEntries(new URL(req.url).searchParams);
  try {
    const text = await req.text();
    if (text.length > 20_000) return {};
    return text ? JSON.parse(text) : {};
  } catch { return {}; }
}

export function serve(fn: (req: Request) => Promise<Response>) {
  Deno.serve(async (req) => {
    if (req.method === "OPTIONS") return new Response("ok", { headers: cors });
    try { return await fn(req); } catch (e) { console.error(e); return fail("internal_error", 500); }
  });
}
