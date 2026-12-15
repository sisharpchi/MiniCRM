# MiniCRM delivery team

The lead owns the queue, contracts, integration, final review and Git. This run targets `codex/sales-pilot` on `origin`. Use the [task list](../../openspec/changes/add-sales-pilot/tasks.md) as the queue and Git history as the delivery record. P0 interviews and P7 live rollout require real participants. Keep those gates open while building locally against synthetic data.

## Assign one task

| Role | Owned paths | Input | Return |
| --- | --- | --- | --- |
| Lead | Shared project files, host, migrations, CI, docs and status | First ready checkbox, prior evidence and dependencies | Decision, acceptance test and scope, then verified remote commit |
| Sales | Domain and Application sales features, matching routes and xUnit tests | C, D, T or M scenario and HTTP example | Scoped implementation and negative test result |
| Integrations | Provider features, adapters and provider tests | G or A scenario and failure policy | Fake-provider evidence including number of side effects |
| Web | frontend and browser tests | Matching wire example and design profile | Completed flow plus mobile, keyboard and rejection cases |
| Reviewer | Read-only diff and scenario inspection | Selected files and command results | Blocking issues with location, reproduction and expected outcome |

Use the smallest team that covers the task. One lead and up to three workers can operate on disjoint files within that task. Reuse a worker for its next assignment when available. If starting fresh, give the worker only its role, target paths, relevant rule IDs, inputs, check command and handoff request. No recursive delegation. Use the [project workflows](specs.md) directly. A reviewer is useful for access, money or external effects. The lead still verifies the change independently.

## Delivery loop

1. Check branch, remote head, status and outstanding work. If the last reviewed commit is local only, verify its scope and publish it before assigning anything else. Never run two leads on one checkout.
2. Select one ready task. Request an observable acceptance case and a failing check first. For a test-only task verify the intended failure against the baseline, then keep the executable suite green by pairing the test with the smallest implementation needed or using a standalone contract fixture. Never ignore a failing test.
3. Share one contract. Workers may work concurrently within that task. No worker stages, commits or pushes. Ask for paths, concise evidence and gaps. Avoid copying entire files and repeating long logs. Do not read unrelated threads or install project-wide tools just for scheduling.
4. Review the actual patch and dependencies. Reproduce risky cases. Check that the selected files work without uncommitted work from another task. Update the checkbox and [progress](../planning/progress.md) only for proven work. Record limitations separately.
5. Stage explicit paths. Inspect `git diff --cached --stat`, `git diff --cached --check` and the staged content for secrets and private links. Commit with the task ID. Push `git push origin HEAD:refs/heads/codex/sales-pilot`. Compare `git rev-parse HEAD` with `git ls-remote --heads origin refs/heads/codex/sales-pilot`. Advance only on equality. Never force, merge, rebase others' work or push to main.
6. On failure fix the root cause and repeat the check. For an external blocker, record the specific need and move only to independent local work. When only human decisions remain, give a handover and pause unattended work.

## Unattended boundaries

The local scheduled lead resumes this thread. The device must stay awake with Codex running and connected. Token savings come from bounded context, targeted checks and stopping when blocked. No spending guarantee. Do not change power settings, create cloud resources, send live messages, enroll users or deploy production. Never publish personal records, secrets or confidential source documents to this public repository.
