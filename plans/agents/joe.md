# Joe | Ranking

Implement IDonorRanker in the Business project. Keep [the shared input and output](../../src/ThisWeeks20.Abstractions/Ranking.cs) stable. Coordinate the registration swap with Mohamed. Use [the fixture](../../docs/integration/request.json) immediately without a database.

Filter opt-outs and unreachable donors before scoring. Check recent contacts and flag conflicting payment evidence for review. No thank-you queue. Keep raw histories local. Derive approved numeric and categorical signals for Jev, configured server-side via Jev:ApiKey. Return up to limit unique IDs with consecutive ranks, action, reason code and supporting facts. Preserve the offline ranker if Jev is unavailable.

Use card_failed, lapsed, new_donor or volunteer_donor for outreach and verify_payment for review. Supported actions are email, call and review. Verify the fixture produces one review and one email. Test empty input, duplicate IDs, restrictions and donors with no email.
