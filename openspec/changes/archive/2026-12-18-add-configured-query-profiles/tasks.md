Sections 1-3 are historical evidence for the superseded executor implementation. They do not verify the revised target; sections 4-6 track the outstanding work and fresh acceptance evidence.

## 1. Reuse an endpoint profile for query execution

Depends on: none

Complexity: C2 (one thin API over existing query extensions, with focused unit tests)

Outcome: Callers configure a profile once and reuse it for filtering and paging without changing the existing explicit-profile API.

Implementation context: Add `src/QueryX/QueryExecutor.cs` (new); delegate to both existing methods in `src/QueryX/QueryExtensions.cs`. Extend the LINQ-to-Objects fixtures in `test/QueryX.Tests/ListExecutionTests.cs`. See [design](design.md#technical-context) and the [configured-profile spec](specs/queryx-configured-profiles/spec.md).

- [x] 1.1 Add failing cases for null configuration, independent allowlists for the same entity, blank URL filter with a trusted predicate, and an unpaged filtered count plus a stable page. Confirm the expected red result.
- [x] 1.2 Implement the immutable configured executor. Preserve trusted predicate and `FilterLimits` forwarding, deferred execution, missing tie-breaker errors, and explicit-profile compatibility. Refactor with tests green.
- [x] 1.3 Verify: `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --filter FullyQualifiedName~ListExecutionTests`; the new and existing list execution cases pass.

Checkpoint: pass - `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --no-restore --tl:off --filter FullyQualifiedName~ListExecutionTests`; compile red for missing `QueryExecutor<TEntity>`, then 17 passed and 0 skipped.

## 2. Adopt the configured default in the sample

Depends on: 1

Complexity: C2 (localized sample wiring and documentation; exercises HTTP and trusted requests)

Outcome: The sample uses one endpoint-owned profile without changing HTTP inputs, the allowlist, or the handler's count and paging behavior.

Implementation context: Reuse the static endpoint profile and scoped query in `samples/QueryX.Samples.WebApi/ListCards.cs`. Use `test/QueryX.IntegrationTests/WebApiSmokeTests.cs` and its disposable PostgreSQL fixture for the alternate check; no new red is expected for behavior-preserving wiring.

- [x] 2.1 Update `ListCardsHandler` to use one configured executor for both phases. Keep the existing mapped, restricted, and trusted smoke cases as regression evidence.
- [x] 2.2 Update `README.md` with the reusable executor and the optional application-owned one-argument wrapper. Explain why the library does not choose a default by entity type or reflect public members.
- [x] 2.3 Verify: `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --filter Category=WebApiSmoke` passes with no skips; confirm the README calls match the implemented API.

Checkpoint: pass - `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --no-restore --tl:off --filter Category=WebApiSmoke` on .NET SDK 8.0.428 and PostgreSQL 17.12; 8 passed, 0 skipped. The README calls match the executor signatures and sample wiring.

## 3. Final verification and formal review

Depends on: 1, 2

Complexity: C3 (acceptance across unit, database, and HTTP layers plus full-diff review)

Outcome: The user-selected checks pass and the review has no unresolved blockers.

Implementation context: Use the commands, environments, and pass criteria in [Testing Strategy](design.md#testing-strategy).

- [x] 3.1 Run the full QueryX unit suite and record the result.
- [x] 3.2 Run the PostgreSQL integration and Web API smoke suites and record versions and results. Reuse passing smoke evidence if there have been no relevant changes since section 2.
- [x] 3.3 Review the full diff for spec alignment, compatibility, alias exposure, duplication, and applicable format/build/analyzer/security gates. Record findings, unavailable checks, and review independence. Resolve blockers and rerun affected checks.
- [x] 3.4 Verify: selected checks and required gates pass, evidence is recorded, and review has no unresolved blockers.

Checkpoint: pass - .NET SDK 8.0.428, `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --no-restore --tl:off` (58 passed) and `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --no-restore --tl:off --filter Category=PostgreSql` (9 passed); reused section 2 `Category=WebApiSmoke` (8 passed) because implementation and test files did not change after that checkpoint. No skips. Both integration categories used PostgreSQL 17.12, EF Core 8.0.28, and Npgsql EF provider 8.0.11.

Formal review: Self-review of the full diff; no independent writable worker was available. Confirmed the executor delegates both phases to the existing extensions, captures only the explicit profile, and introduces no alternate resolution or global state. Reviewed caller scope, trusted predicate and filter-limit forwarding, deterministic paging, sample wiring, docs, and regression coverage. No blocking findings. Builds and SDK analyzers ran with the suites; `dotnet format QueryX.sln --verify-no-changes --no-restore --include src/QueryX/QueryExecutor.cs samples/QueryX.Samples.WebApi/ListCards.cs test/QueryX.Tests/ListExecutionTests.cs` passed with a workspace-load warning. `git diff HEAD --check` and a scoped scan for common secret patterns passed. `dotnet list QueryX.sln package --vulnerable --include-transitive --source https://api.nuget.org/v3/index.json` found no known vulnerabilities from NuGet.org; the configured private audit feed returned NU1900. No new dependencies, and no separate CI, security, license, or duplication analyzer was configured; none was run. Profile-owned delegate thread safety remains the caller's responsibility.

## 4. Resolve shared profiles in direct extensions

Depends on: none

Complexity: C3 (shared configuration, alias exposure, and two existing query phases)

Outcome: Direct filtering and paging select exactly one profile; omitted profiles never expose scalar members unless configured.

Implementation context: Reuse `src/QueryX/QueryExtensions.cs`, `src/QueryX/Mapping/QueryProfile.cs`, and the LINQ-to-Objects fixtures in `test/QueryX.Tests/ListExecutionTests.cs`. Follow [Decisions](design.md#decisions).

- [x] 4.1 Add focused tests and observe red for shared defaults per type, duplicate and late registration, explicit override without merging, registered defaults taking precedence over enabled conventions, cached scalar-only conventions, and no discovery by default.
- [x] 4.2 Cover blank filters with and without a trusted predicate, nonblank filters or paging without a profile, unpaged counts, and deterministic paging. Implement the direct extensions and shared resolution; refactor with tests green.
- [x] 4.3 Verify: `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --filter FullyQualifiedName~ListExecutionTests`; all profile resolution and existing list behavior cases pass.

Checkpoint: pass - `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --no-restore --tl:off --filter FullyQualifiedName~ListExecutionTests`; expected missing-API compile failure, then 21 passed and 0 skipped.

## 5. Remove the executor and migrate its callers

Depends on: 4

Complexity: C2 (one API removal with sample, test, and documentation migration)

Outcome: The executor type and its usages are removed, and the sample still exposes only its existing aliases.

Implementation context: Register the existing Cards profile at startup, remove `src/QueryX/QueryExecutor.cs`, migrate remaining executor tests, and update the README. Use the existing Web API smoke suite as the alternate regression check for behavior-preserving sample wiring.

- [x] 5.1 Migrate the Cards handler to the direct extensions without changing its trusted scope, count, or paging. Remove executor usages and document the new default, opt-in, and explicit override paths.
- [x] 5.2 Verify: rerun `ListExecutionTests` and `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --filter Category=WebApiSmoke`; all cases pass with no skips and docs match the API.

Checkpoint: pass - `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --no-restore --tl:off --filter FullyQualifiedName~ListExecutionTests` (14 passed) and `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --no-restore --tl:off --filter Category=WebApiSmoke` (8 passed) on .NET SDK 10.0.300 targeting .NET 8 and PostgreSQL 17.12; no skips. Checked README examples against the extensions and sample wiring.

## 6. Verify and review the revised API

Depends on: 4, 5

Complexity: C3 (unit, database, HTTP, and full-diff acceptance)

Outcome: The revised behavior passes the selected checks and formal review has no unresolved blockers.

Implementation context: Use the commands, environments, and pass criteria in [Testing Strategy](design.md#testing-strategy).

- [x] 6.1 Verify: run the full QueryX unit suite and PostgreSQL and Web API integration suites with no skips; record fresh results or reuse section 5 smoke evidence only when still applicable.
- [x] 6.2 Perform and record formal review of the revised full diff and applicable gates, especially public alias exposure, compatibility, and shared configuration lifetime. Resolve blockers and rerun affected checks.

Checkpoint: pass - .NET SDK 8.0.428, `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --no-restore --tl:off` (55 passed), and `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --no-restore --tl:off --filter "Category=PostgreSql|Category=WebApiSmoke"` (17 passed: 9 PostgreSQL, 8 Web API) on PostgreSQL 17.12. No skips.

Formal review: Self-review of the revised diff; no independent writable worker was available. Reviewed profile precedence, registration locking, case-insensitive scalar exposure, caller scoping, deferred filtering, typed sorting, sample startup across repeated hosts, and compatibility. Found and fixed implicit fallback when null was passed to the existing explicit paging overload; the affected tests were rerun. No unresolved blockers. Builds and compiler analyzers ran with the suites. Scoped `dotnet format --verify-no-changes --no-restore` passed with a workspace-load warning. `git diff HEAD --check` and a scoped scan of added lines for common credential patterns passed. Public NuGet dependency audit reported no known vulnerabilities; the configured private feed remained unavailable (NU1900). No dependencies were added. No separate configured CI, security, license, or duplication checks were run.