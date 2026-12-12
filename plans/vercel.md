# Automatic deployments for This Week’s 20

Use the existing Vercel project. The repo includes [vercel.json](../vercel.json), [Dockerfile.vercel](../Dockerfile.vercel), a matching [Dockerfile](../Dockerfile) and [.dockerignore](../.dockerignore). One ASP.NET Core container serves the UI and APIs together. No additional GitHub Actions job, deploy hook, deployment token or separate frontend project is needed.

## One-time check by Mohamed

1. From the existing project, open **Settings → Git**. If the connected repository is already **Moh109/this-weeks-20**, keep that connection. If missing, the GitHub personal repo owner Moh109 must connect it and grant the Vercel GitHub app access to this repository. A collaborator with push permission cannot connect a personal repository. See [Vercel for GitHub](https://vercel.com/docs/git/vercel-for-github).
2. Confirm the Production environment tracks **main**, automatic production domain assignment is enabled, and no ignored-build rule skips main. Use the repository root, the **Container** framework and default build/output settings. Remove any prior static app/ root override. [Container configuration](https://vercel.com/docs/functions/runtimes/container)
3. In project Environment Variables, set **PORT** to **8080** for Production and Preview to match the ASP.NET listener. Redeploy once if a configuration change was made. Keep deployment protection on for team testing.
4. Every eligible push to main should create one Production deployment. Other branches retain Vercel’s default previews. Check the latest commit SHA in Deployments, verify Ready, and share the stable production URL for testing. A project linked only with the local Vercel CLI still requires a Git connection for automatic deployment.

If a teammate’s push fails to appear, inspect the commit’s Vercel check and the project’s deployment activity. Verify Git author access, GitHub app repository access and branch tracking. If the team already has a deployment job elsewhere, use only one trigger. For a broken release, roll back to the last verified deployment before fixing main.

## Credentials

The sample ranker can run without keys. Configure ConnectionStrings__Supabase on the server for shared storage. In-memory progress can disappear after scale-down or deployment and may differ across instances. Use synthetic event data only.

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

Expect health status `ok` and two recommendations with the sample ranker. For protected deployments, run these checks with authorized access. Open the same URL in a browser, click **Start Tuesday**, and verify the draft appears. Confirm that both /outreach-api.js and /card-draft.js load successfully. Check a synthetic action across two browsers before claiming shared progress. A successful page load alone does not test the API. See the [shared contract](../docs/integration/README.md).
