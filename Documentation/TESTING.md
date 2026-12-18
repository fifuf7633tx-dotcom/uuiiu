# Test plan

Automated (CI `tests.yml`): Unity EditMode tests (simulation: turn limit, fixed speed, boost, food, collision/death/drops, spawn protection, wall death, input validation, ticket HMAC, skins), Deno unit tests for validators, `deno check` of Edge Functions, migrations applied to a local Supabase stack + `Tests/sql/rls_tests.sql` (RLS isolation, no direct wallet/stat writes, unowned skin rejected).

Manual checklist (not automated; tick when verified on real builds):
- [ ] Register / login / guest / guest upgrade / recovery email / session restore / logout
- [ ] Profile load, rename (duplicate + invalid names), skin select (owned only)
- [ ] Shop purchase (insufficient funds, already owned), transaction history, daily reward once per day
- [ ] Quick match from two independent clients lands in the same room; private room code join; full room rejected (30)
- [ ] Movement, body following (no gaps), boost + mass loss, food collection, death drops, respawn protection
- [ ] Head-on and head-to-body collisions agree on both clients
- [ ] Score/rank consistent across clients; match end results + coins; no rewards with 1 player
- [ ] Leaderboards (global/daily/weekly/monthly) show only verified results
- [ ] Reconnect: toggle airplane mode < 15 s resumes the same worm; server restart shows disconnect
- [ ] Android: joystick + boost multi-touch, notch safe area, 60 FPS on a 4 GB device (medium), battery
- [ ] Security: with a second account's JWT try reading another wallet via REST (must return 0 rows); try calling `rewards submit_match` without secret (403)
- [ ] Offline: launch with airplane mode, Play Offline from the login screen, all 3 difficulties, pause/resume, death + respawn, round end + auto restart, leave to login/menu
