# Deployment and recovery runbook

The [deployment Compose file](../../deploy/compose.yml) starts PostgreSQL privately and serves the React client and API from one HTTPS origin. The [Dockerfile](../../Dockerfile) has separate `runtime` and `migrator` targets. The runtime runs without root and uses a database role that can read and write application data. The one-shot migrator uses a separate role that owns the schema. The PostgreSQL bootstrap administrator is kept out of the app configuration. See the [pilot handover](../releases/pilot.md) for rollout gates.

## Configuration

| Item | Where and why |
| --- | --- |
| ConnectionStrings__Default | File in the web configuration directory. Use `Host=db;Database=minicrm;Username=minicrm_runtime` and the runtime password, with an explicit connection timeout |
| PILOT_PUBLIC_ORIGIN | Canonical public HTTPS origin used to construct Telegram's webhook URL. Leave blank for an isolated rehearsal |
| Data Protection keys and wrapping key | Persist outside disposable containers, restrict access, encrypt at rest and keep recovery material separately |
| PILOT_ASSISTANCE_ENABLED, PILOT_OPENAI_MODEL, Assistance__ApiKey | Server opt-in, model and file-backed secret. A workspace owner must also enable assistance |
| Telegram connection secrets | Protected per workspace. Redact provider client URL paths and headers |
| Backups | Separate encrypted destination with defined retention, access logging and restore credentials |

Copy the [environment example](../../deploy/pilot.env.example) outside the repository and set absolute paths. Provision these files before Compose starts.

| Directory | Files |
| --- | --- |
| `PILOT_DB_SECRETS` | `admin-password`, `migrator-password`, `runtime-password`. Generate a different value for each. The runtime secret also goes in the web connection string |
| `PILOT_WEB_CONFIG` | `ConnectionStrings__Default`, `Kestrel__Certificates__Default__Password` and `DataProtection__CertificatePassword`. Add `Assistance__ApiKey` only after processor approval. Add `Pilot__VerifiedEmails__0` and subsequent entries only for independently verified users |
| `PILOT_WEB_CERTS` | `tls.pfx` for the HTTPS endpoint and a separate `keys.pfx` for encrypting the Data Protection key ring |

Keep secrets outside the image build context. Restrict access to the files and named volumes. Ensure only the relevant container identities can read mounted files. The web image uses UID 1654. Give each environment distinct certificates, keys and database credentials. Keep the web key volume and wrapping certificate across deployments. During rotation provide the old certificate with `DataProtection__PreviousCertificatePath` and `DataProtection__PreviousCertificatePassword`. Retain it while any active key or retained recovery copy still uses it. See [ASP.NET Core key configuration](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview).

## Release sequence

1. CI checks specs, builds, tests against disposable PostgreSQL, runs Chromium and builds the runtime and migrator images. Pin both image digests and keep the previous working runtime digest.
2. Provision TLS, private database and key volumes, secrets and backups. Set `PILOT_HOST` to the certificate hostname. Compose uses it for request filtering and the internal health probe. Leave the bind address at loopback for a local rehearsal. For the documented direct HTTPS topology the app sees the client connection. A proxy setup needs a separate trusted-forwarding review.
3. Run the commands below from the repository root. Back up existing data before migrating. Inspect the generated SQL from the migrator image and check compatibility with the previous runtime. Schedule one migration at a time. There is no startup migration.
4. Check `/health/live` and `/health/ready`. Exercise the authenticated browser, scoped creates and denied cross-workspace requests. Rehearse the approved test-bot round trip only after its gate is signed off.
5. Record the digest and evidence. Collect content-free application logs and configure alert ownership for failed readiness, HTTP 5xx, provider failures, unresolved replies, quota usage and backup age. Review `Telegram reply finalized` and `Assistance` outcomes without logging request content.

~~~sh
docker compose --env-file /secure/pilot.env -f deploy/compose.yml --profile migration config --quiet
docker compose --env-file /secure/pilot.env -f deploy/compose.yml up -d --wait db
docker compose --env-file /secure/pilot.env -f deploy/compose.yml --profile migration build
docker compose --env-file /secure/pilot.env -f deploy/compose.yml run --rm migrate
docker compose --env-file /secure/pilot.env -f deploy/compose.yml up -d --wait web
~~~

For a promotion using published digests, pull the two configured images, omit the build and start with `--no-build`. Verify the configured hostname and TLS chain from a separate client. The internal health probe checks the service over loopback.

## Recovery drill

Propose daily encrypted database backups, a maximum 24-hour data loss window and a four-hour restoration target. Obtain the pilot owner's acceptance or choose tighter recovery before launch. Test a PostgreSQL custom-format dump and restore into a **fresh isolated database** using [pg_dump](https://www.postgresql.org/docs/current/app-pgdump.html) and [pg_restore](https://www.postgresql.org/docs/current/app-pgrestore.html). Never point the drill at production.

Disable outbound traffic first. Verify checksum and restore the matching protected keys. Compare tenant counts, constraints, representative records, decryption of a test credential and login. Recheck cross-workspace denial, expiry and deletion obligations. Measure elapsed time and newest recoverable record. Store the drill result privately with date and release identifier.

If a rollout fails, stop writes, record last successful commit and inspect schema compatibility. Roll back the image only when data remains compatible. Otherwise apply a reviewed forward repair or restore to a separate database, reconcile post-backup changes and obtain the incident owner's cutover decision. Reconcile Telegram receipts and outstanding attempts before reconnecting. Treat missing outbound evidence as uncertain. Never replay sends from a backup. Rotate exposed secrets at their source, invalidate affected sessions and verify the repair before reopening traffic.
