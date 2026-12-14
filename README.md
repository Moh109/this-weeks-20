# This Week's 20

**Team:** Alicia's Little Elves
**Problem:** Donors to call
**Built at:** Houston Claude Code Impact Lab, December 12, 2026
**Live demo:** https://this-weeks-20.vercel.app (synthetic data only) · health check: [/api/health](https://this-weeks-20.vercel.app/api/health)

| Live piece | What it does |
|---|---|
| **Jev** (TypeSafe) | Orders the week's 20 by how much a contact matters, from numbers only |
| **Claude** | Writes each email draft from the reason, tone and three numbers, with a name placeholder filled by the browser |
| **Supabase** | Saves each card's status so progress survives refreshes and restarts |
| **Vercel** | Hosts the page and the .NET API; keys stay server-side |

## Visual Studio quick start

[Team agent briefs and API smoke tests](plans/agents/README.md) · [Vercel handoff](plans/vercel.md)

POST /api/drafts accepts [approved signals](docs/integration/draft.json) and returns an editable offline template. The hosted [browser client](app/outreach-api.js) posts donor profiles to /api/rank and registers the returned list before loading saved progress.

Open [ThisWeeks20.sln](ThisWeeks20.sln) with the .NET 8 SDK and ASP.NET workload. Select **ThisWeeks20.Api** as the startup project and press F5. From a terminal, run the following at the repository root.

    dotnet build ThisWeeks20.sln
    dotnet run --project src/ThisWeeks20.Api

