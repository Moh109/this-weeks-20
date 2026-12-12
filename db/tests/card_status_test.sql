-- Runs the same statements as PostgresOutreachStore against a scratch database.
-- psql -v ON_ERROR_STOP=1 -f db/migrations/001_weekly_lists_and_card_status.sql -f db/tests/card_status_test.sql
\set QUIET on
begin;
-- Create (or reuse) a list for an import and week.
insert into outreach.weekly_lists(import_key, week_start) values ('hash-A','2026-12-07')
  on conflict (import_key, week_start) do nothing;
insert into outreach.weekly_lists(import_key, week_start) values ('hash-A','2026-12-07')
  on conflict (import_key, week_start) do nothing;
do $$ begin assert (select count(*) from outreach.weekly_lists where import_key='hash-A') = 1, 'repeat import must reuse the list'; end $$;

insert into outreach.weekly_lists(import_key, week_start) values ('hash-B','2026-12-07');
insert into outreach.weekly_list_members
  select list_id, 'C106201', 1 from outreach.weekly_lists where import_key in ('hash-A','hash-B');
insert into outreach.weekly_list_members
  select list_id, 'C106234', 2 from outreach.weekly_lists where import_key='hash-A';

-- Fresh list has no saved changes.
do $$ begin assert (select count(*) from outreach.card_status) = 0, 'fresh list must be empty'; end $$;

-- Save: the adapter's upsert. Identical saves keep updated_at (no duplicate progress).
create temp table saved as
with up as (
  insert into outreach.card_status(list_id, constituent_id, status, outcome)
  select list_id, 'C106201', 'Called', 'Left voicemail' from outreach.weekly_lists where import_key='hash-A'
  on conflict (list_id, constituent_id) do update
    set status = excluded.status, outcome = excluded.outcome, updated_at = now()
    where outreach.card_status.status  is distinct from excluded.status
       or outreach.card_status.outcome is distinct from excluded.outcome
  returning updated_at)
select updated_at from up;
do $$ declare n int; begin
  -- Same save again: the WHERE clause skips the update, so nothing changes.
  insert into outreach.card_status(list_id, constituent_id, status, outcome)
  select list_id, 'C106201', 'Called', 'Left voicemail' from outreach.weekly_lists where import_key='hash-A'
  on conflict (list_id, constituent_id) do update
    set status = excluded.status, outcome = excluded.outcome, updated_at = now()
    where outreach.card_status.status  is distinct from excluded.status
       or outreach.card_status.outcome is distinct from excluded.outcome;
  get diagnostics n = row_count;
  assert n = 0, 'identical save must not write';
  assert (select count(*) from outreach.card_status) = 1, 'one row per card';
end $$;

-- A second list stays untouched.
do $$ begin assert (select count(*) from outreach.card_status s join outreach.weekly_lists l using(list_id)
  where l.import_key='hash-B') = 0, 'second list must be untouched'; end $$;

-- Writing a card that is not on the list fails (membership check).
do $$ begin
  begin
    insert into outreach.card_status(list_id, constituent_id, status)
    select list_id, 'C999999', 'Called' from outreach.weekly_lists where import_key='hash-A';
    raise exception 'non-member write was accepted';
  exception when foreign_key_violation then null; end;
end $$;

-- Invalid status is rejected.
do $$ begin
  begin
    update outreach.card_status set status = 'Sent';
    raise exception 'invalid status was accepted';
  exception when check_violation then null; end;
end $$;
rollback;
\echo 'card_status_test: all checks passed'
