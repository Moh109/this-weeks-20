# Mohamed | Storage and hosting

Own the import and event endpoints plus Supabase. Review [the proposed schema](../../docs/integration/schema.sql) and [Vercel instructions](../vercel.md). Keep the server connection in ConnectionStrings:Supabase. Coordinate changes in Program.cs. Use separate route modules where possible.

1. Import all four event CSVs using an allowlist. Remove display names and ZIP before upload. Reject missing permission flags. Keep ingestion idempotent.
2. Assemble one [DonorProfile](../../src/ThisWeeks20.Abstractions/Ranking.cs) per ID. Group gifts and contacts separately and resolve appeal codes. Invoke IDonorRanker once per run.
3. Agree on the following proposed routes with Philip before implementing them. POST /api/imports returns importId. GET /api/recommendations?importId=... returns profiles and recommendations. POST /api/outreach records Alicia’s confirmed outcome against the saved run. GET /api/dashboard summarizes confirmed events only. These routes are not implemented in the starter.
4. Verify repeat imports, opt-out filtering and that opening an email never counts as sent. Share a tested deployment URL and commit with Tan. Protect the deployment before enabling shared data or paid models.
