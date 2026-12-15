# Working in MiniCRM

Build the smallest reliable workflow from inquiry to human reply and follow-up. Read [the handbook](docs/README.md) for the relevant area. Check [verified work](docs/planning/progress.md) and the actual source. Do not describe proposed behavior as shipped.

## Before editing

For delegated pilot delivery, follow the [team workflow](docs/engineering/team.md). Only the lead publishes reviewed tasks to the designated feature branch under the user's push authorization.

1. Inspect the working tree and preserve unrelated changes. Identify the requested scope and applicable [rules](docs/business/rules.md).
2. For pilot behavior read the [proposal](openspec/changes/add-sales-pilot/proposal.md), design, relevant scenario and [task group](openspec/changes/add-sales-pilot/tasks.md). After archive use the current capability spec and any newer change. Resolve contradictions in the same review.
3. Trace impacted contracts in [architecture](docs/architecture.md) and [HTTP](docs/engineering/api.md). For UI read the [design profile](docs/design-profile.md). Use the [project skills](docs/engineering/specs.md) where helpful.

## Implementation limits

- Use .NET 10 Minimal APIs and four production projects. Domain stays plain. Application references Domain and can query EF Core through one IAppDbContext. Infrastructure implements persistence, Identity and providers. Api composes and calls use cases directly.
- No controllers, FastEndpoints, MediatR, AutoMapper, generic repositories, custom Unit of Work, heavy DDD/CQRS, event sourcing, microservices or speculative infrastructure. Prefer plain methods, manual mapping, async I/O, cancellation and standard DI.
- React, TypeScript and Vite by feature. Use Tailwind and shadcn/ui, local state and shared controls. Include keyboard, mobile, localized strings and failure states. Keep the offline demo independent of production code.
- Check membership and role server-side for every workspace action. Scope every relation, count, write and provider input. Use database constraints, UTC instants and decimal money. No credentials, customer text or identifying logs in source or evidence.
- AI is optional and cannot act. Human review and separate confirmation are required for each reply. Keep external calls faked in tests. Never contact a real customer as part of development.

## Finish

Write or adapt a test from the scenario, see it fail for the intended reason, implement the smallest change and run the [relevant checks](docs/engineering/testing.md). For documentation run strict spec validation and check links and examples. Tick only verified task boxes. Report checks run, failures, skipped checks and remaining decisions. Avoid unrelated refactors, weakened tests and invented completion claims.
