# MiniCRM handbook

Start with the question you need to answer. Compare the target behavior below with [verified work](planning/progress.md). Use the [local setup](engineering/local.md) for development or the separate [prototype](prototype/index.html) for a simulated walkthrough.

| Question | Read |
| --- | --- |
| What changed after review, and what is still an assumption? | [Plan review and decisions](planning/review.md) |
| What are we selling and to whom? | [Product spec](SPEC.md), [validation and pricing](business/pilot.md) |
| What can a user actually do? | [Rules and examples](business/rules.md), [proposed behavior scenarios](../openspec/changes/add-sales-pilot/proposal.md) |
| Which competitor patterns are worth reproducing? | [Reference research and replication tests](market-research.md), [brand direction](brand.md) |
| What should the interface look and feel like? | [Design profile](design-profile.md), [demo walkthrough](prototype/README.md) |
| How do requests, code and data fit together? | [System design](system-design.md), [architecture](architecture.md), [schema](engineering/data.md) |
| What connects the two teams? | [HTTP contract](engineering/api.md), [backend](engineering/backend.md), [frontend](engineering/frontend.md) |
| How do we handle real customers safely? | [Telegram and AI](engineering/integrations.md), [privacy](privacy.md), [security review](engineering/security.md) |
| What should I work on? | [Roadmap and backlog](planning/roadmap.md), [tasks](../openspec/changes/add-sales-pilot/tasks.md), [contributing](../CONTRIBUTING.md) |
| Who implements and reviews each task? | [Team workflow](engineering/team.md), [delivery record](planning/progress.md) |
| How do we work with agents and verify a change? | [Rules](../AGENTS.md), [specs and skills](engineering/specs.md), [tests](engineering/testing.md) |
| How do we ship and recover? | [Operations](engineering/operations.md), [pilot handover and release notes](releases/pilot.md) |

## How to resolve a disagreement

Use the recorded product decisions and rule IDs for intent. Use the active OpenSpec change for the specific behavior under construction and the HTTP contract for names and payloads. Keep them in sync in the same review. If a proposed default conflicts with a confirmed decision, preserve the decision and fix the proposal. Archived specs describe implemented behavior. No capability has been archived here yet. The demo and vendor pages are examples only.
