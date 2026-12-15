## Why

A service team needs to answer a private inquiry and keep the promised next step visible. The [product spec](../../../docs/SPEC.md) and [rules](../../../docs/business/rules.md) define a first pilot. No capability in this change is shipped.

## What Changes

Introduce a private team workspace, sales board and follow-ups, connect a dedicated Telegram bot and offer optional assistance. Require human confirmation for each outgoing reply. Exclude billing, personal chat import, bulk messaging, autonomous actions and configurable pipelines.

## Capabilities

### New Capabilities

- [workspace-access](specs/workspace-access/spec.md) — W1–W3, membership and permissions.
- [contact-records](specs/contact-records/spec.md) — C1–C2, customer history.
- [sales-pipeline](specs/sales-pipeline/spec.md) — D1–D3, opportunities and outcomes.
- [follow-ups](specs/follow-ups/spec.md) — T1–T2 and M1, tasks and reporting.
- [telegram-sales](specs/telegram-sales/spec.md) — G1–G3, capture and confirmed replies.
- [sales-assistance](specs/sales-assistance/spec.md) — A1, bounded summaries and drafts.

## Impact

Introduces a future .NET host, PostgreSQL schema, React client, Identity sessions, external processing, protected credentials and operational checks. See [design](design.md) and [task groups](tasks.md).
