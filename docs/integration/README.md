# Proposed ranking handoff

The [proposed schema](schema.sql) has not been deployed. Mohammed loads constituents and appeals first, then gifts and contact_log in one import. Convert yes/no to booleans, blanks to null, amounts to decimals and dates to ISO dates. Reject missing permission or channel flags. Number contact rows from 1 after the CSV header. Hash the four files in fixed order for retry safety. Keep schema access server-side.

Joe gets one RankingRequest per run. See [Ranking.cs](../../src/ThisWeeks20.Abstractions/Ranking.cs) and [request.json](request.json) (two synthetic profiles). Group gifts and contacts independently by constituent ID within one import. Enrich each gift with its appeal by code. Include complete histories through asOf, empty arrays for missing history. Never flatten gifts against contacts. The fixture uses December 8, 2026. Fiscal years begin July 1.

Proposed rules for the team to tune

- Exclude do-not-solicit and unreachable profiles. Preserve the prototype’s 30-day contact pause for outreach. Check permissions and channels again after ranking.
- No thank-you queue. Consider card_failed, lapsed, new_donor, volunteer_donor. Flag contradictory recent payment evidence as verify_payment with action review. Do not assume an issue was resolved.
- Return at most limit unique IDs, consecutive ranks starting at 1, one reason and dated evidence per recommendation. Prefer email when available, otherwise call. Never auto-send. Use constituent ID as the final tie-break.
- Keep histories internal. Jev receives only approved numeric or categorical signals. Claude drafts separately from approved facts. Omit identifiers beyond required donor IDs, names, ZIP, raw notes and contact details.
- Backend joins results to profiles and assigns Tue/Wed/Thu. Log actions separately. Opening compose never counts as sent. A subsequent gift does not prove recovery caused by outreach.

Illustrative result item for the fixture
{"constituentId":"C106237","rank":1,"reasonCode":"verify_payment","reason":"Failed-card flag overlaps a recent recurring gift. Verify before outreach.","action":"review","evidence":["Monthly status: Card failed","2026-12-08 recurring gift: $25"]}
