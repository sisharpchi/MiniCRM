# HTTP contract · proposed v1

Same origin, JSON camelCase, HTTPS, opaque string identifiers, ISO 8601 instants with offsets and UTC responses. `W` below expands to `/api/workspaces/{workspaceId}`. No parallel unscoped CRM routes. For private routes use a secure Identity cookie. Obtain `X-CSRF-TOKEN` from the token endpoint before every sequence of browser mutations, including login and registration. Refresh after identity changes. Only the verified webhook uses its own authentication.

## Conventions

- Private success responses use `Cache-Control: no-store`. GET and updates return 200 unless stated. POST creating a resource returns 201 with its ID and a Location when readable by ID. Empty success returns 204. Never log request content or query values.
- Lists return `{items, nextCursor}`. Default limit 25, maximum 100. A null cursor ends the list. Opaque cursors bind to workspace, filters and sort. Recheck access each page. Default order newest first then ID, except tasks due ascending, contacts name ascending, stages sort order and messages chronological. Dashboard and board totals cover the entire matching set.
- Require `version` on mutable record edits and `If-Match: "3"` style preconditions on contact deletion. Reject unknown write fields, especially workspace, role, destination, author and audit fields. Money is a decimal **string** or null. Validate [lengths and states](../business/rules.md).
- Problems use `application/problem+json` with status, title, code, traceId and optional field errors. 400 malformed or invalid, 401 anonymous, 403 no membership, role or antiforgery proof, 404 missing resource inside authorized scope including foreign IDs, 409 stale/conflicting state, 429 limited with Retry-After, 503 unavailable. No HTML login redirects. Unknown and invalid webhook credentials get the same 403.

## Session and team

| Method and route | Body or query | Result |
| --- | --- | --- |
| GET /api/auth/csrf | Anonymous or signed in | {token} plus paired cookie |
| POST /api/auth/register | email, password, displayName (1–100) | 201 account ID, login separately |
| POST /api/auth/login | email, password | 200 {userId, email} and session cookie |
| GET /api/auth/me · POST /api/auth/logout | None | Session identity or 204 logout |
| GET /api/workspaces · POST /api/workspaces | None or name (1–100) | Membership list or created workspace with role, zone, currency, aiEnabled, version |
| GET W/members · DELETE W/members/{userId} | None | Active {userId, displayName, role} list or owner-only removal 204 |
| GET W/invites | Owner | List {id, expiresAt, state} without the code |
| POST W/invites · DELETE W/invites/{id} | None | Owner only, created {id, code, expiresAt} once or revoke 204 |
| POST /api/invites/preview · POST /api/invites/accept | code | Authenticated preview {name} or 200 membership. Resolve workspace from digest only |
| GET W/settings | None | {name, zone, currency, aiEnabled, version} |
| PATCH W/settings | aiEnabled, version | Owner only, updated settings |

## Sales

| Method and route | Input | Output |
| --- | --- | --- |
| GET W/contacts · POST W/contacts | q or {name, phone?, email?} | Contact list or created record. A write returns matchWarning for another contact with a matching normalized phone or email in this workspace |
| GET / PUT / DELETE W/contacts/{id} | Read, replace editable fields with version, or If-Match | Contact including version or 204. Linked delete gives 409 `contact_in_use` |
| GET / POST W/contacts/{id}/notes | Page or {text} | List or note {id, text, authorId, createdAt} |
| GET W/stages | None | Array of five {id, key, sortOrder, outcome} entries |
| GET W/deals | stageId, q (contact or title), contactId, source, followUp, assigneeId, cursor, limit | {items, nextCursor, stageCounts}. Each total contains {stageId, count, knownValue, unquotedCount}. A single lane can fetch its own page |
| POST W/deals | contactId, title, value, assigneeId? | Manual New deal |
| GET / PUT W/deals/{id} | Read or {title, value, assigneeId, version} | Deal with contact {id, name}, stageId, source, nextTask, pendingTaskCount, closedAt, lossReason, version, updatedAt and replyEligible |
| PATCH W/deals/{id}/stage | stageId, version, confirmClose?, lossReason? | {deal, cancelledTaskCount}. Terminal moves require confirmClose |
| GET / POST W/tasks | dealId, state, bucket, assigneeId filters or {title, dueAt, dealId?, assigneeId?} | List or created task. When omitted, assigneeId defaults to the creator. An explicit null unassigns |
| GET W/tasks/{id} | None | Task with dealId, dealTitle, title, dueAt, assigneeId, state, version, createdAt, completedAt, cancelledAt and nullable bucket |
| PATCH W/tasks/{id} | version plus changed title, dueAt, assigneeId or terminal state | Task. Repeat identical completion returns saved completion |
| GET W/dashboard | Optional assigneeId | {asOf, zone, stageCounts, openCount, openValue, unquotedCount, wonCount, wonValue, missingFollowUpCount, overdueCount, todayCount, upcomingCount}. Stage counts are keyed by stage name |

