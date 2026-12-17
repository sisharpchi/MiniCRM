# Contributing

Read [the product](docs/SPEC.md), [architecture](docs/architecture.md) and [working rules](AGENTS.md). Use the [local setup](docs/engineering/local.md) for the application or open the [offline demo](docs/prototype/index.html) directly in a browser.

1. Choose a [task group](openspec/changes/add-sales-pilot/tasks.md) or an explicitly requested change. Describe the user outcome, rule IDs, dependencies, affected screens and API, failure case and evidence. Use that as an issue brief if the team uses a tracker.
2. Work on a short branch such as `codex/p2-contact-search`. Keep the diff focused. For new observable behavior follow the [spec workflow](docs/engineering/specs.md). Fixes restoring documented behavior need a regression test.
3. Agree on the request, response and error example before splitting frontend and backend work. Build one complete path, test it and update the relevant docs and task boxes together.
4. Use descriptive commits such as `feat(contacts): search by normalized phone`. Review the diff for credentials, unrelated formatting, new packages, log content and missing migration or rollback notes.
5. In a review request include the user-visible result, scenario and evidence, redacted UI images when applicable, tests run, omissions and rollback implications. Leave deployment separate from merge. See [release gates](docs/releases/pilot.md).

Keep repository documentation in English. Use synthetic data only. A vendor screenshot or an agent's assertion is never evidence that a MiniCRM feature works.
