-- Pilot accounts, usage metering, feedback, notices and releases.
-- Every table has RLS on with no client policies: only the service role
-- (Svaram Cloud server code) reads or writes. No dictation text is stored
-- anywhere except feedback.last_dictation, which the user opts into.

-- Profiles: activity columns.
alter table public.profiles
  add column if not exists last_seen_at timestamptz,
  add column if not exists client_version text;

-- Usage: one row per proxied dictation.
create table if not exists public.usage_events (
  id bigint generated always as identity primary key,
  request_id uuid not null unique,
  user_id uuid not null references auth.users(id) on delete cascade,
  mode text,
  app_category text,
  model text not null,
  prompt_tokens integer not null default 0,
  output_tokens integer not null default 0,
  thinking_tokens integer not null default 0,
  audio_tokens integer not null default 0,
  audio_seconds numeric(8,3),
  speech_seconds numeric(8,3),
  ttfb_ms integer,
  total_ms integer not null,
  http_status integer not null,
  cost_usd_micros bigint not null default 0,
  client_version text,
  created_at timestamptz not null default now()
);
create index if not exists usage_events_user_created_idx on public.usage_events (user_id, created_at desc);
create index if not exists usage_events_created_idx on public.usage_events (created_at desc);
alter table public.usage_events enable row level security;

-- Feedback from the in-app button.
create table if not exists public.feedback (
  id bigint generated always as identity primary key,
  user_id uuid not null references auth.users(id) on delete cascade,
  message text not null check (char_length(message) between 1 and 4000),
  app_version text,
  os_version text,
  app_category text,
  error_codes text[] not null default '{}',
  recent_latency_ms integer[] not null default '{}',
  last_dictation text check (last_dictation is null or char_length(last_dictation) <= 8000),
  status text not null default 'open' check (status in ('open', 'resolved')),
  created_at timestamptz not null default now()
);
create index if not exists feedback_created_idx on public.feedback (created_at desc);
alter table public.feedback enable row level security;

-- Notices sent from the admin dashboard. user_id null means everyone.
create table if not exists public.notices (
  id bigint generated always as identity primary key,
  user_id uuid references auth.users(id) on delete cascade,
  title text not null check (char_length(title) between 1 and 120),
  body text not null check (char_length(body) between 1 and 1000),
  created_by uuid references auth.users(id) on delete set null,
  created_at timestamptz not null default now(),
  expires_at timestamptz
);
create table if not exists public.notice_reads (
  notice_id bigint not null references public.notices(id) on delete cascade,
  user_id uuid not null references auth.users(id) on delete cascade,
  read_at timestamptz not null default now(),
  primary key (notice_id, user_id)
);
alter table public.notices enable row level security;
alter table public.notice_reads enable row level security;

-- Releases for the update check. The newest row is the current release.
create table if not exists public.app_releases (
  id bigint generated always as identity primary key,
  platform text not null default 'macos' check (platform in ('macos', 'windows')),
  version text not null check (version ~ '^\d{1,4}(\.\d{1,4}){0,3}$'),
  min_supported text not null check (min_supported ~ '^\d{1,4}(\.\d{1,4}){0,3}$'),
  download_url text not null check (download_url ~ '^https://'),
  sha256 text not null check (sha256 ~ '^[0-9a-f]{64}$'),
  notes text not null default '',
  published_by uuid references auth.users(id) on delete set null,
  published_at timestamptz not null default now(),
  unique (platform, version)
);
alter table public.app_releases enable row level security;

revoke all on public.usage_events, public.feedback, public.notices, public.notice_reads, public.app_releases
  from public, anon, authenticated;

-- Seconds counted against the daily limit since midnight IST.
create or replace function public.usage_today_seconds(p_user_id uuid)
returns numeric
language sql
stable
security definer
set search_path = ''
as $$
  select coalesce(sum(coalesce(speech_seconds, audio_seconds, audio_tokens / 32.0)), 0)
  from public.usage_events
  where user_id = p_user_id
    and http_status < 400
    and created_at >= (date_trunc('day', now() at time zone 'Asia/Kolkata') at time zone 'Asia/Kolkata');
$$;

-- Inserts one usage row and returns this month's total model cost (IST month).
create or replace function public.record_usage_event(p_event jsonb)
returns bigint
language plpgsql
security definer
set search_path = ''
as $$
declare
  v_month_total bigint;
begin
  insert into public.usage_events (
    request_id, user_id, mode, app_category, model,
    prompt_tokens, output_tokens, thinking_tokens, audio_tokens,
    audio_seconds, speech_seconds, ttfb_ms, total_ms, http_status,
    cost_usd_micros, client_version
  ) values (
    (p_event->>'request_id')::uuid,
    (p_event->>'user_id')::uuid,
    p_event->>'mode',
    p_event->>'app_category',
    p_event->>'model',
    coalesce((p_event->>'prompt_tokens')::integer, 0),
    coalesce((p_event->>'output_tokens')::integer, 0),
    coalesce((p_event->>'thinking_tokens')::integer, 0),
    coalesce((p_event->>'audio_tokens')::integer, 0),
    (p_event->>'audio_seconds')::numeric,
    (p_event->>'speech_seconds')::numeric,
    (p_event->>'ttfb_ms')::integer,
    (p_event->>'total_ms')::integer,
    (p_event->>'http_status')::integer,
    coalesce((p_event->>'cost_usd_micros')::bigint, 0),
    p_event->>'client_version'
  )
  on conflict (request_id) do nothing;

  update public.profiles
     set last_seen_at = now(),
         client_version = coalesce(p_event->>'client_version', client_version)
   where id = (p_event->>'user_id')::uuid;

  select coalesce(sum(cost_usd_micros), 0) into v_month_total
  from public.usage_events
  where created_at >= (date_trunc('month', now() at time zone 'Asia/Kolkata') at time zone 'Asia/Kolkata');

  return v_month_total;
end;
$$;

revoke execute on function public.usage_today_seconds(uuid) from public, anon, authenticated;
revoke execute on function public.record_usage_event(jsonb) from public, anon, authenticated;
grant execute on function public.usage_today_seconds(uuid) to service_role;
grant execute on function public.record_usage_event(jsonb) to service_role;

-- Custom access token hook: copies the account status into the JWT so the
-- proxy can check it without a database call. Enable it in
-- Authentication > Hooks > Customize Access Token.
create or replace function public.custom_access_token_hook(event jsonb)
returns jsonb
language plpgsql
stable
set search_path = ''
as $$
declare
  v_status text;
  v_claims jsonb := event->'claims';
begin
  select case status
           when 'approved' then 'approved'
           when 'pending_approval' then 'pending_approval'
           else 'restricted'
         end
    into v_status
  from public.profiles
  where id = (event->>'user_id')::uuid;

  v_claims := jsonb_set(v_claims, '{svaram_status}', to_jsonb(coalesce(v_status, 'pending_approval')));
  return jsonb_set(event, '{claims}', v_claims);
end;
$$;

grant usage on schema public to supabase_auth_admin;
grant execute on function public.custom_access_token_hook(jsonb) to supabase_auth_admin;
revoke execute on function public.custom_access_token_hook(jsonb) from public, anon, authenticated;
grant select (id, status) on public.profiles to supabase_auth_admin;
drop policy if exists "auth admin reads status for token hook" on public.profiles;
create policy "auth admin reads status for token hook" on public.profiles
  as permissive for select to supabase_auth_admin using (true);
