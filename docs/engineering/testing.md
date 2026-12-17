# Verification strategy

## Checks available now

Run [strict OpenSpec validation](specs.md), `node --check docs/prototype/demo.js` and the [walkthrough](../prototype/README.md). Check relative links, matching rule IDs, examples and Markdown fences. The offline prototype demonstrates interaction with in-memory data. The application checks below exercise persistence and tenancy.

## Backend and browser checks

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

### Command sequence

Follow [local setup](local.md) to configure the disposable PostgreSQL service first. Run `dotnet build backend/MiniCRM.sln` then `dotnet test backend/MiniCRM.sln --no-build` from root. In frontend run `npm ci`, `npm run lint`, `npm run build` and `npm test`. The latter uses simulated responses. Run `npm run test:live` against the local test host to verify the real API and persistence. For the separate Node W1–W3 contract, run Vite on localhost:5173 and set `MINICRM_TEST_ORIGIN=http://localhost:5173` before running `node --test tests/access.test.mjs` from root. These checks create synthetic accounts and workspaces.

The full pilot API fixture uses both fake providers in one host with PostgreSQL. It verifies that assistance and review cause no sends, repeated confirmation has one provider effect, a follow-up can complete, a foreign workspace is denied and Today shows the exact Won amount. The browser provider cases exercise operator review, lookup and fallback with simulated responses. The live browser suite verifies the authenticated manual workflow at the HTTP and persistence boundary.

Capture commit, environment, scenario, observed outcome and any skipped cases. A release needs the [handover record](../releases/pilot.md) in addition to green automation.
