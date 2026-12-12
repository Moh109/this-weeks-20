-- 001: weekly lists and card status (owner: Mohamed).
-- Lands independently of the proposed full schema in docs/integration/schema.sql.
-- Stores IDs, ranks and status only: no draft text, names or contact details.
-- Run once in Supabase (SQL editor) or with psql. Safe to re-run.
create schema if not exists outreach;
revoke all on schema outreach from public;
do $$ begin
  -- Supabase roles. Skipped on plain Postgres where they don't exist.
  if exists (select 1 from pg_roles where rolname = 'anon') then
    execute 'revoke all on schema outreach from anon, authenticated';
  end if;
end $$;

-- One saved list per import and week. import_key is the importId or the
-- content hash of the four CSVs, so re-importing the same files reuses the list.
create table if not exists outreach.weekly_lists (
  list_id    uuid primary key default gen_random_uuid(),
  import_key text not null check (length(import_key) between 1 and 128),
  week_start date not null,
  created_at timestamptz not null default now(),
  unique (import_key, week_start)
);

-- Membership is fixed when the list is saved. Ranking is never edited here.
create table if not exists outreach.weekly_list_members (
  list_id        uuid not null references outreach.weekly_lists on delete cascade,
  constituent_id text not null check (constituent_id ~ '^[A-Za-z0-9_-]{1,32}$'),
  rank           integer not null check (rank > 0),
  primary key (list_id, constituent_id),
  unique (list_id, rank)
);

-- One current value per card. The foreign key enforces list membership.
create table if not exists outreach.card_status (
  list_id        uuid not null,
  constituent_id text not null,
  status         text not null check (status in ('To do','Called','Emailed','Deferred')),
  outcome        text check (outcome is null or length(outcome) <= 200),
  updated_at     timestamptz not null default now(),
  primary key (list_id, constituent_id),
  foreign key (list_id, constituent_id)
    references outreach.weekly_list_members on delete cascade
);

-- Server-only access: block Supabase's browser APIs (no policies = no rows).
alter table outreach.weekly_lists        enable row level security;
alter table outreach.weekly_list_members enable row level security;
alter table outreach.card_status         enable row level security;
