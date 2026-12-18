import { admin, authUser, fail, isTrustedServer, json, rateLimit, readJson, serve } from "../_shared/util.ts";
import { clampPlayers, makeRoomCode, validRoomCode } from "../_shared/validate.ts";

const host = () => Deno.env.get("GAME_SERVER_HOST") ?? "127.0.0.1";
const port = () => Number(Deno.env.get("GAME_SERVER_PORT") ?? "7777");
const STALE_MS = 60_000;

async function newRoom(ownerId: string, type: "public" | "private", max: number) {
  const db = admin();
  for (let i = 0; i < 8; i++) {
    const code = makeRoomCode();
    const { data, error } = await db.from("room_metadata").insert({
      room_code: code, room_type: type, owner_id: ownerId, max_players: max,
      server_host: host(), server_port: port(), status: "open",
    }).select("room_code,room_type,max_players,server_host,server_port").single();
    if (!error) return data;
  }
  return null;
}
type RoomRow = { room_code: string; room_type: string; max_players: number; server_host: string; server_port: number };

/** Short-lived join ticket: userId.roomCode.exp.HMAC-SHA256(secret). The dedicated server verifies it locally. */
async function makeTicket(userId: string, roomCode: string): Promise<string> {
  const exp = Math.floor(Date.now() / 1000) + 120;
  const msg = `${userId}.${roomCode}.${exp}`;
  const key = await crypto.subtle.importKey("raw", new TextEncoder().encode(Deno.env.get("SERVER_SHARED_SECRET") ?? ""),
    { name: "HMAC", hash: "SHA-256" }, false, ["sign"]);
  const sig = new Uint8Array(await crypto.subtle.sign("HMAC", key, new TextEncoder().encode(msg)));
  return `${msg}.${Array.from(sig).map((b) => b.toString(16).padStart(2, "0")).join("")}`;
}
const conn = async (r: RoomRow, userId: string) =>
  ({ ok: true, roomCode: r.room_code, roomType: r.room_type, maxPlayers: r.max_players, host: r.server_host, port: r.server_port,
     ticket: await makeTicket(userId, r.room_code) });

serve(async (req) => {
  const body = await readJson(req);
  const db = admin();

  // ---------- Dedicated-server actions ----------
  if (typeof body.action === "string" && body.action.startsWith("server_")) {
    if (!isTrustedServer(req)) return fail("forbidden", 403);
    if (body.action === "server_get_room") {
      if (!validRoomCode(body.roomCode)) return fail("invalid_room");
      const { data } = await db.from("room_metadata").select("*").eq("room_code", body.roomCode).neq("status", "closed").maybeSingle();
      if (!data) return fail("room_not_found", 404);
      return json({ ok: true, roomType: data.room_type, ownerId: data.owner_id, maxPlayers: data.max_players });
    }
    if (body.action === "server_get_profile") {
      const { data } = await db.from("profiles").select("username,selected_skin").eq("id", String(body.userId)).maybeSingle();
      if (!data) return fail("profile_missing", 404);
      return json({ ok: true, username: data.username, selected_skin: data.selected_skin });
    }
    if (body.action === "server_update_room") {
      if (!validRoomCode(body.roomCode)) return fail("invalid_room");
      const status = ["open", "in_progress", "closed"].includes(String(body.status)) ? body.status : "open";
      await db.from("room_metadata").update({
        current_players: Math.max(0, Math.min(30, Number(body.players) | 0)), status, last_heartbeat: new Date().toISOString(),
      }).eq("room_code", body.roomCode);
      return json({ ok: true });
    }
    return fail("unknown_action");
  }

  // ---------- Player actions ----------
  const user = await authUser(req);
  if (!user) return fail("unauthorized", 401);
  if (!rateLimit(`mm:${user.id}`, 15, 60_000)) return fail("rate_limited", 429);

  if (body.action === "quick") {
    const fresh = new Date(Date.now() - STALE_MS).toISOString();
    const { data } = await db.from("room_metadata").select("*").eq("room_type", "public").in("status", ["open", "in_progress"])
      .gte("last_heartbeat", fresh).order("current_players", { ascending: false }).limit(20);
    const room = (data ?? []).find((r) => r.current_players < r.max_players);
    if (room) return json(await conn(room, user.id));
    const created = await newRoom(user.id, "public", 30);
    return created ? json(await conn(created, user.id)) : fail("no_room", 503);
  }
  if (body.action === "create") {
    const type = body.roomType === "private" ? "private" : "public";
    const created = await newRoom(user.id, type, clampPlayers(body.maxPlayers));
    return created ? json(await conn(created, user.id)) : fail("no_room", 503);
  }
  if (body.action === "join") {
    const code = String(body.roomCode ?? "").toUpperCase().trim();
    if (!validRoomCode(code)) return fail("invalid_room");
    const { data } = await db.from("room_metadata").select("*").eq("room_code", code).neq("status", "closed").maybeSingle();
    if (!data) return fail("room_not_found", 404);
    if (data.current_players >= data.max_players) return fail("room_full", 409);
    return json(await conn(data, user.id));
  }
  if (body.action === "list") {
    const { data } = await db.from("room_metadata").select("room_code,current_players,max_players,status")
      .eq("room_type", "public").neq("status", "closed").gte("last_heartbeat", new Date(Date.now() - STALE_MS).toISOString()).limit(30);
    return json({ ok: true, rooms: data ?? [] });
  }
  return fail("unknown_action");
});
