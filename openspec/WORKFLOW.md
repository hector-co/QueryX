# OpenSpec Workflow

This policy applies to OpenSpec changes in this repository, regardless of which agent or command is used. Keep the standard OpenSpec schema, artifact order, and checkboxes. A scaffold-only action can still create an empty change; apply the planning rules when authoring its artifacts. Use the generated workflows for CLI steps, but use this policy to determine implementation and archive readiness. CLI artifact status and checkbox counts alone do not establish that the policy's checks have passed.

## Plan the change

- Ask the user during planning which **final checks** to run unless they have already given an explicit choice. Offer functional testing (user-visible behavior), integration testing (components or services working together), and any other relevant checks. Record the decision in the proposal, including why any check is not applicable. Do not silently select or skip checks. If the decision is pending, do not report the change as ready to implement.
- Ask separately whether the user wants a formal code review at the end of implementation, unless they already specified. Record the decision in the proposal and carry it into tasks. Schedule a review only when requested, including requests made later. Declining review does not waive section checks, required CI gates, or selected final checks.
- Add a **Technical context** subsection to design. Carry forward implementation-relevant findings from exploration: confirmed repository-relative paths and symbols, entry points and control flow, existing patterns and representative code, reusable helpers, tests and fixtures, contracts and dependencies, constraints, and known risks. Explain what to reuse or change and why. Distinguish confirmed findings from assumptions and planned files; keep unresolved questions visible. Do not paste raw investigation logs.
- In design, name the behaviors and regression cases to test and explain the **red-green-refactor** approach. For documentation-only changes or cases where a meaningful failing test is not feasible, record the reason and an alternative check. For each selected final check, record its scope, command or steps, environment, owner, whether it is manual or automated, and what counts as passing.
- In tasks, use one numbered section per outcome. Where practical, deliver a small, verifiable part of the feature rather than grouping work by technical layer. If a section only provides a prerequisite, name what it enables and how to observe that it works.
- Make each task section actionable without rediscovering the codebase: name the relevant implementation and test paths or symbols, the pattern or helper to reuse, and any local constraints. Link to the design for shared rationale rather than duplicating it. Label planned paths as new and note what still needs confirmation. Update the design and affected tasks if implementation invalidates a finding.
- Give each section a unique numeric ID in its heading. List only the sections it actually needs, using IDs that appear earlier in the document, or write `Depends on: none`. No missing, self, or forward dependencies. Keep IDs stable once work starts; update any affected references if the plan must be reordered. Independent sections need not wait for unrelated sections.
- Give each section a `Complexity: C1-C5` rating with a short reason. Include a verification checkbox with the smallest meaningful command or procedure and expected result. The final verification section depends on all implementation sections and tracks the selected final checks and the code review checkbox when requested.

Example task section (commands are illustrative):

```markdown
## 1. Reject invalid import rows

Depends on: none

Complexity: C2 (one validation path)

Outcome: Invalid rows are reported without being saved.

Implementation context: Reuse `validateRow` in `src/import/validate.ts`; extend the existing invalid-input fixture in `tests/import/validation.test.ts` (see Technical context in design).

- [ ] 1.1 Add a regression test for invalid rows and confirm it fails for the expected reason.
- [ ] 1.2 Implement validation and make the test pass.
- [ ] 1.3 Refactor if needed, keeping the test green.
- [ ] 1.4 Verify: run `npm test -- import-validation`; the targeted tests pass.
```

## Rate complexity

Use the highest applicable level based on scope, uncertainty, integration, and impact of failure. This is not a time estimate. Split C4 or C5 work into smaller independently verifiable sections where practical.

| Level | Use for | Example |
| --- | --- | --- |
| C1 | Isolated, well-understood work with negligible risk | Correct a help message |
| C2 | Localized behavior in one module, with a clear test | Reject invalid import rows |
| C3 | Several components or moderate uncertainty | Add a filter across the UI and API |
| C4 | Substantial integration, uncertainty, or regression risk | Coordinate retry behavior with an external service |
| C5 | Architectural, migration-level, or security-critical change | Migrate live data with rollback and compatibility requirements |

## Implement and check each section

1. Start a section only after its listed dependencies have passed their section checks. Report a blocker rather than treating an incomplete dependency as done.
2. For behavior changes, add or update the smallest relevant test before editing production behavior. Observe it fail for the intended reason (**red**), implement the minimum to pass (**green**), then refactor as needed while keeping it green. Follow any documented exception and run its alternate check.
3. Run the section's focused check: prefer a targeted test; otherwise use a relevant build, type check, or observable smoke check. For non-code sections, use a check appropriate to the artifact. Do not rerun the full suite at every checkpoint when a narrower check answers the question. Reuse an already passing targeted TDD run if it covers the section and no relevant code has changed.
4. Record the command or procedure and its result under the section in the change tasks. Keep one current entry, for example `Checkpoint: pass - npm test -- import-validation; 4 tests passed`. Use `fail` or `blocked` with the reason if the check did not pass, and leave the verification checkbox unchecked. Do not declare the section complete or unblock downstream sections until its required check passes. Refresh the evidence if later changes invalidate it.

## Orchestrate a named change

