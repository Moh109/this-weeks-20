# Card status storage (Supabase)

Owner: Mohamed. Saves each weekly list and one current status per card, so progress survives refreshes and backend restarts. Stores IDs, ranks and status only: no drafts, names or contact details.

## What's here

| File | Purpose |
|---|---|
| `db/migrations/001_weekly_lists_and_card_status.sql` | Tables `outreach.weekly_lists`, `weekly_list_members`, `card_status`. Safe to re-run. RLS on, no browser access. |
| `db/tests/card_status_test.sql` | SQL checks: repeat import, no duplicate progress, second list untouched, membership, valid statuses. |
| `src/ThisWeeks20.Storage/` | `PostgresOutreachStore` (implements `IOutreachStore`), `PostgresWeeklyListStore`, in-memory list fallback, DI registration. |
| `src/ThisWeeks20.Api/ListEndpoints.cs` | `POST /api/lists`, plus 404/400 mapping for storage errors. |
| `tests/ThisWeeks20.Storage.Check/` | End-to-end check of the C# adapter against a scratch database. |

## API

- `POST /api/lists` with `{"importKey":"<hash or importId>","weekStart":"2026-12-07","members":[{"constituentId":"C106201","rank":1}]}` returns `{"listId":"<uuid>"}`. The same importKey and week always return the same listId.
- `GET /api/lists/{listId}/statuses` and `PATCH /api/lists/{listId}/recommendations/{constituentId}` are Philip's routes. They use the database automatically when it's configured.
- A card that isn't on the list returns **404**. An invalid status returns **400**.

## Run it

**No database (default):** nothing to do. The in-memory stores are used.

**With Supabase:**

1. Create a Supabase project. In **SQL Editor**, paste and run `001_weekly_lists_and_card_status.sql`.
2. Copy the **Session pooler** connection string from **Connect** (port 5432) and convert it to Npgsql form: `Host=...pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<ref>;Password=...;SSL Mode=Require`.
3. Locally: `dotnet user-secrets set "ConnectionStrings:Supabase" "<value>" --project src/ThisWeeks20.Api`
4. On Vercel: Project → Settings → Environment Variables → add **Sensitive** variable `ConnectionStrings__Supabase`, then redeploy.

Never put the value in Git, the browser, logs or screenshots.

## Check it

```
psql "<scratch db url>" -v ON_ERROR_STOP=1 -f db/migrations/001_weekly_lists_and_card_status.sql -f db/tests/card_status_test.sql
dotnet run --project tests/ThisWeeks20.Storage.Check -- "<scratch Npgsql connection string>"
```

Expect `all checks passed` from both.

## Page change for Philip

In `restoreProgress()`, replace the random `crypto.randomUUID()` list id with:

```js
const res = await fetch("/api/lists", {method:"POST", headers:{"Content-Type":"application/json"},
  body: JSON.stringify({importKey: key.replace(/[^A-Za-z0-9:_-]/g,"").slice(0,128), weekStart: SINCE.to,
    members: WEEK.map((r,i)=>({constituentId:r.id, rank:i+1}))}), signal: AbortSignal.timeout(5000)});
const {listId: id} = await res.json();
```
