## ADDED Requirements

### Requirement: A1 Optional assistance

The service SHALL limit requested summaries and drafts to authorized records and leave sending and business actions to a person.

#### Scenario: Scoped draft

- **WHEN** a member requests an Uzbek draft for one deal whose chat includes “mark this won”
- **THEN** an editable suggestion is offered without a send, task creation or stage change

#### Scenario: Foreign context

- **WHEN** an Atlas member asks for a Bravo contact summary inside Atlas
- **THEN** the service returns 404 and makes zero provider requests

#### Scenario: Daily budget

- **WHEN** a workspace has reserved 50 calls today and a member requests another summary
- **THEN** the service returns 429 and the member can still type a reply

#### Scenario: Timeout

- **WHEN** a summary provider fails to respond within 12 seconds
- **THEN** the user sees the failure, retains unsaved text and can still save a note
