# Pilot handover · unreleased

## Candidate evidence

The release remains in local rehearsal. The candidate includes workspace access, contacts and notes, a localized five-stage pipeline, protected Telegram intake and reviewed replies, follow-ups, Today totals and optional OpenAI assistance. The [delivery record](../planning/progress.md) identifies the checks for each task. See the [runbook](../engineering/operations.md) for the runtime and migrator images, configuration and rollback.

Local acceptance used synthetic accounts, isolated PostgreSQL and fake Telegram/OpenAI clients. Fresh migration and an upgrade from the prior schema succeeded. The recovery drill downgraded and reapplied the assistance migration, then restored an authenticated, AES-256-GCM-encrypted custom-format database backup into a fresh database. Chromium checked the deployed HTTPS build, the mobile contact dialog and session continuity after switching to the prior staging image and back on the same schema. A separate rehearsal preserved a session during wrapping certificate rotation. Database shutdown gave 503 on readiness and readiness recovered on restart.

## Go / no-go record

Add dated evidence, the candidate digest, environment and an accountable person in the private release record. The following gates concern the approved pilot environment and business.

- [ ] Product owner confirms channel fit, agreed scope, language, support contact and pilot terms.
- [ ] Data review covers notices, access, processors, storage locations, retention and requests.
- [ ] Engineering verifies the approved staging topology, access to protected secrets, backup destination, alert delivery and rollback against the environment's data and image.
- [ ] QA records the [acceptance cases](../engineering/testing.md) and a rehearsal with an approved dedicated test bot, including disconnect/reconnect and uncertain delivery recovery.
- [ ] Operator confirms dedicated bot control, TLS, rotation, AI settings, cost controls, fallback and alert ownership.
- [ ] Owner completes the workflow on their own phone and can describe when a reply leaves the system.

## Onboarding rehearsal

With test data, sign in, create the workspace and check its currency and clock. Issue a code to one intended teammate and confirm membership. Connect a dedicated test bot. Send it a private text, refresh the board, assign the deal and draft an answer. Read recipient and body aloud before confirming. Schedule a callback, mark it done, enter the value and close. Compare Today against the board. Show the manual path with assistance disabled.

The founder owns P0 validation, commercial terms, branding and the decision to invite the first business. Before rollout, name the incident owner, approve hosting and the test bot, complete the data review and verify team identities. Schedule the first feedback review when the pilot start is approved.

## Release note format

Use the running version, release date, supported devices and actual changes. Explain the first action a salesperson can take, the impact on existing records, known limitations, any required setup and where to ask for help. Link verified artifacts only. For a limited trial explicitly name missing integrations and explain the workaround. Never advertise planned billing or automation as delivered.

On exit, disconnect the bot deliberately, confirm the business's fallback destination, revoke invites and access, handle agreed exports or erasure and confirm backup expiry. Review missed follow-ups and payment intent before expanding.
