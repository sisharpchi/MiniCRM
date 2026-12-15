## ADDED Requirements

### Requirement: C1 Contact capture and lookup

Members SHALL be able to create, read, edit and search scoped contacts without automatic merging.

#### Scenario: Normalize

- **WHEN** a member creates “  Lola  ” and later edits the name to “Lola Ali”
- **THEN** searching for “LOLA” finds the same contact with the new name

#### Scenario: Invalid name

- **WHEN** a member submits a name of 201 characters
- **THEN** validation rejects the write

#### Scenario: Shared number

- **WHEN** a new contact uses the same digits as an existing phone in another format in this workspace
- **THEN** a warning appears and the operator can keep two distinct contacts

### Requirement: C2 Internal history

The system SHALL preserve internal notes and linked sales history while allowing deletion of unused contacts.

#### Scenario: Note

- **WHEN** a member adds a note to a bot contact
- **THEN** the team sees author and time and the bot sends nothing

#### Scenario: Linked deletion

- **WHEN** an Owner attempts to delete a contact whose only deal is Lost
- **THEN** the service returns 409 and preserves both records

#### Scenario: Unused contact

- **WHEN** a member confirms deletion of a current contact without deals, bindings or notes
- **THEN** the contact disappears from search
