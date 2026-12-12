# Philip | Browser workflow

Own app/index.html and [the optional API client](../../app/outreach-api.js). The original page is unchanged. The client is served at /outreach-api.js and can be imported on the hosted page. The exported rank(request) and draft(profile, recommendation, tone) functions use the C# contracts, not the old browser row shape. Match records by constituentId. Keep the standalone file path offline.

Use Alicia, remove thank-you recommendations, and preserve an offline demo for Tan. Show eligibility and the reason behind each result. Generate on user action, handle timeouts, keep edits and show whether a template or Claude supplied the draft. Render returned text as text, never as HTML. Keep the recipient blank for lookup in Raiser’s Edge. Do not send automatically.

Only confirmed sends count as emails. Record draft opened, call attempted and call connected separately. Verify the director totals against recorded events and label any illustrative history. Confirm the event payloads with Mohamed.
