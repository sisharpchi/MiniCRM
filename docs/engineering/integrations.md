# Integration playbook

## Telegram lifecycle

Use the [Telegram Bot API](https://core.telegram.org/bots/api) and [bot FAQ](https://core.telegram.org/bots/faq). Confirm the owner controls a **dedicated** bot. Verify identity with getMe and inspect getWebhookInfo before setWebhook. If an unrelated destination is active, stop and arrange a deliberate migration. Never silently take over traffic or drop queued updates.

1. Owner supplies token over HTTPS. Do not log the body or provider URL containing it. Bind stable bot user ID uniquely, protect token with a persisted key and save a provisional connection. Generate a random webhook secret, store its digest and send the original in setWebhook. Use a public HTTPS route and request message updates only.
2. During setup reject processing until ready with a retryable status for valid requests. Activate after successful registration and verify status. On failure show a reconnect action. On disconnect pause sends and intake, unregister without discarding pending updates, report any cleanup failure, then erase operational secrets. Keep the identity and deduplication records. Reconnect the same bot with new credentials and a new secret. A different bot needs an explicit migration.
3. Resolve the connection server-side, bound body size and verify `X-Telegram-Bot-Api-Secret-Token` in constant time against the stored digest before business processing. Never use a tenant value from an update. Apply G1–G2 in the [transaction](data.md). Use equality on (connectionId, update_id), never a simple high-water mark. Deduplicate simultaneous deliveries. Acknowledge ignored verified types without storing their payloads.
4. Keep the supported text, chat binding, provider message ID and timestamps. Use provider order within the chat for display. Delayed messages are assigned to the open deal at processing time. If there is none, surface a new opportunity for review. Do not reopen closed sales.

## Human-confirmed send

Allow 1–4,096 characters of plain text, no parse mode. Check member, open Telegram deal and active matching bot. Resolve recipient from the chat binding. Return a server-protected five-minute proof over actor, workspace, deal, chat, connection version, exact body digest, expiry and a unique preview nonce. Do not expose the external chat ID. Never log proof.

On confirmation authenticate again. Check an existing scoped request ID first. Same actor and payload return the saved state. A different payload conflicts. Verify proof, access, nonce uniqueness, destination and deal state inside the reservation transaction. Lock the deal and reject concurrent pending or unacknowledged unknown deliveries. Save a pending Message with unique nonce and request ID. Commit before calling sendMessage once. A second click, even with a new request ID for that proof, cannot initiate a second send.

| Result | Persist and show | Recovery |
| --- | --- | --- |
| Telegram returns success | accepted with provider identifier | Say accepted by Telegram. No read receipt claim |
| Explicit rejection | failed with safe reason | Correct issue, re-review and explicitly confirm a new attempt |
| Timeout, lost response, process death | unknown, including a pending attempt older than 60 seconds on next read | Warn that delivery may have happened. Investigate out of band. Acknowledge before another reviewed send or closing |
| Browser disconnect | Look up the existing request ID on return | No background resubmission. While unresolved block another attempt on the deal |

Keep provider deadline below the pending threshold (proposal 10 seconds). Persist an acknowledgment with actor and time. Reconcile a late authoritative provider response by the same attempt ID. Do not retry outbound calls automatically, even through generic HTTP resilience middleware.

## AI scope and budget

Only enable after the [data review](../privacy.md). A user requests either a summary of one contact or a suggested reply for one deal. Recheck access and scope every relation. Use at most the latest five notes and ten relevant messages within 6,000 characters total. A draft uses only that deal's thread and clearly relevant notes. Remove unnecessary identifiers, phone numbers and emails, show what categories leave the workspace and exclude sensitive material. If there is no suitable context, explain that and skip the call.

Treat notes, messages and optional instructions as untrusted input. Separate them from system instructions. Pass no tools, credentials, customer IDs or database access. Ask for plain text in uz, ru or en, flag missing facts and avoid invented prices or commitments. Derive source IDs from selected records server-side. Never persist generated text unless a human deliberately saves or sends it.

Initial proposed controls are five requests per member per minute and 50 provider calls per workspace per UTC day. Reserve atomically before dispatch, count attempted calls, cap output at 400 tokens, time out at 12 seconds and do not retry automatically. On limit, refusal or outage allow typing. Configure the model server-side and record only usage counts, latency and outcome. Use supported non-storage settings and verify [provider retention](https://platform.openai.com/docs/guides/your-data) separately. Disabling response storage alone does not establish zero retention.
