# Mohamed | Storage and hosting

Own the import and event endpoints plus Supabase. Review [the proposed schema](../../docs/integration/schema.sql) and [Vercel instructions](../vercel.md). Keep the server connection in ConnectionStrings:Supabase. Coordinate changes in Program.cs. Use separate route modules where possible.

1. Import all four event CSVs using an allowlist. Remove display names and ZIP before upload. Reject missing permission flags. Keep ingestion idempotent.
2. Assemble one [DonorProfile](../../src/ThisWeeks20.Abstractions/Ranking.cs) per ID. Group gifts and contacts separately and resolve appeal codes. Invoke IDonorRanker once per run.
3. Agree on the following proposed routes with Philip before implementing them. POST /api/imports returns importId. GET /api/recommendations?importId=... returns profiles and recommendations. POST /api/outreach records Alicia’s confirmed outcome against the saved run. GET /api/dashboard summarizes confirmed events only. These routes are not implemented in the starter.
4. Verify repeat imports, opt-out filtering and that opening an email never counts as sent. Share a tested deployment URL and commit with Tan. Protect the deployment before enabling shared data or paid models.

## Immediate persistence handoff for Mohamed’s agent

Philip owns the HTTP routes, in-memory implementation and app/index.html. Work in a separate Supabase adapter and migration so the two changes can land independently. This contract supersedes the proposed POST /api/outreach above for card status.

### Task 1 — Store weekly card status

Give each saved weekly list a stable listId (UUID) tied to its import and week. Return it alongside recommendations. Use the existing constituentId within that list. Enforce a unique (list_id, constituent_id) and verify membership before writing. Expose the following shape through the adapter. Do not store draft text or donor contact details.

- GET /api/lists/{listId}/statuses returns an array of saved changes, empty for a fresh demo list.
- PATCH /api/lists/{listId}/recommendations/{constituentId} receives {"status":"Called","outcome":"Left voicemail"} and returns one saved change.
- Saved change fields are constituentId, status, outcome (optional string) and updatedAt (UTC ISO timestamp). Valid statuses are "To do", "Called", "Emailed", "Deferred". Store one current value per card. No ranking edits. Repeated identical saves must not duplicate progress.
- Implement ThisWeeks20.Outreach.IOutreachStore with Task<IReadOnlyList<CardStatus>> ListAsync(Guid listId, CancellationToken ct) and Task<CardStatus> SaveAsync(Guid listId, string constituentId, StatusUpdate update, CancellationToken ct). The interface is coming in Philip’s next commit. Use a scoped registration for the database implementation when configured and retain the in-memory fallback.

### Task 2 — Verify integration

Coordinate the switch from the browser demo UUID to your saved listId with Philip. Test a call outcome, refresh and check the same record. A second list must remain untouched. Check that copying a draft never records a send. Preserve this status across backend restarts once Supabase is connected. Use synthetic data, server-only configuration and protected access. Do not expose database credentials to the browser.
