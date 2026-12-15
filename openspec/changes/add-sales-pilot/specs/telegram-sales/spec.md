## ADDED Requirements

### Requirement: G1 Dedicated bot

The service SHALL allow only an Owner to connect one dedicated bot and accept verified private human text.

#### Scenario: Invalid credentials

- **WHEN** a webhook arrives with the wrong secret
- **THEN** the service returns 403 without storing a customer or message

#### Scenario: Ignored input

- **WHEN** a verified group message, command or photo arrives
- **THEN** it is acknowledged without creating an inquiry

#### Scenario: Existing bot

- **WHEN** an Owner attempts to connect another workspace’s bot
- **THEN** setup stops without changing the existing webhook

### Requirement: G2 Repeat inquiries

Each unique supported update SHALL be recorded once and routed to at most one open Telegram opportunity per chat.

#### Scenario: Concurrent first messages

- **WHEN** updates 51 and 52 from the same new private chat arrive together and 51 is redelivered
- **THEN** one contact, one New deal and two messages exist

#### Scenario: Return after closure

- **WHEN** a chat whose deal is Won sends a new inquiry and an old processed update is replayed
- **THEN** one fresh New deal links to the same contact and the Won deal is unchanged

### Requirement: G3 Reviewed reply

The service SHALL send only the exact text a human confirmed to the open deal’s bound chat and expose ambiguous delivery without automatic resend.

#### Scenario: Edited preview

- **WHEN** a user previews “Tomorrow” and substitutes “Today” under the same proof
- **THEN** no message is sent until a new preview is explicitly confirmed

#### Scenario: Duplicate confirmation

- **WHEN** a member confirms one reviewed message twice with the same request ID
- **THEN** only one provider call occurs to the original chat and both lookups identify the same attempt

#### Scenario: Uncertain delivery

- **WHEN** the provider times out after dispatch
- **THEN** delivery is shown as unknown, no automatic retry occurs and a further send requires acknowledgment and fresh review

#### Scenario: Access changed

- **WHEN** a member is removed after review and tries to confirm
- **THEN** no provider call occurs
