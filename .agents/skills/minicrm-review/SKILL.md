---
name: minicrm-review
description: Review a MiniCRM diff or release candidate for tenant isolation, sales state, provider side effects, and user-visible regressions. Use for evidence-based review or readiness decisions.
---

# Review from the operator's point of view

Read the requested diff alongside the [rules](../../../docs/business/rules.md) and active scenarios. Trace the same actor through two workspaces, including indirect reads, links, counts and server-side provider context.

For message changes follow [delivery state](../../../docs/engineering/integrations.md) from preview to acceptance. Check edited content, revoked access, double click and response loss. Verify no external calls occur during review. For pipeline changes test money precision, stale closure and pending tasks at midnight. For UI inspect narrow and keyboard paths.

Use [security checks](../../../docs/engineering/security.md) and [release gates](../../../docs/releases/pilot.md) where relevant. Report concrete findings in severity order with location, triggering case, consequence and missing evidence. Distinguish a missing test from a demonstrated defect. Keep the review read-only unless fixes are requested.
