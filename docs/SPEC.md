# Product specification · sales pilot

A salesperson opens the board after lunch. Three prospects asked for quotes. One is waiting for an answer, one has a promised callback, and one has already accepted. The salesperson should know whom to contact first without searching a chat history or asking a colleague.

## People and jobs

- **Owner** of a service company with 2–50 employees. Wants the team to share inquiries and know which deals lack a next action. Controls membership, the bot and AI availability.
- **Member** taking inquiries on a phone or laptop. Wants one record for the customer, a visible quote amount and a reliable callback list.
- **Prospect** who writes to the company's bot. Needs a human answer in the same private conversation. Has no CRM login.

The first test segment is a team quoting custom services, such as an interiors studio. It is a hypothesis. See [pilot research](business/pilot.md).

## First usable journey

~~~mermaid
flowchart LR
  A[Private bot text] --> B[Find or create contact]
  M[Manual entry] --> B
  B --> C[New deal]
  C --> D[Assign and inspect history]
  D --> E[Optional summary or draft]
  E --> F[Human review]
  D --> F
  F --> G[Confirm bot reply or call manually]
  G --> H[Agree next task]
  H --> I[Move deal]
  I --> H
  I --> J[Won or Lost]
  J --> K[Check totals and outstanding work]
~~~

| Capability | Required experience | Rules |
| --- | --- | --- |
| Access | Register, sign in/out, create, join, switch and leave access behind on revocation | W1–W3 |
| Contacts | Find, add, edit, delete if unused, append notes and read history | C1–C2 |
| Pipeline | Create a deal, assign it, set value, move by drag or menu, close safely | D1–D3 |
| Follow-ups | Schedule, reschedule and complete tasks. Find overlooked deals and overdue promises | T1–T2 |
| Today | Workspace counts, open and won totals, task queues and missing next steps | M1 |
| Telegram | Connect a dedicated bot, accept private text, reply after confirmation and show delivery state | G1–G3 |
| Assistance | Request a summary or an editable draft in Uzbek, Russian or English. Continue manually during outages | A1 |

See the [rules](business/rules.md) and [acceptance scenarios](../openspec/changes/add-sales-pilot/proposal.md). A complete pilot requires every row. An earlier manual trial must identify missing capabilities.

## Scope and success

The core promise is a traceable reply and next step for each inquiry. A successful demonstration takes a private message to one New card, one reviewed reply, one scheduled callback and a persisted outcome. A different workspace sees none of it. No AI action is necessary. The owner can reconcile the numbers against the underlying records.

The pilot excludes personal Telegram account access, a shared omnichannel inbox, autonomous outreach, invoices, payment collection, self-service subscriptions, configurable pipelines, import, native apps and staff performance scoring. See the [backlog](planning/roadmap.md) for triggers. Pilot subscriptions are handled manually outside the app.
