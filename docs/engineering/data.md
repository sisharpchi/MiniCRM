# PostgreSQL storage contract

Target schema for EF Core migrations. Use UUIDs for CRM keys, Identity string account IDs, UTC instants in timestamptz and explicit stable enum keys. Every tenant row carries a required W (workspace ID). Unless specified, give rows a primary ID, creation instant and unique (W, ID). All references between tenant rows include W. Mutable business rows use an incrementing version for optimistic concurrency.

~~~mermaid
erDiagram
  ACCOUNT ||--o{ MEMBERSHIP : joins
  WORKSPACE ||--|{ MEMBERSHIP : has
  WORKSPACE ||--o{ JOIN_CODE : issues
  WORKSPACE ||--o{ CONTACT : holds
  CONTACT ||--o{ NOTE : has
  CONTACT ||--o{ DEAL : requests
  WORKSPACE ||--|{ STAGE : defines
  STAGE ||--o{ DEAL : groups
  DEAL o|--o{ FOLLOW_UP : schedules
  WORKSPACE ||--o| BOT : binds
  BOT ||--o{ CHAT : receives
  CHAT }o--|| CONTACT : identifies
  CHAT o|--o{ DEAL : originates
  BOT ||--o{ RECEIPT : deduplicates
  DEAL ||--o{ MESSAGE : records
  WORKSPACE ||--o{ AI_USAGE : limits
~~~

| Relation | Key fields and constraints beyond common columns |
| --- | --- |
| Workspace | name, currency UZS, zone Asia/Tashkent, aiEnabled false |
| Membership | PK (W, userId), role, active, joinedAt, removedAt. Unique active Owner per W. Create owner with workspace, prohibit owner removal |
| JoinCode | unique digest, createdBy, expiresAt, redeemedAt, revokedAt. Conditional single-use update with membership creation or reactivation |
| Contact | name, phone, phoneDigits, email, updatedAt. Nonunique search keys. Restrict dependent deletion |
| Note | contactId, authorId, text. Immutable |
| Stage | stable key, sortOrder, outcome open/won/lost. Unique (W, key) and (W, sortOrder). Seed five in display order |
| Deal | contactId, stageId, title, value numeric(18,2) nullable ≥ 0, assigneeId nullable, source manual/telegram, chatId nullable, closedAt, lossReason, updatedAt. Telegram iff chat present |
| FollowUpTask | dealId nullable, assigneeId nullable, title, dueAt, completedAt, cancelledAt. At most one terminal timestamp |
| TelegramConnection | unique W and global botUserId, username, protectedToken, secretDigest, state, version. Preserve identity on disconnect |
| Chat | connectionId, externalChatId as signed bigint, contactId. Unique (connectionId, externalChatId). Reference (W, chatId, contactId) from deal to matching unique key |
| UpdateReceipt | PK (connectionId, updateId), W, receivedAt. Keep across reconnect and chat closure |
| Message | dealId, direction, body, providerMessageId, received/sent time, actorId, requestId, previewNonce, payloadDigest, state, acknowledgedAt, acknowledgedBy. Unique (W, requestId) and (W, previewNonce) for sends. Inbound linked to receipt. Scope provider IDs to chat |
| AiUsage | unique (W, UTC day), reserved call count, input/output token totals. No prompt or completion text |

All authors and assignees reference (W, userId) on retained memberships. Check active status on assignment. Restrict deletion by default. A workspace ID is required even on relations where it could be derived.

## Access paths and races

- Index active memberships by user, contacts by W and normalized name, notes by W/contact/time, deals by W/stage/updatedAt/ID, pending tasks by W/dueAt/ID and W/dealId, messages by W/deal/time/ID. Bound substring search to a workspace and measure it before adding specialist indexes.
- Enforce one open Telegram opportunity with a partial unique index on (W, chatId) where chatId is present and closedAt is null. Lock the connection during the short inbound transaction for this low-volume pilot, then the chat and deal if present. Handle new contact creation inside that transaction. Insert the receipt before business writes. On duplicate return success without changes.
- Use the same lock order for related changes. For a closure lock the chat if applicable then the deal before testing attempts and cancelling tasks. Creating a linked task locks the deal and checks that it is open. Recheck version, stage outcome and closedAt consistency in the use case. Serialize membership removal with new assignment.
- Make a conditional versioned write and increment version in the same operation. On conflict return a typed result. Validate scale **before** numeric conversion. Never derive a total by summing pages in the UI.
- Test constraints with deliberately mismatched tenants even if application validation rejects them first. See [PostgreSQL constraints](https://www.postgresql.org/docs/current/ddl-constraints.html). Test migrations both against empty storage and a previous snapshot. Keep destructive changes separate until recovery is proven.
