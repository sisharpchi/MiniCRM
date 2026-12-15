# Backend implementation guide

## One vertical slice

Start with `POST /api/workspaces/{workspaceId}/contacts`. Use the [wire contract](api.md). Implement just enough of the [architecture](../architecture.md) for the scenario.

1. In `MiniCRM.Tests/Contacts/CreateContactTests.cs` exercise the real host with Identity and PostgreSQL. A member of A posts “  Lola  ” to B. Expect 403 and no inserted record. Repeat in A and expect 201, a Location and the trimmed name from GET.
2. In `MiniCRM.Api/Features/Contacts/ContactEndpoints.cs` register the authenticated group. Validate antiforgery. Derive the subject from the authenticated principal. Bind an allowlisted body and pass cancellation. Keep transport results here.
3. In `MiniCRM.Application/Features/Contacts/ContactService.cs` use `CreateAsync(string userId, Guid workspaceId, CreateContactRequest request, CancellationToken ct)`. Await the persisted access check, normalize and validate, construct a Contact scoped to the verified workspace, save once and map a DTO. Return an explicit created, invalid or denied outcome.
4. Put stable entity rules in `MiniCRM.Domain/Entities/Contact.cs`. In `MiniCRM.Infrastructure/Data` configure the key, lengths and constraints and add a reviewed migration. In DI resolve `IAppDbContext` from the existing scoped `AppDbContext`. Do not construct a second context.
5. Add the GET projection with both IDs. Exercise the success, invalid name and foreign read through the browser. Confirm a workspace switch clears the view.

## Patterns to reuse

- Application owns `IWorkspaceAccess`, the single `IAppDbContext` and external contracts needed now. Infrastructure implements them. Identity-specific user and cookie machinery remains outside Application. Auth endpoints pass credentials to an Identity adapter without exposing its types.
- Project only required DTO fields. Use asynchronous operations and no tracking for reads. Bound page size, use deterministic order and pass CancellationToken to database and provider calls. After dispatch, finalize delivery state with a bounded server token independent of the browser disconnect.
- A single save suffices for simple writes. Use an explicit atomic operation for multi-step capture, closure, invite redemption and quota reservations. Do not keep a database transaction open while contacting a provider. Map only known constraint failures to conflicts.
- Inject TimeProvider for expiry, reminders and close times. Map timestamps at the edge. Serialize amounts as invariant decimal strings. Enforce [business rules](../business/rules.md) on the server even for hidden UI controls.
- Keep expected failures local to the feature. Return [problem details](api.md) consistently. Log a correlation ID and a stable reason code for unexpected failures. Never echo raw database errors, provider payloads or secrets.
