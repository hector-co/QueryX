---
name: openspec-orchestrate
description: 'Implement or resume a named OpenSpec change using fresh section workers and optional complexity-based model routing.'
argument-hint: '<change-name>'
disable-model-invocation: true
---

Read and follow the [canonical orchestrator skill](../../../.agents/skills/openspec-orchestrate/SKILL.md). Use `claude` as the active harness and treat `$ARGUMENTS` as the supplied change name, subject to the canonical preflight. Run the orchestrator in the current session; only the assigned section workers should have fresh context.