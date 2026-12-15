# Runtime system design

~~~mermaid
flowchart LR
  B[Mobile or desktop browser] -->|HTTPS| E[TLS edge]
  TG[Telegram] -->|Verified webhook| E
  E --> H[ASP.NET Core host and static React build]
  H -->|Scoped queries and atomic writes| DB[(Private PostgreSQL)]
  H -->|Reviewed reply| TG
  H -->|Optional selected context| AI[OpenAI]
  DB -->|Encrypted backup| R[Separate recovery location]
~~~

The TLS edge may be a hosting feature. One API process and the database are the pilot runtime. Secrets and protected encryption keys live outside the image. No inbound provider has database access. The browser never contacts either provider directly.

## One sale

~~~mermaid
sequenceDiagram
  participant T as Telegram
  participant H as API host
  participant P as PostgreSQL
  participant U as Operator
  T->>H: Private update and secret header
  H->>P: Verify connection, lock chat, deduplicate
  H->>P: Commit contact, deal, message and receipt
  H-->>T: 200 after commit or known duplicate
  U->>H: Refresh board and open deal
  H->>P: Check membership and read scoped history
  H-->>U: Card, private thread and current version
  U->>H: Review exact reply text
  H-->>U: Bound preview with short expiry
  U->>H: Confirm with preview and request ID
  H->>P: Recheck access, reserve and commit attempt
  H->>T: sendMessage once
  alt Accepted
    T-->>H: Message identifier
    H->>P: Mark accepted
  else Timeout or uncertain result
    H->>P: Mark unknown
  end
  H-->>U: Delivery state or lookup by request ID
~~~

A crash between provider acceptance and the local update is possible. A saved attempt makes the ambiguity visible. Never promise exactly-once external delivery. See [integration recovery](engineering/integrations.md).

## Read path and operating assumptions

- The UI refreshes active lists on entry, focus, manual refresh and after writes. Poll the visible pipeline and open thread every 30 seconds while online. Stop when hidden or access is lost. Never replace a local edit with a poll result.
- Start with ten pilot workspaces, up to ten active staff each and a fixture of 1,000 deals per workspace. These are test sizes. Measure API p95 on list/search and stage writes against a provisional 500 ms target excluding internet and provider time. Record environment and sample size. Inspect query plans before adding caches.
- Separate dependency health from readiness. Database unavailable means no successful writes and no fabricated empty board. Bot outage leaves manual CRM available. AI outage affects only generation. An application restart must preserve keys, memberships, processed updates and pending send history.
- Minimum operating signals are latency, status classes, rejected accesses, webhook age and duplicates, unknown send count, AI costs and last successful restore. Use content-free counters and correlation IDs. See [operations](engineering/operations.md).
