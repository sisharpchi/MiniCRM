---
name: minicrm-slice
description: Implement a requested MiniCRM feature slice across the .NET backend, React client or both, using its OpenSpec task and wire contract. Use for product code rather than the offline demo.
---

# Deliver a scoped slice

Identify the task, rule IDs and dependencies. Read [architecture](../../../docs/architecture.md), [API](../../../docs/engineering/api.md) and the applicable [backend](../../../docs/engineering/backend.md) or [frontend](../../../docs/engineering/frontend.md) guidance. If the foundation is missing, state the prerequisite and stay within the assigned scope.

Start from a concrete response and a denied path. Write the smallest failing scenario test. For database changes use a disposable PostgreSQL database and test foreign related IDs. For client changes exercise a stale response after workspace switch and keyboard access on a narrow screen.

Carry the verified workspace through each layer. Keep external effects behind fakes in tests. Implement only the agreed behavior and check [evidence requirements](../../../docs/engineering/testing.md). Record changed contract, migration impact, exact checks and unverified work. Tick only the completed scope.
