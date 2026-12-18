# Dedicated server

Authoritative Netcode-for-GameObjects server (Linux, Unity Dedicated Server build). One process hosts many rooms.

Environment variables:

| Var | Purpose |
|---|---|
| `PORT` | UDP port (default 7777) |
| `SUPABASE_URL`, `SUPABASE_ANON_KEY` | Validate client JWTs + load profile (publishable key only) |
| `FUNCTIONS_URL` | optional, defaults to `$SUPABASE_URL/functions/v1` |
| `SERVER_SHARED_SECRET` | must equal the secret set on the Edge Functions; authorises match-result submission |
| `CONFIG_PATH` | optional path to `server.json` (default: next to the executable) |
| `DEV_ALLOW_UNAUTH=1` | LOCAL TESTING ONLY: accept clients without Supabase auth |

Run: `docker run -p 7777:7777/udp -e SUPABASE_URL=... -e SUPABASE_ANON_KEY=... -e SERVER_SHARED_SECRET=... <image>`
Open UDP 7777 on your firewall/host. Keep `SERVER_SHARED_SECRET` off the client and out of git.