Open [the local app](http://localhost:5186/). The build copies the original [app/index.html](app/index.html) unchanged. Edit that file and rebuild. The hosted page uses API ranking with a labeled local fallback. Generate draft calls the hosted API when available. No database or keys are required.

- **Api** serves the page, GET /api/health and POST /api/rank.
- **Abstractions** defines [the ranking contract](src/ThisWeeks20.Abstractions/Ranking.cs).
- **Business** contains an offline example ranker for failed cards and lapsed giving. Replace its registration in Program.cs when the team ranker is ready.

Use [the sample request](docs/integration/request.json) to exercise the endpoint independently of the page. [Integration notes](docs/integration/README.md) include a proposed Supabase schema. Use synthetic data only.

For private settings, right-click the API project in Visual Studio and choose **Manage User Secrets**. Use server-side environment variables in hosted environments. Never place credentials in HTML, client JavaScript, launch profiles, tracked configuration or Git.

## In one line

On Tuesday, the part-time Donor Relations Coordinator gets the 20 donors worth contacting this week, each with the reason, the evidence and a ready email draft, while donor names never reach the AI.

## Who it's for

**Alicia, the part-time Donor Relations Coordinator** (persona in [`docs/PERSONA.md`](docs/PERSONA.md)). Alicia works Tuesday to Thursday. They come back after four days away to lists that arrive in pieces from scheduled emails and hand-pulled Raiser's Edge queries, during the busiest giving season of the year. With this tool, Alicia opens one screen that says what changed, who to contact each day and why, and drafts the first message.

Secondary user: the **Director of Development**, who can review progress and the five largest donor totals for the briefing period, month or fiscal year to date. The latest imported gift sets the end date. Contact flags tell the director which channels are on file.

## What it does

It reads the Raiser's Edge exports staff already run (donors, gifts, contact log), keeps names and ZIPs on this computer, and ranks up to 20 contacts. The sample API handles payment reviews, failed cards and lapsed donors. The offline fallback covers four groups in order:

1. failed monthly cards
2. lapsed donors (gave last year, not yet this year)
3. new donors
4. people who volunteer and give

For each donor, Alicia sees the latest gifts and the last contacts side by side, chooses to email or call, logs the outcome in one click, and exports a log to key into Raiser's Edge.

The built-in demo uses fictional names from the event. Importing a new donor list replaces the lookup. A payment conflict shows a warning and an editable, neutral draft. Alicia decides whether to follow up. **Make it shorter** uses phrase rules on the current draft in the browser and offers Undo. Already concise wording can stay unchanged.

## How to try it

1. Open [the hosted app](https://this-weeks-20.vercel.app/) with synthetic data only. Check for **API ranking** and **Weekly list connected**. For offline use, open `app/index.html` directly. Offline ranking uses different rules and progress lasts until reload.
2. Click **Start Tuesday**. Email or call each donor and pick an outcome.
3. Use **Download weekly list** for every ranked ID, reason, evidence and current status. For completed outreach only, use **Raiser's Edge log**. Also try **Thursday handoff** and the **Director** tab.
4. To rebuild from other exports: **Load new exports**, then pick the donors, gifts and contact-log CSVs. You can include the appeals CSV too.

Earlier command-line prototype with different ranking rules:

```
python donors/weekly_list.py sample-data
```

It writes `donors/output/weekly_list.csv`.

### Jev API key

Upcoming features call the Jev AI API (https://jevai.net). To set your key:

1. Copy `.env.example` to `.env` in the repo root: `cp .env.example .env`
2. Open `.env` and paste your key after `JEV_API_KEY=`

`.env` is in `.gitignore`, so your key stays on your machine. Never commit it or paste it into chats or issues.

## What's real and what's faked

**Works today:**

- Ranking the sample exports through the API or offline in the browser
- Names and ZIPs shown on screen only; ranking, drafting and Jev requests leave them out
- Optional Jev ordering and channel suggestions from saved results (Briefing tab switches to the team ranking)
- Tuesday briefing, a work list split by day, one-click outcomes, a Thursday handoff, and a Raiser's Edge contact-log CSV export
- Director tab with live counts from Alicia's clicks

**Faked or stubbed for the demo:**

- All donor data is the event's invented sample. Nothing connects to Raiser's Edge; Alicia sends from her own mail app and marks the email sent herself.
- If Claude or Jev is unavailable, the page falls back to template drafts and the rule-based order, and says so on screen.
- "Past weeks" on the Director chart are invented.
- The hosted demo registers the weekly list via POST /api/lists and restores the latest status for each card. The same export date and ranked IDs share a list across browsers. [Supabase](db/README.md) keeps progress across restarts when configured. In-memory fallback resets on restart. Use synthetic data only. Offline progress and draft edits last until reload.

**Data:** the event's invented sample files, with `display_name` and `zip` removed, in `sample-data/`.

## How it works

The hosted page uses GET /api/lists/{listId}/statuses and PATCH /api/lists/{listId}/recommendations/{constituentId}. See [the persistence brief](plans/agents/mohamed.md). A compatible extension adds Outlook and Gmail buttons. They pass the reviewed subject and body only, leaving the recipient blank. Opening or copying an email never marks it sent. The contact CSV reflects the latest call or confirmed email per card. Review and defer do not count as outreach. The draft request contains approved reason, tone and numeric signals only.

Drafts work the same way: the server drafts with Claude when `Anthropic:ApiKey` is set (Manage User Secrets locally, `Anthropic__ApiKey` on Vercel), and GET /api/health reports `drafting: "claude"` or `"template"`. Hosted, paid drafting also needs `Drafting__EnableClaude=true`; only set it where /api/drafts is behind access controls. Claude receives only the reason, tone and three numeric signals. A draft that breaks a rule (120 words, `[Name]`, signed Alicia, no payment-detail requests, no invented numbers), a timeout or a provider error returns the template, and `generatedBy` says which one you got. Checks: `dotnet run --project tests/ThisWeeks20.Drafting.Check` (add `-- --live` with `Anthropic__ApiKey` set for one paid call).

Hosted, the server ranks with Jev when `Jev__ApiKey` is set (defaults: TypeSafe's `https://api.typesafe.ai/v1/systemone`, model `jev-latest`; override with `Jev__BaseUrl` / `Jev__Model`). The rule-based ranker decides **who** is on the week's list, so the list and its saved progress stay the same on every load; Jev only decides the **order**, using derived numbers and categories (no names, ZIPs, free text or gift IDs). If Jev errors or takes over 8 seconds, the rule-based order is used. Opened as a file, the page uses saved Jev results instead; the Briefing tab switches between the two. Checks: `dotnet run --project tests/ThisWeeks20.Ranking.Check` (fake Jev server, no key needed).

To refresh after new exports:

```
python donors/build_pii.py <export zip>      # names for display: app/pii.local.js (git-ignored)
python donors/build_rows.py <export zip>     # de-identified rows
python donors/jev_rank.py donors/output/donor_rows.json --out donors/output/ranked_jev
python donors/embed_jev.py                   # put the results in the page
```

Do not share or commit `app/pii.local.js` or the export zip.

## What the food bank would need to use this

- A weekly Raiser's Edge export (constituents, gifts, contact log), run Monday morning
- Owner: the Donor Relations Coordinator; the Director of Development reviews progress
- Agreement on the rules: caps per bucket, and which signals staff trust most
- Contacts are still logged in Raiser's Edge by a person. Nothing writes back.

## What we'd build next

1. **Server-side import:** upload the four CSVs once, keep them in Supabase with an allowlist (names and ZIPs dropped), and serve `/api/imports`, `/api/recommendations` and a confirmed-events dashboard.
2. **Sign-in before paid features:** put staff login in front of `/api/drafts` and the site, then keep Claude and Jev on.
3. **A top-donors view for the CEO** (IDs plus totals, with names shown only locally).
4. Learn from outcomes: logged calls re-rank next week's list. Drafts get tuned to Alicia's own past emails.

## Team

- Muhammad (MOH) Shaikh: storage and hosting (Supabase, Vercel), Jev integration
- Philip Ochu: worklist page and browser integration
- Joe O'Bryant: Jev ranking
- Ali: Claude email drafting
- Tan: demo video and acceptance checks
