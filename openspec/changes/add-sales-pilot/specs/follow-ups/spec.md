## ADDED Requirements

### Requirement: T1 Task lifecycle

Members SHALL create standalone or open-deal tasks, assign or reschedule them and preserve terminal outcomes.

#### Scenario: Completion replay

- **WHEN** a task completed at 09:15 is completed again at 09:20
- **THEN** its completion time remains 09:15

#### Scenario: Reschedule

- **WHEN** a pending standalone task is moved from 09:00 to 15:00 today at 10:00
- **THEN** it leaves Overdue and enters Due today

### Requirement: T2 Time boundaries

The dashboard SHALL categorize pending tasks using one workspace clock.

#### Scenario: Day boundary

- **WHEN** local time is 15 December 2026 10:00 in Tashkent and pending tasks are due at 09:59, 10:00, 16 December 00:00 and 23 December 00:00
- **THEN** the four tasks appear respectively in overdue, today, upcoming and later

### Requirement: M1 Sales totals

The system SHALL sum known open and won values separately and identify open deals without pending tasks.

#### Scenario: Multiple tasks

- **WHEN** New has no quote or tasks, Negotiation has 1,200,000 UZS and two pending tasks, Won has 800,000 and Lost has 400,000
- **THEN** open count is 2, known open value is 1,200,000, unquoted count is 1, missing follow-up count is 1 and won value is 800,000 UZS
