# Frontend implementation guide

Build a React + TypeScript + Vite client using Tailwind and accessible shadcn/ui primitives. The [demo](../prototype/README.md) is a design instrument. Implement against the [API](api.md) and [design profile](../design-profile.md).

| Route under /w/:workspaceId | Primary UI | Important states |
| --- | --- | --- |
| /today | Totals and ordered overdue, today, upcoming and missing-work queues | Differentiate empty, unquoted and unavailable. Link counts to filtered records |
| /pipeline | Five stage lanes, source/search/follow-up filters, board/list | Empty lane, pagination per lane, stale move, cancel close |
| /deals/:id | Detail panel or full page, assignee, stage, tasks, notes and message thread | No chat on manual deals, inactive bot, read-only closed outcome |
| /contacts and /contacts/:id | Search, create/edit, detail, timeline, add note, new opportunity | Match warning, linked deletion, concurrent edit |
| /tasks | Due buckets, assignee, completed and cancelled history | Timezone label, no pending tasks, failed reschedule |
| /settings | Directory, invite, remove, bot status, AI setting | Restricted controls for Member, pending connect, revoked code |

Outside the workspace provide registration, login, workspace picker, create and join with code preview. A direct link checks the current session and memberships before fetching data. Never display a prior workspace while loading.

## State and boundaries

- `src/pages` composes features. `src/features` owns domain forms and requests. `src/components/ui` contains shared primitives. `src/lib` owns typed HTTP, errors, money, time and localization. Avoid a second design framework or a global store for one drawer.
- Keep the current record and non-sensitive filters in routes. Keep free-text search, drafts, preview proofs and CSRF tokens in memory. Abort stale requests. Scope all request keys to workspace and record. Drop late results after logout, revocation, switch or closing a composer.
- Represent amounts as strings for input and transport. Format grouped UZS without a floating point round trip. Interpret wall-clock input in the displayed workspace zone, never silently in the device zone. Render user and model text as plain text.
- Load per-locale resources for uz (Latin), ru and en. Let the pilot choose its reviewed language first. English is the demo copy. Make fallback visible during review. Keep language independent of currency, timezone and requested draft language.
- Confirm saved state before committing a board move visually. On conflict restore the lane, refetch and announce the change. Confirm terminal outcome with amount and pending-task count. Let a keyboard user perform every drag action through a menu.
- Draft generation cannot overwrite typed text without a choice. Preview shows the actual recipient, bot and exact text. Edits discard proof. Lock submission while pending. Query the existing request ID after disruption. Never render a green check for an unknown send.

## Acceptance

Test 360, 768 and 1280 px, keyboard only, zoom, long Cyrillic names, apostrophes in Uzbek and a large fractional UZS quote. Include 401, 403, 409, 429, offline, stale poll and empty results. The first task in each slice is an agreed example response and failure. See [testing](testing.md).
