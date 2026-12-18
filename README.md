# Worm Arena Online

2D online multiplayer worm survival arena (original game, inspired by the general io-worm genre). Up to **30 real players per room**, server-authoritative gameplay.

**Stack:** Unity 6 (C#) · Netcode for GameObjects + Unity Transport · Unity Dedicated Server (Linux) · Supabase (Auth, Postgres + RLS, Edge Functions) · GitHub Actions (Android APK + server build).

> ## Honest status
> This repository was **written without access to a Unity editor, a Supabase project or a network**. Nothing here has been compiled, run, or built by the author. The C# was reviewed by hand (brace balance, API usage) and the TypeScript parses, but you must expect to fix a few compile or package-version errors on first open. Things that are explicitly **unverified**:
> Unity compile · Netcode API details for your exact NGO version · APK/server CI builds · multi-client play · Supabase migrations on a live DB · the hand-written `ProjectSettings.asset`. Use the checklist in `Documentation/TESTING.md`.
> Online rooms have no bots: every worm is a real connected player (a solo player earns no rewards, see Security). The separate **Offline mode** (below) uses computer worms for practice.

## Architecture
```
Android client ──HTTPS──► Supabase Auth + Edge Functions (profile, shop, rewards, leaderboard, matchmaking)
      │                                  ▲
      │ UDP (Netcode custom messages)    │ HTTPS + x-server-secret (service_role lives ONLY here)
      ▼                                  │
Dedicated Server (Linux, many rooms) ────┘   verifies signed join tickets, submits verified match results
```
* **Client sends only** a desired heading + boost flag (30 Hz). The **server** simulates movement (turn-rate limited, fixed speeds), food spawn/collection, collisions, death/respawn, score, match state. Clients can't set position, score, coins or speed.
* Snapshots (20 Hz, ~24 B/worm) carry head position/angle/mass; bodies are rebuilt client-side with the same follow-the-leader maths (`WormBody`). Food deltas and events are reliable messages. The local worm uses prediction + reconciliation; other worms are interpolated.
* Netcode custom named messages are used instead of spawned NetworkObjects, which keeps the simulation fully authoritative and prefab-free.
* Join flow: client calls `matchmaking` Edge Function (JWT) → gets server host/port + **HMAC-signed 2-minute ticket** → connects with the ticket → server verifies the signature locally, loads username/skin from Supabase, creates/joins the room. Reconnection: 15 s grace; the client auto-retries with a fresh ticket.
* Rewards: at match end the server posts results to `rewards` (`x-server-secret`); the SQL function `submit_match_results` re-checks plausibility, is idempotent per (match,user), updates stats/leaderboard and grants coins. Rewards need ≥ 2 players and ≥ 30 s (anti-farming).
* All art and audio is **generated procedurally at runtime** (24 skins, UI, sounds, music): original, no copyrighted assets, no binary files.

## Repository layout
`UnityProject/` Unity 6 project · `Supabase/` config, migrations, Edge Functions · `DedicatedServer/` Dockerfile + config · `Tests/sql` RLS tests (Unity tests live in `UnityProject/Assets/Tests/EditMode`) · `.github/workflows/` CI · `Documentation/`.

## Offline mode (no internet, no account)
Tap **Play Offline** on the login screen or main menu: choose name, skin and difficulty (Easy 8 / Normal 12 / Hard 18 computer worms). It runs the *same* `GameSimulation` locally inside the app (`ClientConnection.Offline`, `Network/ClientConnection.Offline.cs`) and feeds the normal renderer/HUD, so movement, boost, food, collisions and respawn behave like online. Bots (`Network/OfflineBots.cs`) avoid walls and bodies, hunt food, and are bound by the same rules as players. 5-minute rounds restart automatically, pause really pauses, and there are no coins, leaderboards or Supabase calls. The app still needs `supabase_config.json` only for the online features; offline works without it. Online code paths never spawn bots.

## 1. Supabase setup
1. Create a project at supabase.com. Note the **Project URL**, the **publishable/anon key**, and the project ref. (Never put the service_role key in the client or in git.)
2. Install the Supabase CLI, then:
```bash
supabase login && supabase link --project-ref <ref>
supabase db push                       # runs Supabase/migrations (schema, RLS, functions, 24 skins)
```
3. Dashboard → Authentication → Providers: enable **Email** and **Anonymous sign-ins** (guest login). Optionally disable email confirmation while testing.
4. Secrets + functions:
```bash
SECRET=$(openssl rand -hex 32); echo "$SECRET"      # keep it; the game server needs the same value
supabase secrets set SERVER_SHARED_SECRET=$SECRET GAME_SERVER_HOST=<your.server.host> GAME_SERVER_PORT=7777
supabase functions deploy profile matchmaking rewards shop leaderboard --no-verify-jwt
```
(`--no-verify-jwt` is intended: the functions validate the user JWT themselves, and the dedicated server authenticates with the shared secret.)
5. Client config: copy `UnityProject/Assets/Resources/supabase_config.example.json` to `supabase_config.json` and fill URL + publishable key (git-ignored). CI writes it from secrets.

## 2. Unity project
* Unity **6000.0 LTS** (`ProjectVersion.txt` pins 6000.0.23f1 - change to an installed 6000.0.x). Modules: **Android Build Support (OpenJDK + SDK/NDK)** and **Linux Dedicated Server Build Support** (+ Linux Mono/IL2CPP).
* Open `UnityProject/` in Unity Hub. Packages (see `Packages/manifest.json`): Netcode for GameObjects 2.1.1, uGUI, Test Framework. If a version fails to resolve, pick the closest one in Package Manager.
* **Input handling must be "Both"** (Player Settings → Active Input Handling). The shipped `ProjectSettings.asset` is minimal and hand-written; if Unity complains, let it regenerate and set that option manually, plus Landscape orientation.
* Menu **WormArena → Create Boot Scene** (one empty scene is all that's needed: everything is created by `Bootstrap` at runtime).

## 3. Dedicated server
Build: menu **WormArena → Build Linux Dedicated Server** or the `dedicated-server-build.yml` workflow (artifact `WormArenaServer-linux.tar.gz`, GHCR image on `v*` tags). Run on a VPS with UDP 7777 open:
```bash
export SUPABASE_URL=https://<ref>.supabase.co SUPABASE_ANON_KEY=<publishable> SERVER_SHARED_SECRET=<same as functions>
./WormArenaServer.x86_64 -batchmode -nographics -server
```
or `docker run -p 7777:7777/udp -e ... <image>`. Tuning (arena size, food, match length, rooms): `DedicatedServer/Config/server.json`. Match `GAME_SERVER_HOST/PORT` secrets to the public address. Local dev: set `DEV_ALLOW_UNAUTH=1` on the server to accept `dev:<name>` tickets (never in production).

## 4. Android APK + GitHub Actions
Push the repo to GitHub and add **Settings → Secrets → Actions**:

| Secret | Use |
|---|---|
| `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD` | Unity activation for game-ci (see game-ci docs: "Activation") |
| `SUPABASE_URL`, `SUPABASE_ANON_KEY` | written into `supabase_config.json` at build time |
| `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASS` | release signing (`base64 -w0 release.keystore`); omit to get a debug-signed APK |

Run **Actions → Android APK → Run workflow**; download `WormArena-android-apk`. Tag `v1.0.0` to also publish a GitHub Release. Secrets are passed as masked parameters and never echoed. ARM64, min SDK 26 (Android 8.0), landscape, IL2CPP.

## 5. Gameplay / features
Offline practice vs computer worms · Menu (Quick Match, public room list, create/join private rooms with 5-char codes, customize, shop, leaderboards, profile, daily rewards, settings, logout) · lobby (players, ready, host start, auto-start countdown) · virtual joystick, boost, pause, quick chat, minimap, mini-leaderboard, ping/FPS/diagnostics · 7 food types incl. bonus/rare, death drops · boost costs mass · spawn protection · 24 skins (solid/stripe/dot patterns, eye styles, glow/sparkle/rainbow effects) saved in Supabase · coins, validated purchases, transaction history · global/daily/weekly/monthly/friends leaderboards (friends table exists; no friend-request UI yet) · low/medium/high graphics · English/Spanish for menu labels.

## 6. Security summary
RLS on every table (users read only their own wallet/inventory/stats/history; no client writes to balances, stats or leaderboard) · trusted SQL functions revoked from anon/authenticated · service_role only inside Edge Functions · JWT validated per request · server-secret (constant-time compare) for server actions · HMAC join tickets · input validation + per-user rate limits (in-memory per isolate; add gateway limits for scale) · server-side plausibility bounds on results · skin ownership enforced by DB trigger. Known limits: no per-IP limiting, no UDP-level DDoS protection, a client can still send raw valid inputs (aimbots/bots) which is inherent to the genre.

## 7. Known gaps / not done
Avatars are generated initials (no Supabase Storage upload UI; bucket not created) · no friend-request UI · no real-money purchases · localisation covers menu labels only · no automated multi-client test (manual checklist) · no URP (built-in 2D renderer is used for size/perf) · server is single-region; scale by running several servers behind different `GAME_SERVER_HOST` values (needs a server registry, not implemented).

## Troubleshooting
* *Guest login fails* → enable Anonymous sign-ins. * *"Backend not configured"* → missing `supabase_config.json`. * *Connect fails / bad_ticket* → `SERVER_SHARED_SECRET` differs between server and functions, or clocks are off by minutes. * *room_not_found* → the room was never created through `matchmaking`, or `GAME_SERVER_HOST` is wrong. * *Compile errors on NGO APIs* → check your NGO version's `CustomMessagingManager`/`NetworkConfig` docs. * *Black screen* → Input handling not "Both", or boot scene missing.
