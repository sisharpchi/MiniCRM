# Delivery roadmap

The 14-day window is an experiment after discovery, with frontend, backend and verification work overlapping. Use the [task groups](../../openspec/changes/add-sales-pilot/tasks.md) as the single checklist. Group IDs are local planning IDs, not issued tickets or named staff assignments.

| Target | Group and dependency | Demonstration |
| --- | --- | --- |
| Before day 1 | P0 · Product and design | Observe the [walkthrough](../prototype/README.md), identify a bot-owning pilot and language. Validate data and hosting needs |
| Days 1–2 | P1 · Platform and access, after P0. Investigate bot setup in parallel with synthetic data | Four projects build, UI logs in, creates and switches workspace. A foreign access attempt fails |
| Days 3–4 | P2 · Contacts, after P1 | Search, note, edit and delete an unused record. Reject cross-tenant relations |
| Days 5–6 | P3 · Deals, after P2 | Create, assign and move a card on desktop and phone. Reload and reconcile amounts |
| Days 7–9 | P4 · Telegram, after P3. P5 · Follow-ups, after P3 | One inquiry becomes one card. Human replies once. Schedule a callback and check Today |
| Days 10–11 | P6 · Assistance, after P2 and P4 | Edit a bounded draft. Demonstrate a provider outage. Rehearse the whole flow |
| Day 12 | P7 · Candidate, after P1–P6 | Run isolation, accessibility, data review and migration checks on a staging candidate |
| Days 13–14 | P7 · Release and onboarding | Restore in isolation, run the operator checklist and record a go/no-go decision |

**Risk order** — bot ownership and existing webhook conflict first, then isolation and delivery ambiguity, then time and totals, then AI quality. Include tests with each feature. Do not plan to discover integration feasibility in the last two days.

**If the date slips** — keep access controls, backups and correctness. Move polish and additional languages first. A manual CRM trial or a trial without AI must be presented as reduced scope. Telegram capture alone does not satisfy the confirmed reply journey. Do not label a partial trial the full pilot.

## Ideas after evidence

| Evidence | Candidate change | Dependency |
| --- | --- | --- |
| Teams manually retype hundreds of records | CSV preview, field mapping, duplicate review, companies and tags | Contact identity, import undo and permissions |
| Multiple quotes per customer block sales | Parallel chat opportunities, custom stages, probability, files and quotation PDFs | Thread routing, stable stage reporting, retention and file security |
| Missed reminders despite daily use | Opt-in notifications, escalation and manager views | Reliable task events and preferences |
| Personal channels dominate interviews | Test website forms, Instagram, WhatsApp or a shared inbox separately | Channel permissions, provider rules, staffing and deletion policy |
| Confirmed paid renewals | Billing, plan limits, invoices, payment reconciliation, self-service subscriptions | Accounting requirements, local terms and a separate payment ledger |
| Decisions require history | Audit trail, conversion cohorts, employee metrics and forecasts | Defined event history, time windows and role controls |
| Drafts consistently save time | Follow-up suggestions, report explanations and authorized natural-language lookup | Grounded evaluation, cost limits and scoped queries |
| Repeated mobile or expansion blockers | Native app, offline work, additional currencies, locales and regions | Sync strategy, local research and compliance review |

Avoid one-off forks for customization. Convert repeated needs into a capability proposal. The earlier 4–6 week prototype and 8–12 week commercial estimates remain historical context. Re-estimate from actual pilot throughput.
