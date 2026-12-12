# Vercel Container runtime (see plans/vercel.md). Builds the .NET API and serves the page.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /work
COPY src/ src/
COPY app/index.html app/outreach-api.js app/card-draft.js app/mcfb-logo.png app/
RUN dotnet publish src/ThisWeeks20.Api/ThisWeeks20.Api.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /service
COPY --from=build /out/ ./
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
USER app
ENTRYPOINT ["dotnet", "ThisWeeks20.Api.dll"]
