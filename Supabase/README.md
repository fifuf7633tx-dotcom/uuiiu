# Supabase backend

See the root README for the full walkthrough. Quick reference:

```bash
supabase login && supabase link --project-ref <ref>
supabase db push                                   # migrations + seed skins
supabase secrets set SERVER_SHARED_SECRET=$(openssl rand -hex 32) \
  GAME_SERVER_HOST=<dedicated-server-host> GAME_SERVER_PORT=7777
supabase functions deploy profile matchmaking rewards shop leaderboard --no-verify-jwt
```
Dashboard: Authentication -> Providers -> enable Email and **Anonymous sign-ins** (guest login).
Local tests: `deno test Supabase/functions/_shared/` and `psql -f Tests/sql/rls_tests.sql`.
