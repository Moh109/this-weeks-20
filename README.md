# This Week's 20

**Team:** [team name]
**Problem:** Donors to call
**Built at:** Houston Claude Code Impact Lab, December 12, 2026

## In one line

Every Monday, the part-time Donor Relations Coordinator gets the 20 donors worth contacting this week, each with the reason, the evidence and a ready email draft, while donor names never reach the AI.

## Who it's for

**Alex, the part-time Donor Relations Coordinator** (persona in [`docs/PERSONA.md`](docs/PERSONA.md)). Alex works Tuesday to Thursday. They come back after four days away to lists that arrive in pieces from scheduled emails and hand-pulled Raiser's Edge queries, during the busiest giving season of the year. With this tool, Alex opens one screen that says what changed, who to contact each day and why, and drafts the first message.

Secondary user: the **Director of Development**, who gets a progress view.

## What it does

It reads the Raiser's Edge exports staff already run (donors, gifts, contact log), keeps names and ZIPs on this computer (they are never sent to an AI), and ranks this week's 20 contacts. In order:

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
- Names and ZIPs shown on screen only; Claude gets a `[[NAME:id]]` token, and Jev gets only listed fields with known values
- Tuesday briefing, a work list split by day, one-click outcomes, a Thursday handoff, and a Raiser's Edge contact-log CSV export
- Director tab with live counts from Alex's clicks

**Faked or stubbed for the demo:**

- Email drafts are written templates in Alex's voice. In the real build Claude writes them from IDs and numbers only (see "Copy prompt for Claude").
- "Past weeks" on the Director chart are invented.
- Progress lives in the browser and resets on reload.

**Data:** the event's invented sample files, with `display_name` and `zip` removed, in `sample-data/`.

## How it works

By default, saved results from the Jev model pick and order the 20 donors; **Original rules** on the Briefing tab switches back to plain code. Claude only does the writing. It sees a donor ID, a name token, the reason, and gift and contact details without names. The **What Claude sees** panel shows the exact data for each donor. Paste a reply containing the token into the draft and the name is filled in on screen.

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

1. **A top-donors view for the CEO** (IDs plus totals, with names shown only locally).
2. Learn from outcomes: logged calls re-rank next week's list. Drafts get tuned to Alex's own past emails.

## Team

- Muhammad (MOH) Shaikh: builder
- [Name], [what you did]
- [Name], [what you did]
