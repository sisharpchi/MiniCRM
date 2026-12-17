# Delivery record

Use the [implementation checklist](../../openspec/changes/add-sales-pilot/tasks.md) for task state. For exact commit IDs run `git log --oneline --first-parent` on `codex/sales-pilot`. An unchecked release gate stays open until verified.

| Work | Evidence | Remaining |
| --- | --- | --- |
| Documentation and prototype | Strict OpenSpec, links, Chrome at 360, 768 and 1366 px. Published in c8b1264 | No user interviews yet |
| Team setup | [Lead workflow](../engineering/team.md), role boundaries and verified branch pushes | Unattended work paused after P2 |
| 2.1 · W1–W3 fixture | Node contract with Atlas, Bravo and three test sessions in `tests/access.test.mjs` | Expected connection refusal until host and access routes exist |
| 2.2 · Foundation | Five-project .NET 10 build. Migration test failed before creation then passed. PostgreSQL 17 Compose healthy with 21 public tables. Clean npm install, lint, production build and 8 Chromium cases with simulated API passed | CI definition added. Server access still pending at this checkpoint |
| 2.3 · Accounts and workspaces | 3 xUnit tests, 8 simulated browser cases and a real Chromium journey passed with local HTTPS and PostgreSQL. Confirmed CSRF, switch, logout and foreign 403. Foundation CI passed on GitHub | Public enrollment must stay closed pending identity verification |
| 2.4 · Team access | 7 xUnit cases, HTTP contract and live Chromium passed. Concurrent redemption created one member. Removal preserved notes and released open assignments. Task 2.3 CI passed | P0 human discovery still open |
| 3.1 · Contact contracts | 14 xUnit cases passed after reproducing missing endpoints. Cases include a customer with only a Lost deal, cross-tenant denial, case-insensitive lookup and stale edits. Task 2.4 CI passed | UI integration follows in 3.2 |

## Checkpoint after task 3.2

P1 and P2 passed local verification. Contacts support scoped search, creation, editing, duplicate warnings, internal notes and deletion of unused records. Cross-workspace note reads and writes are denied. Linked notes, a closed deal or a chat prevent deletion. The UI has English, Uzbek and Russian strings.

All 15 xUnit cases, 8 browser cases with simulated responses and 2 Chromium journeys against the local API and PostgreSQL passed. The frontend build, lint, workflow lint and strict OpenSpec validation passed. GitHub Actions passed for `51a20f8`.

## P3 · Sales pipeline

| Task | Evidence | Remaining |
| --- | --- | --- |
| 4.1 · Deal contracts | Four xUnit cases on disposable PostgreSQL failed at the missing stages route, then passed against the implemented API. Checked decimal precision, unquoted versus zero, two workspaces, stale writes, pending replies and transactional closure | Board and outcome browser verification in 4.2–4.3 |
| 4.2 · Pipeline UI | Five Chromium cases with simulated responses passed, including 360, 768, 1280 and 1440 px, mobile accessibility and Uzbek/Russian labels. Live Chromium on PostgreSQL created deals from a contact and preserved desktop drag and keyboard stage movements after reload | Live outcome regression recorded in 4.3 |
| 4.3 · Outcomes | The live Chromium journey used a second authenticated session to save a newer version. The stale close was refused, a fresh confirmation closed the deal Won at exactly zero UZS, and reopening failed. PostgreSQL also verified pending-task cancellation and reply blockers | Real task-creation race in 6.2 |

## P4 · Telegram

