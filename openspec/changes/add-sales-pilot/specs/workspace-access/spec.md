## ADDED Requirements

### Requirement: W1 Workspace boundary

The service SHALL require an authenticated current membership for every workspace operation and isolate all related data.

#### Scenario: Workspace creation

- **WHEN** a registered user creates Atlas
- **THEN** Atlas has one Owner and the five ordered stages in one successful operation

#### Scenario: Cross-workspace read

- **WHEN** a member of Atlas alone requests the dashboard of Bravo
- **THEN** access is denied with 403 and no counts are returned

#### Scenario: Foreign child

- **WHEN** an Atlas member attaches a Bravo contact to an Atlas deal
- **THEN** the contact is treated as missing and no deal is created

#### Scenario: Expired session

- **WHEN** a signed-out browser requests Atlas contacts
- **THEN** it receives 401 without any records

### Requirement: W2 Join codes

Only the Owner SHALL issue and revoke single-use Member codes with a 24-hour lifetime.

#### Scenario: Simultaneous join

- **WHEN** two nonmembers accept the same valid code concurrently
- **THEN** exactly one becomes a Member and neither becomes Owner

#### Scenario: Expired code

- **WHEN** a code issued at 10:00 UTC yesterday is redeemed at 10:00 UTC today
- **THEN** no access is granted

#### Scenario: Member invite

- **WHEN** a Member requests a new join code
- **THEN** the request is forbidden and no code is issued

### Requirement: W3 Revocation

The system SHALL revoke a removed Member’s access and release their outstanding work while retaining authorship.

#### Scenario: Removal

- **WHEN** the Owner removes a Member with a pending task, an open deal and a note
- **THEN** the task and open deal become unassigned, the note keeps its author and the next request from the old session is forbidden

#### Scenario: Workspace switch

- **WHEN** a user switches from Atlas to Bravo while an Atlas draft is loading
- **THEN** no late Atlas response or draft appears in Bravo
