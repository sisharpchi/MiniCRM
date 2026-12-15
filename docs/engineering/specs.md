# OpenSpec and agent workflows

Use the [spec-driven change](../../openspec/changes/add-sales-pilot/proposal.md) to plan the sales pilot. Proposal explains why, design records interfaces and trade-offs, capability deltas define observable behavior and tasks track evidence. Current shipped behavior belongs under `openspec/specs/` after archive. It is intentionally empty before implementation.

## Change lifecycle

1. Pick a verb-led change ID and noun-led capability. For a behavior change record impact and compatibility, update the product rule and add ADDED, MODIFIED or REMOVED Requirements. Keep canonical headings stable. Include the complete replacement for modified requirements.
2. Use SHALL or MUST and one or more concrete WHEN/THEN scenarios per requirement. Specify denied paths and a measurable outcome. Keep file paths and class names in design.
3. Validate, implement one task group at a time and attach the test result in the same review. Documentation corrections and internal refactors do not need a fictional feature spec.
4. After all groups are verified and the behavior is accepted, archive the change using the CLI, review the merged specs, update links and run strict validation again. Never archive planning work just to make it look complete.

From the repository root with Node and npm, in PowerShell:

~~~powershell
$env:OPENSPEC_TELEMETRY = '0'
npx.cmd --yes @fission-ai/openspec@2.2.0 list
npx.cmd --yes @fission-ai/openspec@2.2.0 validate --all --strict
~~~

## Repository skills

These are ordinary Markdown workflows under `.agents/skills`. Use them by name where supported or read the linked file. They do not add dependencies to the app.

| Skill | Example request |
| --- | --- |
| [minicrm-spec](../../.agents/skills/minicrm-spec/SKILL.md) | Turn a request for a second pipeline into a scoped capability change |
| [minicrm-slice](../../.agents/skills/minicrm-slice/SKILL.md) | Implement the assigned contact-search slice against C1 |
| [minicrm-review](../../.agents/skills/minicrm-review/SKILL.md) | Review a reply change for access, duplicate delivery and mobile regressions |

For an unresolved business choice, inspect the evidence first. Ask one decision at a time with a recommendation and explain which behavior changes. Record proposed defaults separately from confirmed decisions.
