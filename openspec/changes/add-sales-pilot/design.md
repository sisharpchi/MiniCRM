## Context

A new repository has no deployed behavior to migrate. The [review](../../../docs/planning/review.md) separates decisions and assumptions. This change covers the first complete sales journey.

## Goals / Non-Goals

Make inquiry, human reply, scheduled work and outcome testable across isolated workspaces. Keep one deployment. Exclude payment processing, personal chat synchronization, general chatbots and enterprise role configuration.

## Decisions

| Owner | Interface and responsibility |
| --- | --- |
| Platform | `backend/MiniCRM.sln` and `MiniCRM.Api/Program.cs` follow [project references](../../../docs/architecture.md). Establish the authenticated session and token path first |
| Backend | `MiniCRM.Application/Features` calls scoped access, EF and provider contracts. `MiniCRM.Infrastructure/Data` enforces [tenant keys and concurrency](../../../docs/engineering/data.md) |
| Frontend | `frontend/src/features` uses [HTTP examples](../../../docs/engineering/api.md) to exercise empty, success, denied, conflict and offline behavior. Use [route guidance](../../../docs/engineering/frontend.md) |
| Integrations | Use [provider lifecycle](../../../docs/engineering/integrations.md). Capture transactionally. Commit human send intent before one provider call. Disable external AI processing until reviewed |
| Verification | Implement [case matrix](../../../docs/engineering/testing.md) for each group. Preserve artifacts free of customer data |

Choose a first-stage deal over a second lead entity to avoid duplicate ownership. Prefer a bounded synchronous send with durable state over a broker at pilot volume. A provider timeout can still leave uncertain delivery. Show it and require human reconciliation.

## Risks / Trade-offs

Team-wide visibility needs explicit owner acceptance. A dedicated bot may disrupt an existing integration. Qualify ownership before setup. Require an independent privacy review before live data. Failure to meet a time target changes release timing or declared scope.

## Migration Plan

Create the initial schema and seed stages when creating each workspace. Test blank install and restoration, use a staging bot and rehearse the [rollback procedure](../../../docs/engineering/operations.md). No customer import. Review release gates before onboarding.
