-- Run against a local Supabase DB after migrations: psql "$DB_URL" -v ON_ERROR_STOP=1 -f Tests/sql/rls_tests.sql
begin;
insert into auth.users (id, instance_id, aud, role, email) values
 ('00000000-0000-0000-0000-0000000000a1','00000000-0000-0000-0000-000000000000','authenticated','authenticated','a@test.dev'),
 ('00000000-0000-0000-0000-0000000000b2','00000000-0000-0000-0000-000000000000','authenticated','authenticated','b@test.dev');

do $$ begin
  assert (select count(*) from public.profiles) >= 2, 'profiles created by trigger';
  assert (select count(*) from public.player_inventory where user_id='00000000-0000-0000-0000-0000000000a1') = 3, 'starter skins';
  assert (select coin_balance from public.player_wallet where user_id='00000000-0000-0000-0000-0000000000a1') = 100, 'welcome coins';
end $$;

-- act as user A
set local role authenticated;
select set_config('request.jwt.claims', '{"sub":"00000000-0000-0000-0000-0000000000a1","role":"authenticated"}', true);

do $$ declare n int; begin
  select count(*) into n from public.player_wallet; assert n = 1, 'A sees only own wallet';
  select count(*) into n from public.player_inventory where user_id <> auth.uid(); assert n = 0, 'A cannot see B inventory';
end $$;

-- direct wallet/stat writes must be impossible
do $$ begin
  begin update public.player_wallet set coin_balance = 999999; assert false, 'wallet update allowed!';
  exception when insufficient_privilege then null; end;
  begin update public.player_stats set highest_score = 999999; assert false, 'stats update allowed!';
  exception when insufficient_privilege then null; end;
  begin perform public.grant_coins(auth.uid(), 1000, 'hack'); assert false, 'grant_coins callable!';
  exception when insufficient_privilege then null; end;
end $$;

-- cannot equip an unowned skin
do $$ begin
  begin update public.profiles set selected_skin = 'skin_24' where id = auth.uid(); assert false, 'equipped unowned skin!';
  exception when raise_exception then null; end;
end $$;
rollback;
