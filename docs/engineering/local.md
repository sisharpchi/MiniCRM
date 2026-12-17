# Local development

Use .NET SDK 10, Node 24 with npm, Docker Compose and the repository tool manifest. On a machine with multiple SDK installations, put the .NET 10 SDK installation first on PATH. Use a fresh shell in the repository root. The PowerShell example below sets temporary environment variables. Keep the generated password in a local password manager for the next start of the existing database volume. Do not regenerate it for the same volume.

~~~powershell
$env:POSTGRES_PASSWORD = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$env:ConnectionStrings__Default = "Host=127.0.0.1;Port=55438;Database=minicrm;Username=minicrm;Password=$env:POSTGRES_PASSWORD"
$env:MINICRM_TEST_DB = $env:ConnectionStrings__Default
$env:ASPNETCORE_ENVIRONMENT = 'Development'
docker compose up --wait -d
dotnet tool restore
dotnet build backend/MiniCRM.sln
dotnet ef database update --project backend/MiniCRM.Infrastructure --startup-project backend/MiniCRM.Api --no-build
dotnet test backend/MiniCRM.sln --no-build
dotnet run --project backend/MiniCRM.Api --no-build --urls https://localhost:7248
~~~

Use an existing development HTTPS certificate for localhost. The two health routes are `/health/live` and `/health/ready`. The latter requires a reachable database with migrations applied. The Compose file exposes only the development database on loopback. Never use a live server for integration tests.

In a separate shell in `frontend` run `npm.cmd ci`, `npm.cmd run lint`, `npm.cmd run build` and `npm.cmd run dev`. Open the printed localhost URL. The Vite dev server proxies API requests to the local API only. For browser tests install Chromium using `npx.cmd playwright install chromium` and run `npm.cmd test`. Stop the servers with Ctrl+C. Use `docker compose stop` to preserve the development volume.

For real integration checks use an isolated local database. The .NET tests create and drop uniquely named test databases using the dedicated test server account. `npm.cmd run test:live` exercises the running HTTPS API through a fresh localhost Vite proxy and creates synthetic records in the configured development database. Do not reuse that database for actual customers.

Registration is open locally in Development and Testing. Other environments deny new addresses by default. `Pilot__VerifiedEmails__0` and subsequent indexed entries restrict enrollment to an operator's list. An email allowlist alone cannot prove mailbox ownership. Do not expose enrollment publicly before a verified enrollment process exists. Sign-out invalidates all sessions for the account.

For an isolated production-image rehearsal, follow the [deployment runbook](operations.md) with a distinct Compose project and volumes. Keep the local developer database out of this exercise. Telegram and OpenAI test suites replace outbound adapters with synthetic providers.
