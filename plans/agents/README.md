# Team agent briefs

Pick the file for your assignment. Each can be used as a standalone task brief. Pull main before starting and commit only the files you own. Keep the original offline demo usable during integration.

| Owner | Deliverable |
|---|---|
| [Mohamed](mohamed.md) | CSV import, Supabase, API persistence and deployment |
| [Joe](joe.md) | Eligibility, Jev scoring and ranked recommendations |
| [Ali](ali.md) | Claude email drafts and fallback |
| [Philip](philip.md) | Worklist and email review integration |
| [Tan](tan.md) | Demo recording and acceptance checks |

## Shared test

Run from the repository root with the .NET 8 SDK. No credentials are needed for the two offline examples.

    dotnet build ThisWeeks20.sln
    dotnet run --project src/ThisWeeks20.Api

In a separate PowerShell terminal run the following.

    $base = 'http://localhost:5186/api'
    Invoke-RestMethod "$base/health"
    Invoke-RestMethod "$base/rank" -Method Post -ContentType application/json -InFile docs/integration/request.json
    Invoke-RestMethod "$base/drafts" -Method Post -ContentType application/json -InFile docs/integration/draft.json

Expect two recommendations, one review and one email. The separate draft example returns subject, body and generatedBy = template. Keep personal data out of model inputs. Use only invented demo data. No automatic delivery or writes to Raiser’s Edge. Use Manage User Secrets on the API project locally and protected server environment variables in hosting. Keep all secret values out of Git, logs and browser assets.
