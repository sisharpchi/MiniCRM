# Plan review · 15 December 2026

## Evidence and scope

The starting repository tracked a title and a .gitignore. The project plan selected a small sales CRM, fast delivery, KISS and Clean Architecture. No demand ranking, customer, revenue or delivery estimate has been independently proved.

Maintain a linked handbook, separate proposals from current specs and organize work by testable scenarios. Provide practical design evidence, a user-facing privacy explanation and a release handover.

**Confirmed in this review** — include an offline clickable demo and a human-confirmed Telegram bot reply from the deal. No automatic replies or full inbox. Keep application implementation for a later pass.

**Baseline from the plan** — Uzbekistan first, responsive web, four production projects in one .NET 10 host solution, PostgreSQL, Identity, React/Vite, AI assistance, Telegram, xUnit, Playwright, Compose and GitHub Actions. Retain the explicit EF Core exception. Keep MiniCRM as a working name.

## Proposed corrections

Everything added beyond that baseline is a proposed pilot default. Each row explains what would justify revisiting it.

| Gap in the starting plan | Decision and consequence | Revisit when |
| --- | --- | --- |
| Small businesses are too broad a segment | Recruit service teams already using a dedicated bot. Test quote requests first. | Interviews show leads arrive mainly in personal accounts. Stop and reassess channel fit. |
| Incoming leads have no reliable return path | Reply through the originating bot with separate review and send actions. Budget time for uncertain delivery. | A pilot needs multiple agents replying in real time. |
| A unique update ID alone cannot prevent two different messages making two leads | Bind a private chat to one contact and at most one open Telegram deal. Serialize first capture and closure. | Parallel orders from one chat are common. |
| A team without membership lifecycle or responsibility | One owner recruits registered members by a private join code. Assign open work, allow an unassigned queue, show missing follow-ups. | A team needs restricted portfolios or multiple owners. |
| Ambiguous task and sales reporting | Define exact time intervals, cancellation on closure, fixed stage keys and decimal UZS. Won value measures agreed deals only. | A buyer needs invoiced revenue, foreign currencies or reopened outcomes. |
| Deletes could erase evidence | Restrict contact deletion to unused records. Route privacy requests through a separate reviewed process. | A retention schedule or deletion request requires a purge. |
| Provider data use and failures left implicit | Keep AI off until enabled for the workspace and reviewed for data use. Bound inputs, quota and wait time. | Measured cost, consent or accuracy changes. |
| Day 12 integration, end-loaded tests | Test bot feasibility and tenant boundaries first. Try the full path early and reserve recovery rehearsal. | A release check fails. Move the date or label a smaller trial. |

## Before real use

Record a pilot business and bot owner, supported language, hosting and backup locations, retention periods, permitted providers, incident contact and recovery targets. Verify a real buyer can redirect inquiries to a bot. Confirm price and seat expectations separately. These are discovery questions. They do not block local work with invented data.
