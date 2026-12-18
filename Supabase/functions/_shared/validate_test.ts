import { assert, assertEquals } from "https://deno.land/std@0.224.0/assert/mod.ts";
import { clampPlayers, makeRoomCode, validMatchResults, validRoomCode, validSkin, validUsername } from "./validate.ts";

Deno.test("username rules", () => {
  assert(validUsername("Worm_01")); assert(!validUsername("ab")); assert(!validUsername("bad name")); assert(!validUsername(5));
});
Deno.test("skin id", () => { assert(validSkin("skin_07")); assert(!validSkin("skin_7; drop")); });
Deno.test("room codes", () => {
  for (let i = 0; i < 200; i++) assert(validRoomCode(makeRoomCode()));
  assert(!validRoomCode("abcde"));
});
Deno.test("player clamp", () => { assertEquals(clampPlayers(99), 30); assertEquals(clampPlayers(0), 2); assertEquals(clampPlayers("x"), 30); });
Deno.test("match result shape", () => {
  const ok = [{ userId: "u", score: 10, rank: 1, kills: 0, length: 12, survival: 30 }];
  assert(validMatchResults(ok)); assert(!validMatchResults([])); assert(!validMatchResults([{ userId: "u" }]));
});