| Task | Evidence | Remaining |
| --- | --- | --- |
| 5.1 · Provider contracts | The initial webhook test failed at the missing route. Disposable PostgreSQL and fake Telegram clients exercised owner-only setup, protected credentials, parallel intake, durable deduplication, scoped reply proofs, ambiguous delivery and revocation. The outbound adapter was exercised through a fake HTTP transport | Owner and operator UI evidence in 5.2–5.3. Approved live test-bot rehearsal remains a release gate |
| 5.2 · Bot setup and intake | Chromium exercised owner setup and confirmed disconnect against simulated responses. PostgreSQL verified stable bot/chat bindings, two parallel first messages, replay after a fresh host and reconnection, recovery after an expired setup, and the verified webhook limit | Keep the public origin blank in isolated deployment rehearsals |
| 5.3 · Reviewed replies | Chromium at 360 px checked edited text, a separate confirmation, interrupted response lookup and unknown-delivery acknowledgment. PostgreSQL tests counted one fake provider call to the bound chat and verified no calls on preview, changed text or removed access | A Telegram acceptance is the provider response. Customer delivery can remain unknown |

## P5 · Follow-ups and Today

| Task | Evidence | Remaining |
| --- | --- | --- |
| 6.1 · Task and metric contracts | Tests failed at missing routes, then exercised exact local-midnight boundaries, UTC responses, idempotent completion, foreign links, duplicate-safe totals and live database serialization against close | Task and dashboard browser evidence in 6.2–6.3 |
| 6.2 · Task management | Chromium created linked and standalone tasks, rescheduled in the workspace time zone, and completed standalone work. Closing a deal cancelled exactly two pending tasks. A real PostgreSQL integration case raced task creation against closure and found zero pending linked tasks on the closed deal | Completed and cancelled tasks stay visible as history |
| 6.3 · Today | Chromium reconciled open and won amounts and the deal's tasks against the Today screen after closure. Simulated browser cases checked assignee and bucket filters, Uzbek labels and mobile accessibility. PostgreSQL confirmed a deal counts once even with two pending tasks | Totals reflect saved CRM outcomes |

## P6 · Assistance

| Task | Evidence | Remaining |
| --- | --- | --- |
| 7.1 · AI boundaries | The baseline HTTP checks failed at the missing settings mutation. Seven PostgreSQL and fake OpenAI transport tests covered scoped minimized context, an injected instruction with zero CRM effects, concurrent quotas, usage counts, provider refusal and the 12-second timeout. EF reported no model drift | Workspace controls and reviewed draft UI in 7.2 |
| 7.2 · Reviewed suggestions | Chromium checked owner opt-in, explicit Uzbek output, preserved manual text after a failure, editable suggestions and zero sends. The UI offers Uzbek, Russian and English and still requires a separate Telegram review and send confirmation | Data review and provider credentials remain external gates |

## P7 · Release verification

| Task | Evidence | Remaining |
| --- | --- | --- |
| 8.1 · Regression suite | 38 xUnit tests, 18 Chromium cases with simulated responses, four Chromium journeys against PostgreSQL and one Node access contract passed. The full API journey exercised inquiry, a fake AI draft, one reviewed fake Telegram send, follow-up and exact Won value. Mobile accessibility and 360, 768, 1280 and 1440 px layouts were exercised. Strict OpenSpec and the package audit checks passed | Provider accounts and live operator acceptance remain external |
| 8.2 · Isolated release rehearsal | Built both production images and applied the migrator twice. Verified HTTPS, minimum database privileges, 503 readiness during a database outage and recovery to 200. Chromium exercised the strict content policy, denied a foreign origin, and kept a protected session across image rollback and redeploy. Wrapping certificate rotation preserved the synthetic session. A PostgreSQL custom-format dump encrypted with AES-256-GCM passed digest verification and restored into a fresh database. Upgrade, downgrade and re-upgrade preserved the seeded records. The complete database rehearsal took 32 seconds | Approved public staging, off-host backups, alert routing and live rehearsal need the operator and founder |

## External gates

P0 requires interviews, commercial and branding decisions, and pilot approval. Tasks 8.3 and 8.4 remain open for the business data review, approved test bot, production hosting and support decisions, rollout authorization, onboarding and feedback review. See the [release handover](../releases/pilot.md).
