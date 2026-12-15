# Deployment and recovery runbook

Planned topology and release procedure. Commands assume the future solution, migrations, Compose file, lockfiles and CI exist. No environment is provisioned.

## Configuration

| Item | Where and why |
| --- | --- |
| ConnectionStrings__Default | Private PostgreSQL service, runtime account. Supply migration credentials separately |
| PublicOrigin | Canonical HTTPS origin used to build webhook URL. Never derive it from arbitrary Host headers |
| Data Protection keys and wrapping key | Persist outside disposable containers, restrict access, encrypt at rest and keep recovery material separately |
| OpenAI__ApiKey, OpenAI__Model, AI enabled and budget | Server configuration only. Require both environment and workspace enablement |
| Telegram connection secrets | Protected per workspace. Redact provider client URL paths and headers |
| Backups | Separate encrypted destination with defined retention, access logging and restore credentials |

Persist keys across deployments with the same application name per environment. Isolate test and production. See [ASP.NET Core key configuration](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview).

## Release sequence

1. CI checks docs and specs, restores locked dependencies, builds, tests against disposable PostgreSQL, runs browser journeys and builds one immutable image containing API plus static assets. Pin image digest and previous working release.
2. Provision TLS, trusted proxy forwarding, private database volume, key storage, configuration and backups. Validate `docker compose config --quiet`. Never print resolved secrets. Keep AI and bot disconnected in staging except isolated authorized tests.
3. Back up, review the migration SQL and compatibility with the previous build, run migrations once with the migration identity and deploy the candidate. Do not run competing schema upgrades on host startup.
4. Check `/health/live` for process health and `/health/ready` for compatible database access. Expose no internals. Exercise login, scoped create, cross-tenant refusal and a test-bot round trip in an approved test workspace. Confirm diagnostics contain no secrets. Check mobile display.
5. Record release evidence and enable pilot workspaces gradually. Watch 5xx rates, access failures, provider errors, unresolved deliveries, oldest pending update, quota usage and backup age. Assign someone to check daily during the pilot.

## Recovery drill

Propose daily encrypted database backups, a maximum 24-hour data loss window and a four-hour restoration target. Obtain the pilot owner's acceptance or choose tighter recovery before launch. Test a PostgreSQL custom-format dump and restore into a **fresh isolated database** using [pg_dump](https://www.postgresql.org/docs/current/app-pgdump.html) and [pg_restore](https://www.postgresql.org/docs/current/app-pgrestore.html). Never point the drill at production.

Disable outbound traffic first. Verify checksum and restore the matching protected keys. Compare tenant counts, constraints, representative records, decryption of a test credential and login. Recheck cross-workspace denial, expiry and deletion obligations. Measure elapsed time and newest recoverable record. Store the drill result privately with date and release identifier.

If a rollout fails, stop writes, record last successful commit and inspect schema compatibility. Roll back the image only when data remains compatible. Otherwise apply a reviewed forward repair or restore to a separate database, reconcile post-backup changes and obtain the incident owner's cutover decision. Reconcile Telegram receipts and outstanding attempts before reconnecting. Treat missing outbound evidence as uncertain. Never replay sends from a backup. Rotate exposed secrets at their source, invalidate affected sessions and verify the repair before reopening traffic.
