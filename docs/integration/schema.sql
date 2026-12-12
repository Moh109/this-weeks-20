-- Proposed Supabase/Postgres schema. Run once in an empty project.
-- Use a backend connection. No direct browser access or service key in the app.
create schema if not exists outreach;
revoke all on schema outreach from public, anon, authenticated;
set search_path = outreach, pg_catalog;

-- One transaction per set of four CSVs. Reuse the import on a matching content hash.
create table imports (
  import_id uuid primary key default gen_random_uuid(),
  content_hash text not null unique,
  as_of date not null,
  loaded_at timestamptz not null default now()
);
-- Only allowlisted columns. Drop display_name and zip before upload.
create table constituents (
  import_id uuid references imports, constituent_id text, constituent_type text,
  has_email boolean not null, has_phone boolean not null, do_not_solicit boolean not null,
  assigned_to text, first_gift_date date, first_gift_channel text, last_gift_date date,
  last_gift_amount numeric(14,2), gift_count integer, lifetime_giving_since_2024 numeric(14,2),
  largest_gift numeric(14,2), gave_fy25 boolean, gave_fy26 boolean, gave_fy27_so_far boolean,
  monthly_status text, monthly_amount numeric(14,2), giving_society_fy26 text,
  volunteer_hours_last_12_mo numeric, events_attended text,
  primary key(import_id,constituent_id)
);
create table appeals (
  import_id uuid references imports, appeal_code text, appeal_name text, channel text,
  starts date, fiscal_year text, primary key(import_id, appeal_code)
);
create table gifts (
  import_id uuid, gift_id text, constituent_id text not null, gift_date date not null,
  amount numeric(14,2) not null, payment_method text, appeal_code text, fund text,
  gift_type text, acknowledged boolean, acknowledged_on date,
  primary key(import_id,gift_id),
  foreign key(import_id,constituent_id) references constituents,
  foreign key(import_id,appeal_code) references appeals
);
create index gift_history on gifts(import_id,constituent_id,gift_date desc);
create table contact_log (
  import_id uuid, source_row integer, constituent_id text not null,
  date date not null, staff_role text, contact_type text, outcome text,
  primary key(import_id,source_row),
  foreign key(import_id,constituent_id) references constituents
);
create index contact_history on contact_log(import_id,constituent_id,date desc);

-- One saved list per import and week. Preserve it once Alicia starts work.
create table weekly_recommendations (
  import_id uuid, week_start date, constituent_id text, rank integer not null check(rank>0),
  reason_code text not null, reason text not null, action text not null
    check(action in ('email','call','review')), evidence jsonb not null,
  primary key(import_id,week_start,constituent_id), unique(import_id,week_start,rank),
  foreign key(import_id,constituent_id) references constituents
);
-- Append only. A draft is not a contact. Use a stable event_id on retries.
create table outreach_events (
  event_id uuid primary key default gen_random_uuid(), import_id uuid not null,
  week_start date not null, constituent_id text not null,
  event_type text not null check(event_type in
  ('drafted','opened_compose','email_sent_confirmed','call_attempted','call_connected','deferred','reviewed')),
  occurred_at timestamptz not null default now(), follow_up_on date,
  foreign key(import_id,week_start,constituent_id) references weekly_recommendations
);
reset search_path;
