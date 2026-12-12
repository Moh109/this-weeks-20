# Ali | Drafting

Implement IEmailDrafter in Business. Register it in [DraftEndpoints.cs](../../src/ThisWeeks20.Api/DraftEndpoints.cs) and inject TemplateEmailDrafter as fallback. POST /api/drafts already works offline. Start with [the request](../../docs/integration/draft.json) and [contract](../../src/ThisWeeks20.Abstractions/Drafting.cs).

Only send the validated numeric and categorical fields to Claude. Keep Anthropic:ApiKey on the server. Support warm, formal and brief tones. Keep the message under 120 words. Use a name placeholder and sign as Alicia. Do not request payment details by email, invent giving facts or send anything. No thank-you or verification drafts.

Return subject, body and generatedBy. Use claude only on genuine provider success. On timeout, missing key or invalid model output return the template. Verify missing keys, blocked fields, invalid reasons and successful model generation separately. Do not enable public paid generation without access controls.