`followUp` filters include overdue, today and missing. For overlapping tasks use earliest pending on the card. Task buckets are overdue, today, upcoming and later. Submit due times with an explicit offset. Responses use UTC. Set an assignee filter to a member ID or `unassigned`. On Today, the filter applies to deals and tasks separately. A pending task satisfies the deal's follow-up regardless of its assignee. Stage keys are new, contacted, negotiation, won and lost. Fixed stage IDs are workspace-specific.

## Providers

| Method and route | Input | Result |
| --- | --- | --- |
| POST W/ai/summary | contactId, language | 200 {text, sourceIds} |
| POST W/ai/draft | dealId, language, instruction? | 200 {text, sourceIds}. Language uz, ru or en |
| GET W/telegram | None | {state, botUsername, version, canRetry}, no credentials. An expired setup can be retried with the same bot |
| POST W/telegram/connect · DELETE W/telegram | Owner, token or If-Match | 200 connection status or 204 after disconnect |
| POST /api/telegram/webhook/{connectionId} | Verified Telegram Update, maximum 64 KiB | 200 committed, duplicate or ignored. 403 invalid credential, 429 with Retry-After for intake limits, 503 transient failure |
| GET W/deals/{id}/messages | Page | Scoped thread including outbound states |
| POST W/deals/{id}/replies/preview | text | 200 {recipient, botUsername, text, proof, expiresAt} |
| POST W/deals/{id}/replies | text, proof, requestId (UUID) | 201 first attempt, 200 replay, 202 pending. Return {requestId, state, messageId} |
| GET W/deals/{id}/replies/{requestId} | None | Saved attempt or 404. Check before resolving an interrupted send |
| POST W/deals/{id}/replies/{requestId}/acknowledge | {understood: true} | 200 attempt with acknowledgedAt and actor. Keep unknown state. No resend |

The proof is short lived and bound to the exact review. See [delivery rules](integrations.md). A successful HTTP response can describe a failed delivery. Read state.

Assistance returns 409 `ai_no_context` without calling the provider when there are no suitable excerpts. A limit returns 429 with `Retry-After`. Timeouts and provider failures return 503. The generated text remains a suggestion until the operator uses it. Sending a Telegram reply always requires a separate preview and confirmation.

### Example

POST to a verified workspace's contacts collection with `{"name":"  Lola  ","phone":null}`. A 201 body could be `{"id":"c1","name":"Lola","phone":null,"email":null,"version":1}`. Use that ID on a deal with `{"contactId":"c1","title":"Oak desk","value":"1200000.00"}`. IDs are abbreviated here.

A second operator moving an old version receives `{"status":409,"title":"Deal has changed","code":"stale_version","traceId":"demo-17"}`. Fetch the current deal, show the difference and offer a fresh action. Never silently retry the mutation.

Closing Won with a null value returns 400 `value_required`. An active send returns 409 `reply_pending`. An unacknowledged uncertain send returns 409 `reply_unknown`. A closed deal is read-only. Closing cancels pending linked tasks in the same transaction.

For a contact with a note or any deal, including a Lost deal, DELETE with the current quoted version returns 409 and code `contact_in_use`. The existing customer and history remain readable. A phone match in a different workspace has no effect on the warning flag.
