# Shared test site for This Week’s 20

Mohamed can use his existing Vercel account to give the team one URL for the page and .NET API. This is a deployment plan. No project, credentials or live URL have been created.

## Full demo on one origin

1. Add the following **Dockerfile.vercel** in the repository root. The [Vercel Container runtime](https://vercel.com/docs/functions/runtimes/container) is in beta on all plans. It can run the existing ASP.NET Core application without a Node adapter.

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /work
COPY src/ src/
COPY app/index.html app/outreach-api.js app/card-draft.js app/
RUN dotnet publish src/ThisWeeks20.Api/ThisWeeks20.Api.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /service
COPY --from=build /out/ ./
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
USER app
ENTRYPOINT ["dotnet", "ThisWeeks20.Api.dll"]
```

2. Exclude local artifacts from the build context via a root `.dockerignore` with `**/bin`, `**/obj`, `**/.env*`, `**/*.key`, `**/secrets.json` and `.git` on separate lines. Commit only reviewed project files. The API project copies the original HTML to the publish output.
3. Import **Moh109/this-weeks-20** from GitHub. Use repository root `.`, preset **Container**, production branch `main`. Clear any static build or output overrides. Set project variable **PORT=8080** in Preview and Production. Vercel defaults to 80 otherwise. The server must listen on the same port.
4. Deploy, check the Git commit shown by Vercel and share the verified deployment URL with the team. With this configuration pushes to main update Production. Use a separate branch for a Preview or test in a dedicated demo project. Check deployment status after pushes from other contributors.

## Credentials

The current sample ranker and page require **zero credentials**. Add keys only after the corresponding server integration exists. Use synthetic event data only.

- Locally, use Visual Studio **ThisWeeks20.Api → Manage User Secrets**. For hosted server code, use **Vercel → Project → Settings → Environment Variables → Secret**. Scope to trusted environments and redeploy after changes. [Vercel secret settings](https://vercel.com/docs/environment-variables/sensitive-environment-variables)
- Proposed pairs for .NET configuration are `Jev:ApiKey` → `Jev__ApiKey`, `Anthropic:ApiKey` → `Anthropic__ApiKey`, and `ConnectionStrings:Supabase` → `ConnectionStrings__Supabase`. Confirm names with each integration owner. Never put values in Git, Docker build arguments, client HTML, logs, browser extensions or screenshots.
- Before enabling paid APIs or a shared database, restrict access to the trusted team. Keep keys out of untrusted previews. Store durable data in Supabase rather than the container filesystem.

## Smoke test from repo root

```powershell
$base = Read-Host 'Deployment URL without trailing slash'
Invoke-RestMethod "$base/api/health"
$body = Get-Content docs/integration/request.json -Raw
Invoke-RestMethod "$base/api/rank" -Method Post -ContentType application/json -Body $body
```

Expect health status `ok` and two recommendations with the sample ranker. For protected deployments, run these checks with authorized access. Open the same URL in a browser, click **Start Tuesday**, and verify the draft appears. The original page still ranks in the browser. A successful page load alone does not test the API. When connecting it, use a relative `/api/rank` URL and the [shared contract](../docs/integration/README.md).

## Fast fallback if the container build stalls

Create a separate UI-only Vercel project. Choose **Root Directory** `app`, **Framework** Other, empty build command and output directory `.`. The self-contained page runs from the sample CSVs with no keys. Label this link **UI only** and test the API locally until the full deployment is ready. [Static build settings](https://vercel.com/docs/builds/configure-a-build)
