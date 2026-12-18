// Pure validators (unit-tested in validate_test.ts)
export const USERNAME_RE = /^[A-Za-z0-9_]{3,16}$/;
export const SKIN_RE = /^skin_\d{2}$/;
export const ROOM_CODE_RE = /^[A-Z0-9]{5}$/;
export const PERIODS = ["global", "daily", "weekly", "monthly", "friends"] as const;

export function validUsername(s: unknown): s is string { return typeof s === "string" && USERNAME_RE.test(s); }
export function validSkin(s: unknown): s is string { return typeof s === "string" && SKIN_RE.test(s); }
export function validRoomCode(s: unknown): s is string { return typeof s === "string" && ROOM_CODE_RE.test(s); }
export function clampPlayers(n: unknown): number {
  const v = Math.floor(Number(n));
  if (!Number.isFinite(v)) return 30;
  return Math.min(30, Math.max(2, v));
}
const ALPHABET = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0/O/1/I
export function makeRoomCode(rand: (n: number) => number = (n) => crypto.getRandomValues(new Uint32Array(1))[0] % n): string {
  let s = ""; for (let i = 0; i < 5; i++) s += ALPHABET[rand(ALPHABET.length)];
  return s;
}
export function validMatchResults(results: unknown): boolean {
  if (!Array.isArray(results) || results.length < 1 || results.length > 30) return false;
  return results.every((r) => r && typeof r.userId === "string" &&
    Number.isInteger(r.score) && Number.isInteger(r.rank) && Number.isInteger(r.kills) &&
    Number.isInteger(r.length) && Number.isInteger(r.survival));
}