Use the [OpenSpec orchestrator skill](../.agents/skills/openspec-orchestrate/SKILL.md) as an alternative to stock apply for a planned change. In Copilot and Claude use `/openspec-orchestrate <change-name>`, in Codex use `$openspec-orchestrate <change-name>`, and in OpenCode use `@openspec-orchestrate <change-name>` where skill mentions are supported. See [harness routing](../.agents/skills/openspec-orchestrate/harnesses.md) for client limitations.

The skill validates the plan, runs sections serially in fresh workers by default, and uses the existing task checkboxes and checkpoint entries to resume. Workers run verification; the orchestrator checks the recorded evidence rather than repeating their work. It pauses for decisions that require the user and never archives a change.

Model mappings are optional. Use [the example profile](model-profiles.example.json) as a starting point for `openspec/model-profiles.json` (shared) or `openspec/model-profiles.local.json` (gitignored). In a harness object, add an entry such as `"C3": "your-native-model-id"`. Resolution is per harness and rating: local, shared, then the current model. An unavailable configured override falls back to the inherited model with a notice. A client that cannot delegate writable fresh workers asks before using an alternative.

## Code review (when requested)

1. Review the full change diff after all implementation sections pass their checkpoints and before declaring the change ready to archive. Use an independent reviewer when available and authorized; otherwise label the result as self-review.
2. Compare the diff with the spec, design, and established patterns. Check behavior, edge cases, error handling, test coverage, and relevant security and compatibility risks. Look for duplicated logic and missed opportunities to reuse existing helpers; inspect manually if no duplication analyzer is configured.
3. Use the project's configured lint and format checks, type checker or compiler diagnostics, duplication and complexity analyzers, and applicable security static analysis, dependency or license scans, and secret scanning. Reuse current CI results for the same revision where they cover the check; run missing applicable checks when available. Record commands or CI references, results, and any checks not run with a reason. Do not claim unavailable checks passed.
4. Report actionable findings by severity with file and line, impact, and a suggested fix. Distinguish new findings from pre-existing issues. Resolve blocking findings and rerun affected checks before marking the review complete. Record the outcome and any residual risks in the final verification tasks.

## Verify and archive

- Run the final checks selected during planning. Record pass, fail, not run, or pending, with evidence or a reason for each. For checks owned by the user, give them the steps and keep the result pending until they report it. A passing build or unit test is not a substitute for a selected manual or integration check.
- Report the change ready to archive only when the required section checks and selected final checks pass and any requested code review is complete. If the existing workflow allows an explicit user-approved archive override, record what is outstanding and the remaining risk before archiving; do not report the change as verified. In bulk archive, assess each change separately.

## Check the task plan

Read sections top to bottom. Before adding the current ID to the list of seen IDs, check that it is unique and every listed dependency is already in that list. Check each section for a C1-C5 rating and rationale, an observable outcome, actionable implementation context, and a verification checkbox with pass criteria. Confirm that behavior changes have a red-green-refactor sequence (or a documented exception), and that the final section tracks the user's selected checks and code review only if requested. This policy check supplements OpenSpec schema validation; passing one does not imply passing the other.

## Maintain and verify the setup

| Harness | Project instructions |
| --- | --- |
| [Copilot in VS Code](https://code.visualstudio.com/docs/copilot/customization/custom-instructions) | Root [AGENTS.md](../AGENTS.md) directs the agent to read this policy. |
| [Codex](https://learn.chatgpt.com/docs/agent-configuration/agents-md) | Root [AGENTS.md](../AGENTS.md) is read at session start. |
| [Claude Code](https://code.claude.com/docs/en/memory) | Root [CLAUDE.md](../CLAUDE.md) imports this policy. |
| [OpenCode](https://opencode.ai/docs/rules/) | Root [AGENTS.md](../AGENTS.md) applies when opened in this repository with project instructions enabled. |

Keep the policy here and artifact authoring rules in [config.yaml](config.yaml). Do not patch generated prompts or skills; `openspec update` can replace those files. If upgrading OpenSpec or a harness, verify the wiring in a fresh session with project instructions enabled:

1. In a disposable workspace initialized with OpenSpec, create a sample change. Run `openspec instructions proposal --change <name> --json`, repeating for `design` and `tasks`. Confirm they include this policy reference and the artifact rules. The stock `spec-driven` schema applies.
2. In each harness, ask to plan the sample change without mentioning this policy or selecting final tests. Confirm it asks for the decision, then produces sections with dependencies, ratings, tests, and checkpoints. Include a section with no dependencies and one that depends on an earlier section. Change a dependency to a self-reference, missing ID, or later ID and confirm it is flagged by the task-plan check.
3. In a sample apply and verify session, leave a section check failing and a selected manual test pending. Confirm the failing section is not closed and the change is not reported as verified or ready to archive. For a CLI-only check, inspect task progress using `openspec instructions apply --change <name> --json`; it counts checkboxes, not execution evidence.
4. Smoke-test the custom orchestrator in each available harness using a disposable planned change. Include two independent small sections and one dependent section. Check distinct worker identities by default, local/shared model precedence and inherited fallback, and refusal to reuse a worker without context telemetry. Fail one checkpoint and confirm the dependent section is not dispatched. Resume after resolving the blocker and confirm verified sections are not rerun. Leave a user-owned final check pending and confirm the skill asks rather than guessing.

These are repository defaults, not machine-wide settings or hard CLI gates. They depend on the harness loading project instructions and the agent following them. A raw CLI command or disabled or overridden instructions can bypass the policy.