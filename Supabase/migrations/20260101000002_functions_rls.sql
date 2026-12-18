-- Triggers, trusted functions, RLS

-- New auth user -> profile, stats, wallet, starter skins
create or replace function public.handle_new_user() returns trigger
language plpgsql security definer set search_path = public as $$
declare uname text; n int := 0;
begin
  loop
    uname := 'Worm' || substr(replace(new.id::text,'-',''), 1, 6 + n);
    exit when not exists (select 1 from public.profiles where username = uname);
    n := n + 1;
  end loop;
  insert into public.profiles (id, username) values (new.id, uname);
  insert into public.player_stats (user_id) values (new.id);
  insert into public.player_wallet (user_id, coin_balance) values (new.id, 100);
  insert into public.coin_transactions (user_id, amount, reason, ref) values (new.id, 100, 'welcome', 'welcome');
  insert into public.player_inventory (user_id, item_id, item_type)
    select new.id, id, 'skin' from public.worm_skins where price = 0;
  return new;
end $$;
create trigger on_auth_user_created after insert on auth.users
  for each row execute function public.handle_new_user();

-- A player may only select a skin they own
create or replace function public.enforce_skin_owned() returns trigger
language plpgsql security definer set search_path = public as $$
begin
  if new.id <> old.id then raise exception 'id is immutable'; end if;
  if new.selected_skin is distinct from old.selected_skin and not exists (
    select 1 from public.player_inventory
    where user_id = new.id and item_id = new.selected_skin and item_type = 'skin') then
    raise exception 'skin not owned';
  end if;
  return new;
end $$;
create trigger profiles_skin_check before update on public.profiles
  for each row execute function public.enforce_skin_owned();

create or replace function public.touch_wallet() returns trigger language plpgsql as $$
begin new.updated_at := now(); return new; end $$;
create trigger wallet_touch before update on public.player_wallet
  for each row execute function public.touch_wallet();

-- ===== Trusted functions (service_role only) =====
create or replace function public.grant_coins(p_user uuid, p_amount integer, p_reason text, p_ref text default null)
returns bigint language plpgsql security definer set search_path = public as $$
declare bal bigint;
begin
  if p_amount = 0 then raise exception 'zero amount'; end if;
  begin
    insert into public.coin_transactions (user_id, amount, reason, ref) values (p_user, p_amount, p_reason, p_ref);
  exception when unique_violation then
    select coin_balance into bal from public.player_wallet where user_id = p_user;
    return bal; -- idempotent replay
  end;
  update public.player_wallet set coin_balance = coin_balance + p_amount where user_id = p_user
    returning coin_balance into bal;
  return bal;
end $$;

create or replace function public.purchase_skin(p_user uuid, p_skin text) returns jsonb
language plpgsql security definer set search_path = public as $$
declare sk public.worm_skins; bal bigint;
begin
  select * into sk from public.worm_skins where id = p_skin and is_available;
  if not found then return jsonb_build_object('error','skin_unavailable'); end if;
  if exists (select 1 from public.player_inventory where user_id=p_user and item_id=p_skin and item_type='skin') then
    return jsonb_build_object('error','already_owned');
  end if;
  select coin_balance into bal from public.player_wallet where user_id = p_user for update;
  if bal < sk.price then return jsonb_build_object('error','insufficient_funds'); end if;
  update public.player_wallet set coin_balance = coin_balance - sk.price where user_id = p_user returning coin_balance into bal;
  insert into public.player_inventory (user_id, item_id, item_type) values (p_user, p_skin, 'skin');
  insert into public.coin_transactions (user_id, amount, reason, ref) values (p_user, -sk.price, 'shop_purchase', p_skin);
  return jsonb_build_object('ok', true, 'balance', bal, 'skin', p_skin);
end $$;

create or replace function public.claim_daily_reward(p_user uuid) returns jsonb
language plpgsql security definer set search_path = public as $$
declare prev int; amt int; bal bigint; today date := (now() at time zone 'utc')::date;
begin
  perform 1 from public.player_wallet where user_id = p_user for update;
  if exists (select 1 from public.daily_rewards where user_id=p_user and reward_date=today) then
    return jsonb_build_object('error','already_claimed');
  end if;
  select reward_amount into prev from public.daily_rewards where user_id=p_user and reward_date = today - 1;
  amt := case when prev is null then 50 else least(prev + 10, 110) end;
  insert into public.daily_rewards (user_id, reward_date, reward_amount) values (p_user, today, amt);
  bal := public.grant_coins(p_user, amt, 'daily_reward', today::text);
  return jsonb_build_object('ok', true, 'amount', amt, 'balance', bal);
end $$;

