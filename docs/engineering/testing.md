# Verification strategy

## Checks available now

Run [strict OpenSpec validation](specs.md), `node --check docs/prototype/demo.js` and the [walkthrough](../prototype/README.md). Check relative links, matching rule IDs, example totals and Markdown fences. Browser checks use synthetic data and should show no network requests. They do not prove persistence or tenancy.

## Checks when the application exists

Use xUnit for invariants and API integration, real disposable PostgreSQL for constraints and races, and Playwright for the browser. Start the host with test Identity accounts, a fixed clock and fakes for Telegram and OpenAI. Seed A with an Owner and Member, B with another Owner and matching customer names. Include one account with membership in both. Reset storage between cases. No paid or live provider calls in CI.

| Coverage | Required counterexample or assertion |
| --- | --- |
| W1–W3 | Unauthenticated 401, foreign workspace 403, foreign child 404, owner-only rejection, concurrent invite redemption, removal during assignment, cached tab after switch |
| C1–C2 | Blank and 201-character name fail. Shared phone warns. Note does not leave the CRM. Linked delete fails even after closure |
| D1–D3 | Unknown vs zero, excess fractional precision, wrong workspace stage, stale version, no terminal reopening, close racing new task |
| T1–T2, M1 | Freeze the [worked example](../business/rules.md). Assert exact boundaries, no double sums across task joins, cancelled task excluded and unassigned work visible |
| G1–G2 | Invalid secret, ignored command, group and non-text, same update concurrently and after restart, distinct simultaneous first messages and return after closure |
| G3 | No call on preview, changed text or role loses access, duplicate nonce/request, provider refusal, crash after dispatch, blocked automatic retry and acknowledgment |
| A1 | Foreign ID results in zero provider calls. Prompt injection has no effects. Quota race, timeouts, empty context, plain text output and manual fallback |
| Release | Fresh and previous schema, backup restore, keys after restart, throttling and sanitized diagnostics |

### Future command sequence

Run `dotnet build backend/MiniCRM.sln` then `dotnet test backend/MiniCRM.sln --no-build` from root. In frontend run `npm ci`, `npm run lint`, `npm run build` and `npx playwright test` against the disposable environment. Add these scripts and browser setup with the foundation. A containerized service in CI or a local disposable PostgreSQL instance is sufficient. Do not substitute in-memory EF for relational assertions.

Capture commit, environment, scenario, observed outcome and any skipped cases. A release needs the [handover record](../releases/pilot.md) in addition to green automation.
