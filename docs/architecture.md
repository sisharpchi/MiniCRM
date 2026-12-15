# Architecture · one deployable backend

Keep independent business rules easy to test and one process easy to operate. The diagram shows **project references**. [System design](system-design.md) shows network calls.

~~~mermaid
flowchart TD
  Api[MiniCRM.Api] --> App[MiniCRM.Application]
  Api -->|composition only| Infra[MiniCRM.Infrastructure]
  Infra --> App
  Infra --> Dom[MiniCRM.Domain]
  App --> Dom
~~~

| Target under `backend/MiniCRM.sln` | Owns | Boundary |
| --- | --- | --- |
| `MiniCRM.Domain` | Plain C# Contact, Deal, FollowUpTask, Stage and membership rules | No project, EF, Identity or HTTP dependency |
| `MiniCRM.Application` | `Features/{Contacts,Deals,Tasks,Dashboard,Workspaces,Auth,Telegram,AI}`, plain use cases, DTOs, access checks and contracts | Domain plus EF Core library for queries. No concrete context, Npgsql, HTTP or Identity types |
| `MiniCRM.Infrastructure` | `Data/AppDbContext`, migrations, Identity persistence, membership queries, bot and AI clients, encryption | Implements Application boundaries. Owns PostgreSQL specifics |
| `MiniCRM.Api` | `Program.cs` and feature route groups, authentication, antiforgery, validation of HTTP shape, status mapping and DI | Only executable. Infrastructure reference used for startup and wiring only |
| `MiniCRM.Tests` | xUnit domain and API integration suites | Test-only references. Production never references it |

The frontend lives under `frontend/` with its own lockfile. Compose and CI configuration live at repository level when introduced. Create folders when they have content.

## Decisions and trade-offs

1. Keep one scoped `AppDbContext` backing Identity and `IAppDbContext`. Application can compose EF projections and call `SaveChangesAsync`. This trades persistence portability for fewer abstractions. Restrict vendor locking or unique-error handling to Infrastructure. Use narrow operations where ordinary queries cannot guarantee atomicity.
2. Group by feature inside the four projects. Use direct method calls, manual mapping and standard DI. Prefer one feature file per boundary while readable. A separate domain service needs an invariant that a single entity cannot express.
3. Keep one PostgreSQL database with composite tenant constraints. A missing predicate can still leak a list, so test lists, totals and relations with two tenants. See [data design](engineering/data.md).
4. Serve Vite output and the API from one origin. Use Identity cookies, explicit antiforgery checks and no bearer tokens in browser storage. A separate client platform would require a new authentication decision.
5. Store inbound updates and outbound attempts durably. Make one bounded provider call after recording intent. No background infrastructure for the pilot. If measured processing time or recovery needs exceed this model, review a durable queue separately.

## Simplicity limits

Use Minimal APIs, plain feature methods, EF Core, built-in validation and explicit results. Exclude controllers, FastEndpoints, MediatR, AutoMapper, generic repositories, custom Unit of Work, blanket interfaces, heavy CQRS/DDD, event sourcing, custom DI, microservices, brokers and Kubernetes. Keep Redis, Hangfire, SignalR, object storage and extra databases out until a measured requirement changes the decision.

For review, list project references and changed packages, inspect endpoint dependencies and trace one use case to SQL and back. Run the [tests](engineering/testing.md). A reference graph alone cannot catch an endpoint querying an adapter directly.