-- Verified match results from the dedicated server. Idempotent per (match, user).
create or replace function public.submit_match_results(p_match uuid, p_duration integer, p_results jsonb)
returns jsonb language plpgsql security definer set search_path = public as $$
declare r jsonb; uid uuid; sc int; rk int; kl int; ln int; surv int; reward int; paid int := 0; skipped int := 0;
begin
  if p_duration < 5 or p_duration > 3600 then return jsonb_build_object('error','bad_duration'); end if;
  for r in select * from jsonb_array_elements(p_results) loop
    begin uid := (r->>'userId')::uuid; exception when others then skipped := skipped + 1; continue; end;
    sc := (r->>'score')::int; rk := (r->>'rank')::int; kl := (r->>'kills')::int;
    ln := (r->>'length')::int; surv := least((r->>'survival')::int, p_duration);
    -- anti-cheat plausibility bounds
    if sc < 0 or sc > p_duration * 400 + 500 or kl < 0 or kl > 200 or rk < 1 or rk > 30 then
      skipped := skipped + 1; continue; end if;
    if not exists (select 1 from public.profiles where id = uid) then skipped := skipped + 1; continue; end if;
    begin
      insert into public.match_history (user_id, match_id, score, rank, kills, worm_length, survival_time)
        values (uid, p_match, sc, rk, kl, ln, surv);
    exception when unique_violation then skipped := skipped + 1; continue; end;
    insert into public.leaderboard_entries (user_id, score, worm_length, match_id) values (uid, sc, ln, p_match)
      on conflict (match_id, user_id) do nothing;
    update public.player_stats set
      total_matches = total_matches + 1, total_kills = total_kills + kl,
      highest_score = greatest(highest_score, sc), longest_worm = greatest(longest_worm, ln),
      total_playtime = total_playtime + surv, best_rank = least(coalesce(best_rank, rk), rk)
      where user_id = uid;
    reward := least(250, 10 + sc / 100 + kl * 5 + greatest(0, 6 - rk) * 8);
    perform public.grant_coins(uid, reward, 'match_reward', p_match::text);
    paid := paid + 1;
  end loop;
  return jsonb_build_object('ok', true, 'paid', paid, 'skipped', skipped);
end $$;

create or replace function public.get_leaderboard(p_period text, p_limit integer default 50, p_user uuid default null)
returns table (rank bigint, user_id uuid, username text, avatar_url text, score integer, worm_length integer)
language sql security definer set search_path = public stable as $$
  with w as (
    select e.user_id, max(e.score) as score, max(e.worm_length) as worm_length
    from public.leaderboard_entries e
    where (case p_period
            when 'daily' then e.created_at >= now() - interval '1 day'
            when 'weekly' then e.created_at >= now() - interval '7 days'
            when 'monthly' then e.created_at >= now() - interval '30 days'
            else true end)
      and (p_period <> 'friends' or e.user_id = p_user
           or e.user_id in (select f.friend_id from public.friends f where f.user_id = p_user))
    group by e.user_id)
  select row_number() over (order by w.score desc, w.user_id), w.user_id, p.username, p.avatar_url, w.score, w.worm_length
  from w join public.profiles p on p.id = w.user_id
  order by 1 limit least(greatest(p_limit,1), 100);
$$;

revoke all on function public.grant_coins(uuid,integer,text,text) from public, anon, authenticated;
revoke all on function public.purchase_skin(uuid,text) from public, anon, authenticated;
revoke all on function public.claim_daily_reward(uuid) from public, anon, authenticated;
revoke all on function public.submit_match_results(uuid,integer,jsonb) from public, anon, authenticated;
revoke all on function public.get_leaderboard(text,integer,uuid) from public, anon, authenticated;
grant execute on function public.grant_coins(uuid,integer,text,text) to service_role;
grant execute on function public.purchase_skin(uuid,text) to service_role;
grant execute on function public.claim_daily_reward(uuid) to service_role;
grant execute on function public.submit_match_results(uuid,integer,jsonb) to service_role;
grant execute on function public.get_leaderboard(text,integer,uuid) to service_role;

-- ===== Row Level Security =====
alter table public.profiles enable row level security;
alter table public.player_stats enable row level security;
alter table public.player_inventory enable row level security;
alter table public.player_wallet enable row level security;
alter table public.coin_transactions enable row level security;
alter table public.worm_skins enable row level security;
alter table public.match_history enable row level security;
alter table public.leaderboard_entries enable row level security;
alter table public.daily_rewards enable row level security;
alter table public.room_metadata enable row level security;
alter table public.friends enable row level security;

-- Lock everything down, then grant minimum
revoke all on all tables in schema public from anon, authenticated;

grant select on public.profiles, public.worm_skins, public.leaderboard_entries to authenticated;
grant select on public.player_stats, public.player_inventory, public.player_wallet,
  public.coin_transactions, public.match_history, public.daily_rewards to authenticated;
grant select on public.room_metadata to authenticated;
grant update (username, avatar_url, selected_skin) on public.profiles to authenticated;
grant select, insert, delete on public.friends to authenticated;

create policy profiles_read on public.profiles for select to authenticated using (true);
create policy profiles_update_own on public.profiles for update to authenticated
  using (id = auth.uid()) with check (id = auth.uid());
create policy skins_read on public.worm_skins for select to authenticated using (is_available);
create policy stats_own on public.player_stats for select to authenticated using (user_id = auth.uid());
create policy inventory_own on public.player_inventory for select to authenticated using (user_id = auth.uid());
create policy wallet_own on public.player_wallet for select to authenticated using (user_id = auth.uid());
create policy cointx_own on public.coin_transactions for select to authenticated using (user_id = auth.uid());
create policy match_own on public.match_history for select to authenticated using (user_id = auth.uid());
create policy lb_read on public.leaderboard_entries for select to authenticated using (true);
create policy daily_own on public.daily_rewards for select to authenticated using (user_id = auth.uid());
create policy rooms_public_read on public.room_metadata for select to authenticated
  using (room_type = 'public' or owner_id = auth.uid());
create policy friends_own_read on public.friends for select to authenticated using (user_id = auth.uid());
create policy friends_own_add on public.friends for insert to authenticated with check (user_id = auth.uid());
create policy friends_own_del on public.friends for delete to authenticated using (user_id = auth.uid());
