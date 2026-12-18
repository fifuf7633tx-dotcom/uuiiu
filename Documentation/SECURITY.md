# Security notes
- Client holds only URL + publishable anon key. `SUPABASE_SERVICE_ROLE_KEY` is injected into Edge Functions by Supabase and never leaves them.
- `SERVER_SHARED_SECRET` (>=16 chars) is shared between Edge Functions and the dedicated server only. Rotate with `supabase secrets set` + redeploy server.
- Tickets: `userId.room.exp.HMAC_SHA256`, 120 s lifetime, bound to a room code.
- Rotate keys immediately if any secret appears in logs or git history.
