## ADDED Requirements

### Requirement: D1 Opportunity value

A manual deal SHALL start in New with one local contact, an optional active assignee and a nonnegative UZS amount or no quote.

#### Scenario: Unknown quote

- **WHEN** a member creates a deal without a value
- **THEN** the board marks it unquoted and excludes it from known sums

#### Scenario: Precision

- **WHEN** a member enters 12.345 UZS
- **THEN** the write is rejected without rounding

### Requirement: D2 Stage and outcome

The board SHALL support drag and keyboard stage changes, persist outcomes and prevent reopening closed deals.

#### Scenario: Equivalent actions

- **WHEN** a user drags one New deal and moves another by menu to Contacted
- **THEN** both remain in Contacted after reload

#### Scenario: Win without price

- **WHEN** a user tries to mark an unquoted deal Won
- **THEN** it stays open until a value is provided

#### Scenario: Close deal

- **WHEN** a user confirms Won for a deal worth 0 UZS with two pending linked tasks and one completed task
- **THEN** it closes, exactly two tasks are cancelled and a later attempt to reopen it fails

### Requirement: D3 Concurrent changes

The service SHALL reject stale changes and protect terminal transitions from outstanding work races.

#### Scenario: Stale stage edit

- **WHEN** a move based on version 3 arrives after version 4 was saved
- **THEN** the service returns 409 and the newer state remains

#### Scenario: Concurrent close

- **WHEN** a linked task creation races a successful Lost transition
- **THEN** there is no pending task on the closed deal
