# Business rules

Pilot defaults unless identified as confirmed in the [review](../planning/review.md). A workspace is one business. A contact is a person. A deal is one opportunity. A lead is a deal in New. A task is a promise to do something. A note is internal. A reply is visible to a prospect.

## W · Access and responsibility

| Action | Owner | Member | Outside the workspace |
| --- | --- | --- | --- |
| Read the workspace directory, contacts, notes, deals, tasks, messages and totals | Yes | Yes | No |
| Manage sales records, assign work, request enabled AI, confirm a reply | Yes | Yes | No |
| Issue or revoke join codes, remove a member, connect/disconnect bot, enable AI | Yes | No | No |
| Delete the owner, transfer ownership, delete a workspace | No | No | No |

**W1** — A registered account starts with no access. Creating a workspace also creates its sole Owner and all five stages atomically. An account may join several workspaces. Check current membership on every operation, including detail, search, counts, nested writes and provider requests. Assignment guides work. Everyone in the workspace can see and handle all sales records.

**W2** — An owner creates a high-entropy single-use code that expires after 24 hours and shares it privately with the intended teammate. It grants Member only to the first authenticated nonmember redeeming it. Show the destination workspace before acceptance. Store only the digest. Revoke unused codes. Do not use public links. Anyone with the code could join until redemption or revocation, so check the directory after use.

**W3** — Removing a Member deactivates membership and unassigns their open deals and pending tasks atomically. Keep historical authorship. Reject new assignments to inactive accounts. Rejoining requires a fresh code. Switching or losing access clears workspace data and drafts in the browser.

## C · Contacts

**C1** — Trim names and require 1–200 characters. Phone (up to 50) and email (up to 254, valid format if present) are optional. Treat blank optional fields as null. Search case-insensitively within name and email and by digits within phone. Empty search returns the list. Warn about matching normalized phone or email, allow shared numbers, never merge based on name or handle. A bot contact without a name gets a neutral label such as “Telegram visitor 42”.

**C2** — Notes contain 1–4,000 trimmed characters, author and server timestamp. Append corrections as new notes. Never send a note as a reply. Reject deletion while any deal, note or chat binding exists, including closed history. Hard delete only an unused contact after confirmation. Privacy requests follow [separate handling](../privacy.md).

## D · Pipeline

**D1** — One contact can have multiple deals. Each needs a title (1–200 trimmed characters), one local contact, optional active assignee, source and stage. New manual deals start in New. Telegram sets its own source and starts unassigned. Contact and source cannot be silently changed. Value is nullable for an unquoted inquiry. Zero is known. Accept 0–9,999,999,999,999,999.99 UZS with at most two fractional digits. Reject excess precision, negatives and currency mixing.

| D2 · Current stage | Allowed destinations | Side effect |
| --- | --- | --- |
| New, Contacted, Negotiation | Either other open stage | Persist position by stage, keep tasks |
| Any open stage | Won with a known value, or Lost with optional reason up to 500 characters | Confirm outcome, stamp closed time, cancel pending linked tasks in the same commit |
| Won or Lost | None | Keep read-only deal history. Create a new opportunity for further work |

A repeated move to the same open stage with a current version changes nothing. No sorting within a stage by drag. Show most recently updated first with stable ID tie-break. A bot reply never moves a deal or completes a task automatically.

**D3** — Reject stale edits, show the saved state and let the operator reapply. Never overwrite a colleague's newer change. Block closure while a reply is pending. An unknown delivery requires explicit acknowledgment before closure. Closure and linked task creation serialize so a closed deal cannot acquire pending work.

## T · Follow-ups and M · Metrics

**T1** — Title is 1–200 trimmed characters. Require a due instant. Allow standalone tasks or a link to one open deal. Default assignee to the creator and allow any active teammate or unassigned. Reschedule pending work, mark it completed once or cancel it. Completed and cancelled states are terminal. Keep them in history. A second completion must preserve the original timestamp.

**T2** — Use one server snapshot time and the workspace day in Asia/Tashkent. Overdue means pending and due strictly before now. Due today means pending from now inclusive to next local midnight exclusive. Upcoming covers the next seven calendar days starting at that midnight. Order by due time then ID. Show later work in Tasks. No push notifications in the pilot.

**M1** — Today is workspace-wide. Show count per stage, open count and known open value across the three active stages, all-time Won count and value, and count of open deals with no pending linked task. Disclose unquoted count alongside totals. Lost and Won are excluded from open totals. One deal counts once even with several tasks. Never treat Won as payment received.

Example at **2026-12-15 10:00 Tashkent** (05:00 UTC). A pending 09:59 task is overdue, 10:00 is due today, 16 December 00:00 is upcoming and 23 December 00:00 is later. New unquoted plus Negotiation 1,200,000 with two pending tasks plus Won 800,000 plus Lost 400,000 yields two open, 1,200,000 known open, one unquoted, one missing follow-up if New has none and 800,000 won.

## G · Telegram and A · Assistance

**G1** — One dedicated bot per workspace, one workspace per bot. An owner verifies and connects it. Support private human text only. Ignore commands, empty text, edits, groups, channel posts and non-text updates. Communicate this limitation during onboarding. A bot cannot import personal chat history.

**G2** — Bind by stable bot and private chat IDs. A qualifying first message creates a contact, New deal and inbound message together. Further text appends to that chat's open Telegram deal. After closure the next inquiry creates a fresh New deal for the same contact. Manual deals stay separate. Replaying a processed update has no effect, even after closure or reconnection.

**G3** — Both roles can type or edit a draft. Show the final plain text, customer and bot before a separate human confirmation. Every edit invalidates review. Never infer destination from a browser-supplied chat ID. Keep accepted, refused and uncertain deliveries distinct. Suppress duplicate submissions. Never automatically resend an uncertain delivery. Manual deals have no bot send action.

**A1** — On request only, summarize one authorized contact or draft for one selected deal. Set the output language explicitly. Output is editable, untrusted and disposable. It cannot send, move a deal, change a number or schedule work. Failure leaves the original text and normal CRM actions available. See [integration rules](../engineering/integrations.md).
