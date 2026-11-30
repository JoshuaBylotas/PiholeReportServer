# Deploy the MCP endpoint to an isolated IIS application

This deployment keeps the working Pi-hole Report Server site untouched. Publish the MCP-enabled PR build to a new directory and run it in a dedicated IIS application pool. Do not copy over `C:\inetpub\sites\status`, stop the existing pool, or run `tools/deploy/Deploy-ToIis.ps1` for this rollout.

## URL and IIS layout

The MCP protocol endpoint is `https://status.bylotas.com/MCP/mcp`. `/MCP` is the IIS application path; `/mcp` is the application-local MCP route. For a child application, IIS sets `ASPNETCORE_APPL_PATH=/MCP`; the application calls ASP.NET Core `UsePathBase` with that prefix.

IIS cannot have two independent sites both own the exact same HTTPS host binding on port 443. Keep the existing site bound to `status.bylotas.com:443`. Add `/MCP` as a child IIS application beneath that site, point it at a new physical directory, and assign it a new dedicated application pool. This isolates the app process and files while preserving the existing site's binding and content. If policy requires a completely separate IIS site rather than a child application, it needs a distinct binding (for example a separate IP or port plus a reverse-proxy route); do not duplicate the existing binding.

The MCP child application is a separate instance of the app, not a reduced MCP-only binary. It also maps the Razor pages and `/healthz` within its own application path. Keep its IIS directory separate; configure its own app-pool settings. Do not enable it until its MCP key and required SQL/report settings are provisioned.

## 1. Build and publish

From a clean checkout of the PR branch after its tests are green:

```powershell
dotnet restore
dotnet test --configuration Release
dotnet publish src/PiholeReportServer/PiholeReportServer.csproj -c Release -o $env:TEMP\pihole-mcp-publish
```

Copy the published files additively to a new, empty location such as `C:\inetpub\sites\status-mcp`. Do not use `/MIR`, and do not target or clean the current site's directory. Grant the new app pool identity read/execute access to that new directory. Leave the current application's directory, app pool, and `/logs` data alone.

## 2. Create an isolated IIS child application

In IIS Manager, under the existing site for `status.bylotas.com`:

1. Add an application with alias `MCP` and physical path `C:\inetpub\sites\status-mcp`.
2. Create and assign a new application pool, for example `PiholeReportMcp`; do not reuse or recycle the existing `PiholeReportServer` pool as part of deployment.
3. Keep the existing site's `status.bylotas.com:443` binding unchanged. The child application inherits that host and TLS binding.
4. Set the new pool's environment variables for its own database/report configuration, `ASPNETCORE_APPL_PATH=/MCP`, and `Mcp__ApiKey`. Configure ASP.NET Core hosting for the new application as required by the installed Hosting Bundle.
5. Set `Mcp__Path=/mcp` (the default) so the external MCP URL is `/MCP/mcp`.

Set secrets using the secured IIS app-pool environment-variable mechanism approved for this host. Avoid machine-wide `Mcp__ApiKey`, because that would also flow into the existing site's worker and could unexpectedly enable MCP there. Never put the actual key in source control, command history, deployment logs, or chat. Preserve SQL credentials, Entra configuration, and data-protection settings for the existing app; do not copy or overwrite its settings as part of this separate deployment.

## 3. Verify and rollback

Before advertising the MCP URL, verify:

- `GET https://status.bylotas.com/MCP/healthz` returns `200` from the new application.
- Without an MCP key, `POST https://status.bylotas.com/MCP/mcp` returns `404`; after setting the new pool's key, requests without a key return `401`.
- A valid `X-Api-Key` can initialize the MCP session and list `list_reports` and `run_report`.
- `https://status.bylotas.com/` and its report pages continue to work.
- The existing app pool was not stopped or recycled and its directory and `/logs` were not changed.

For rollback, stop only `PiholeReportMcp` or remove only the `/MCP` child application in IIS. Leave the parent site, its binding, its application pool, its files, and its logs untouched.

Do not put the real key in a command transcript or paste it into chat. Rotate it by updating only the MCP app-pool setting and recycling only `PiholeReportMcp`.