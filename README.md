# This Week's 20

**Team:** [team name]
**Problem:** Donors to call
**Built at:** Houston Claude Code Impact Lab, December 12, 2026

## Visual Studio quick start

[Team agent briefs and API smoke tests](plans/agents/README.md) · [Vercel handoff](plans/vercel.md)

POST /api/drafts accepts [approved signals](docs/integration/draft.json) and returns an editable offline template. The [optional browser client](app/outreach-api.js) is ready for integration. The page does not call it yet.

Open [ThisWeeks20.sln](ThisWeeks20.sln) with the .NET 8 SDK and ASP.NET workload. Select **ThisWeeks20.Api** as the startup project and press F5. From a terminal, run the following at the repository root.

    dotnet build ThisWeeks20.sln
    dotnet run --project src/ThisWeeks20.Api

Open [the local app](http://localhost:5186/). The build copies the original [app/index.html](app/index.html) unchanged. Edit that file and rebuild. The page still uses its original browser ranking and draft logic. No database or keys are required.

- **Api** serves the page, GET /api/health and POST /api/rank.
- **Abstractions** defines [the ranking contract](src/ThisWeeks20.Abstractions/Ranking.cs).
- **Business** contains an offline example ranker for failed cards and lapsed giving. Replace its registration in Program.cs when the team ranker is ready.

Use [the sample request](docs/integration/request.json) to exercise the endpoint independently of the page. [Integration notes](docs/integration/README.md) include a proposed Supabase schema. Use synthetic data only.

For private settings, right-click the API project in Visual Studio and choose **Manage User Secrets**. Use server-side environment variables in hosted environments. Never place credentials in HTML, client JavaScript, launch profiles, tracked configuration or Git.

## In one line

Every Monday, the part-time Donor Relations Coordinator gets the 20 donors worth contacting this week, each with the reason, the evidence and a ready email draft, while donor names never reach the AI.

## Who it's for

**Alex, the part-time Donor Relations Coordinator** (persona in [`docs/PERSONA.md`](docs/PERSONA.md)). Alex works Tuesday to Thursday. They come back after four days away to lists that arrive in pieces from scheduled emails and hand-pulled Raiser's Edge queries, during the busiest giving season of the year. With this tool, Alex opens one screen that says what changed, who to contact each day and why, and drafts the first message.

Secondary user: the **Director of Development**, who gets a progress view.

## What it does

It reads the Raiser's Edge exports staff already run (donors, gifts, contact log), removes names and ZIPs as soon as they load, and ranks this week's 20 contacts. In order:

1. failed monthly cards
2. unthanked gifts
3. lapsed donors (gave last year, not yet this year)
4. new donors
5. people who volunteer and give

For each donor, Alex sees the latest gifts and the last contacts side by side, chooses to email or call, logs the outcome in one click, and exports a log to key into Raiser's Edge.

## How to try it

1. Download this repo and open `app/index.html` in Chrome, Edge or Safari. It works offline and nothing is uploaded.
2. Click **Start Tuesday**. Email or call each donor and pick an outcome.
3. Try **What Claude sees**, **Raiser's Edge log**, **Thursday handoff** and the **Director** tab.
4. To rebuild from other exports: **Load new exports**, then pick the donors, gifts and contact-log CSVs.

Command-line version of the same ranking:

```
python donors/weekly_list.py sample-data
```

It writes `donors/output/weekly_list.csv`.

## What's real and what's faked

**Works today:**

- Ranking the 20 donors from the exports, in the browser and in Python (same rules, same result)
- Names and ZIPs removed on load; the output is checked so no name column can leak
- Tuesday briefing, a work list split by day, one-click outcomes, a Thursday handoff, and a Raiser's Edge contact-log CSV export
- Director tab with live counts from Alex's clicks

**Faked or stubbed for the demo:**

- Email drafts are written templates in Alex's voice. In the real build Claude writes them from IDs and numbers only (see "Copy prompt for Claude").
- "Past weeks" on the Director chart are invented.
- Progress lives in the browser and resets on reload.

**Data:** the event's invented sample files, with `display_name` and `zip` removed, in `sample-data/`.

## How it works

Plain code does the choosing, so the same exports always give the same list. Claude only does the writing, and it only ever sees a donor ID, the reason and gift amounts and dates. The **What Claude sees** panel shows the exact data for each donor.

## What the food bank would need to use this

- A weekly Raiser's Edge export (constituents, gifts, contact log), run Monday morning
- Owner: the Donor Relations Coordinator; the Director of Development reviews progress
- Agreement on the rules: caps per bucket, and which signals staff trust most
- Contacts are still logged in Raiser's Edge by a person. Nothing writes back.

## What we'd build next

1. **Show names on screen, never to Claude.** The food bank told us it's fine for the app to show PII locally as long as it doesn't go over the wire to Claude. Plan: keep the full export in a local SQLite file, swap each name for a token (like `[[DONOR_7]]`) before anything goes to Claude, and swap the real name back into the draft on Alex's machine. Alex gets personal drafts, and Claude never sees a name.
2. **A top-donors view for the CEO** (IDs plus totals, with names shown only locally).
3. Learn from outcomes: logged calls re-rank next week's list. Drafts get tuned to Alex's own past emails.

## Team

- Muhammad (MOH) Shaikh: builder
- [Name], [what you did]
- [Name], [what you did]
