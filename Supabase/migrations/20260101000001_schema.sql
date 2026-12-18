-- Worm Arena Online: core schema
create extension if not exists pgcrypto;

create table public.worm_skins (
  id text primary key,
  name text not null,
  image_url text,
  price integer not null check (price >= 0),
  rarity text not null check (rarity in ('common','rare','epic','legendary')),
  is_available boolean not null default true
);

create table public.profiles (
  id uuid primary key references auth.users(id) on delete cascade,
  username text not null unique check (username ~ '^[A-Za-z0-9_]{3,16}$'),
  avatar_url text,
  selected_skin text not null default 'skin_01' references public.worm_skins(id),
  created_at timestamptz not null default now()
);

create table public.player_stats (
  user_id uuid primary key references public.profiles(id) on delete cascade,
  total_matches integer not null default 0,
  total_kills integer not null default 0,
  highest_score integer not null default 0,
  longest_worm integer not null default 0,
  total_playtime integer not null default 0, -- seconds
  best_rank integer
);

create table public.player_inventory (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references public.profiles(id) on delete cascade,
  item_id text not null,
  item_type text not null default 'skin' check (item_type in ('skin','effect','eyes')),
  unlocked_at timestamptz not null default now(),
  unique (user_id, item_id, item_type)
);

create table public.player_wallet (
  user_id uuid primary key references public.profiles(id) on delete cascade,
  coin_balance bigint not null default 0 check (coin_balance >= 0),
  updated_at timestamptz not null default now()
);

create table public.coin_transactions (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references public.profiles(id) on delete cascade,
  amount integer not null,
  reason text not null,
  ref text,
  created_at timestamptz not null default now()
);
create unique index coin_tx_idempotency on public.coin_transactions (user_id, reason, ref) where ref is not null;
create index coin_tx_user_time on public.coin_transactions (user_id, created_at desc);

create table public.match_history (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references public.profiles(id) on delete cascade,
  match_id uuid not null,
  score integer not null,
  rank integer not null,
  kills integer not null default 0,
  worm_length integer not null default 0,
  survival_time integer not null default 0,
  created_at timestamptz not null default now(),
  unique (match_id, user_id)
);
create index match_history_user_time on public.match_history (user_id, created_at desc);

create table public.leaderboard_entries (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references public.profiles(id) on delete cascade,
  score integer not null,
  worm_length integer not null default 0,
  match_id uuid not null,
  created_at timestamptz not null default now(),
  unique (match_id, user_id)
);
create index lb_score on public.leaderboard_entries (score desc);
create index lb_time_score on public.leaderboard_entries (created_at desc, score desc);

create table public.daily_rewards (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references public.profiles(id) on delete cascade,
  reward_date date not null,
  reward_amount integer not null check (reward_amount > 0),
  unique (user_id, reward_date)
);

create table public.room_metadata (
  id uuid primary key default gen_random_uuid(),
  room_code text not null unique check (room_code ~ '^[A-Z0-9]{5}$'),
  room_type text not null default 'public' check (room_type in ('public','private')),
  owner_id uuid references public.profiles(id) on delete set null,
  current_players integer not null default 0 check (current_players >= 0),
  max_players integer not null default 30 check (max_players between 2 and 30),
  server_region text not null default 'default',
  server_host text,
  server_port integer,
  status text not null default 'open' check (status in ('open','in_progress','closed')),
  last_heartbeat timestamptz not null default now(),
  created_at timestamptz not null default now()
);
create index room_open_idx on public.room_metadata (status, room_type, current_players);

create table public.friends (
  user_id uuid not null references public.profiles(id) on delete cascade,
  friend_id uuid not null references public.profiles(id) on delete cascade,
  created_at timestamptz not null default now(),
  primary key (user_id, friend_id),
  check (user_id <> friend_id)
);
