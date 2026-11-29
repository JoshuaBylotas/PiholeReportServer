# Deploy the MCP endpoint to IIS

The MCP patch is `mcp-deploy.patch`. Apply it only to a clean checkout of the current `main` branch; do not deploy from the original dirty working tree.

## 1. Prepare a clean release checkout

From a clean clone or a clean Git worktree at the intended `main` commit:

```powershell
git apply mcp-deploy.patch
dotnet restore
dotnet test --configuration Release
dotnet publish src/PiholeReportServer/PiholeReportServer.csproj -c Release -o $env:TEMP\pihole-report-publish
```

The patch intentionally does not include existing unrelated local edits. Commit or otherwise preserve the clean release separately before deployment. Do not use `-SkipTests` if tests fail.

## 2. Set the MCP key on the IIS host

The key is not generated or included in this patch. Create it without echoing the value, then use your approved secure admin process to add one app-pool environment variable named `Mcp__ApiKey`. For example, in an elevated PowerShell session where process-list/environment access is restricted to administrators:

```powershell
$bytes = [byte[]]::new(32)
[Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
$key = [Convert]::ToBase64String($bytes)
[Environment]::SetEnvironmentVariable('Mcp__ApiKey', $key, 'Machine')
Remove-Variable key,bytes
```

The app reads the environment variable at process start. If you store it machine-wide, verify that `Mcp__ApiKey` is not already defined for the IIS app pool, since an app-pool-specific value overrides machine scope. Do not use `setx` because it can echo secrets and truncate long values. Do not put the value in a deployment command transcript, source control, or appsettings file. Preserve the existing Entra and SQL app-pool settings.

For the file rollout, use an elevated PowerShell session on `WINSERVER03` and confirm the target path/pool first. Stop `PiholeReportServer`, copy the publish output to `C:\inetpub\sites\status` with a non-mirroring copy, re-assert `BUILTIN\IIS_IUSRS` read/execute access, then start the pool. Preserve the existing `/logs` directory. The repository's `tools/deploy/Deploy-ToIis.ps1` uses `/MIR`, so do not run it unchanged: it can delete `/logs` and it does not configure the MCP key.

## 3. Verify

- `GET https://status.bylotas.com/healthz` returns `200`.
- A POST to `https://status.bylotas.com/mcp` with no configured key returns `404`; after configuring the key, a POST with no key returns `401`.
- The same request with an incorrect `X-Api-Key` is rejected.
- The MCP client using the configured key can initialize and list the `list_reports` and `run_report` tools.
- Confirm ordinary Entra sign-in and report pages still work.

Do not put the real key in a command transcript or paste it into chat. Rotate it by updating the app-pool setting and restarting the application pool.