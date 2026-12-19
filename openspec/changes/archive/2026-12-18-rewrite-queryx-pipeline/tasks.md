## 1. Scaffold the portable solution

Depends on: none

Complexity: C2 (new solution and framework wiring)

Outcome: The core and unit-test projects build and xUnit discovers a test.

Implementation context: Create `QueryX.sln`, `src/QueryX/QueryX.csproj`, and `test/QueryX.Tests/QueryX.Tests.csproj` (new). Follow the framework and dependency choices in [Technical context](design.md#technical-context). No behavioral red is applicable to project wiring; use a discovery check.

- [x] 1.1 Add the core and unit-test projects, Superpower, and test discovery wiring.
- [x] 1.2 Verify: `dotnet test test/QueryX.Tests/QueryX.Tests.csproj` builds and discovers at least one passing test.

Checkpoint: pass - `dotnet test test/QueryX.Tests/QueryX.Tests.csproj`; both projects built and 1 test passed, with NU1900 warnings for an unavailable configured audit feed.

## 2. Parse filter grammar and report syntax errors

Depends on: 1

Complexity: C3 (new operands interact with existing grammar and precedence)

Outcome: Filter text produces a positioned syntax tree, or a useful error.

Implementation context: Use `src/QueryX/Parsing/` and `test/QueryX.Tests/FilterParsingTests.cs` (new). Build on the upstream Superpower grammar patterns described in [design](design.md) without reusing the string-array-only node shape.

- [x] 2.1 Add failing cases for precedence, negation, dotted paths, collection scopes, `#`, longest-match operators, old/new lists, quoting, malformed input, and input/depth/size limits.
- [x] 2.2 Implement tokenization, syntax nodes, and diagnostic positions; refactor duplication after green.
- [x] 2.3 Verify: `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --filter FullyQualifiedName~FilterParsingTests` passes all grammar and diagnostic cases.

Checkpoint: pass - `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --filter FullyQualifiedName~FilterParsingTests`; initial compile red for missing parser, 8 passed after implementing grammar and fixing the zero-width token case.

## 3. Bind mapped scalar predicates

Depends on: 2

Complexity: C3 (profile metadata, type conversion, and null semantics)

Outcome: Typed scalar predicates produce the expected in-memory results and invalid input is rejected before execution.

Implementation context: Use `src/QueryX/Mapping/`, `src/QueryX/Filtering/`, and `test/QueryX.Tests/ScalarFilterTests.cs` (new). Follow upstream fluent mapping and fixture patterns in [design](design.md), but bind aliases and their metadata once.

- [x] 3.1 Add failing tests for aliases, conversion of scalar/list literals, derived profile isolation and inherited rules, denied access, member comparisons, Boolean/null, enum/date, string operators, and case folding.
- [x] 3.2 Implement immutable profiles and scoped scalar binding/emission; refactor duplicated resolution and conversion after green.
- [x] 3.3 Verify: `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --filter FullyQualifiedName~ScalarFilterTests` passes the mapping, typing, and diagnostic cases.

Checkpoint: pass - `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --no-restore --filter FullyQualifiedName~ScalarFilterTests --tl:off`; initial compile red for missing profile, then 22 passed. Final review added two failing reference-null cases and repaired the emitter; all 24 scalar cases passed afterward.

## 4. Compose collection and custom predicates

Depends on: 3

Complexity: C3 (nested scopes and occurrence-local predicate composition)

Outcome: Collections and custom factories compose without losing scope, order, or negation.

Implementation context: Extend the planned filtering binder/emitter and add `test/QueryX.Tests/CompositeFilterTests.cs` (new). Use the upstream collection mapping fixture shapes in [design](design.md); don't reuse root-based collection lookup or post-filter callbacks.

- [x] 4.1 Add failing cases for nested `Any`/`All`, string length and collection count, null/empty collections, repeated custom occurrences, OR and negation, and unsupported factory operands.
- [x] 4.2 Implement scoped collection binding and parameter rebinding for factory output; refactor after green without compiled or invoked delegates.
- [x] 4.3 Verify: `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --filter FullyQualifiedName~CompositeFilterTests` passes the scope and composition cases.

Checkpoint: pass - `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --filter FullyQualifiedName~CompositeFilterTests`; initial compile red for missing mappings, then 8 passed.

## 5. Apply trusted filtering, sorting, and paging

Depends on: 3

Complexity: C3 (public request contract and provider-facing ordering expression shapes)

Outcome: Core callers can filter separately from paging and combine trusted expressions with mapped filters.

Implementation context: Use `src/QueryX/QueryRequest.cs`, `src/QueryX/QueryExtensions.cs`, and `test/QueryX.Tests/ListExecutionTests.cs` (new). Preserve the two-phase application in upstream `QueryExtensions` while using typed ordinary/custom keys in request order.

- [x] 5.1 Add failing tests for trusted mapping bypass and AND composition, caller scoping, mixed sort precedence, denied sort keys, stable ties, and null/zero/negative paging values.
- [x] 5.2 Implement the new request and execution APIs; refactor common filter/sort binding after green.
- [x] 5.3 Verify: `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --filter FullyQualifiedName~ListExecutionTests` passes with stable page order and unpaged filtered results available for counting.

Checkpoint: pass - `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --filter FullyQualifiedName~ListExecutionTests`; initial compile red for missing request and sort APIs, then 10 passed.

## 6. Verify relational execution with PostgreSQL

Depends on: 4, 5

Complexity: C3 (real provider and reusable disposable database fixtures)

Outcome: Representative expressions execute server-side with the specified behavior.

Implementation context: Add `test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj` and PostgreSQL fixtures (new), with pinned EF Core/Npgsql and PostgreSQL versions and repeatable seed data. Keep relational dependencies out of the core. See [design](design.md#testing-strategy).

- [x] 6.1 Add PostgreSQL execution probes for nested custom predicates, null paths, date/enum operands, membership, case-folded strings, typed sort keys, and stable pages; record any intended translation or semantic failures before repairing them.
- [x] 6.2 Repair provider-facing expression shapes as needed and refactor after green. If a probe already passes, retain it as coverage and record that no behavior change was needed.
- [x] 6.3 Verify: `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --filter Category=PostgreSql` executes against PostgreSQL and passes without skips or client fallback.

Checkpoint: pass - `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --no-restore --filter Category=PostgreSql`; PostgreSQL 17.12, EF Core 8.0.28, Npgsql EF provider 8.0.11. Seven probes passed initially; negated comparison on a missing path returned no rows instead of three. Explicit null guards fixed the failure. Final review added a direct reference-null probe; 9 passed, 0 skipped afterward.

## 7. Demonstrate and document handler migration

Depends on: 5, 6

Complexity: C3 (HTTP binding, MediatR, relational paging and migration guidance)

Outcome: HTTP and server-side expression callers use the same list handler and receive consistent counts and pages.

Implementation context: Add `samples/QueryX.Samples.WebApi/`, `README.md`, and Web API smoke tests under `test/QueryX.IntegrationTests/` (new). Follow upstream `CardsController`, `ListCardDtoHandler`, `bTitle`, and `EstimatedPoints` examples; reuse section 6's PostgreSQL fixture.

- [x] 7.1 Add failing smoke tests for URL binding/HTTP 400, an internal typed request, count-before-paging, supported HTTP limits, and absent bindable expression fields.
- [x] 7.2 Build the sample endpoint and handler, then refactor after green. Add migration examples for paging fields, explicit profiles, predicate factories, and typed sort selectors; use smoke tests as the executable documentation check.
- [x] 7.3 Verify: `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --filter Category=WebApiSmoke` proves both routes work and demonstrates count-before-paging.

Checkpoint: pass - `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --no-restore --filter Category=WebApiSmoke`; initial compile red for missing sample, then alias-registration failure repaired. PostgreSQL 17.12 smoke run: 8 passed, 0 skipped; HTTP and trusted requests hit one handler and count unpaged matches.

## 8. Final verification and formal review

Depends on: 1, 2, 3, 4, 5, 6, 7

Complexity: C3 (cross-layer acceptance and full-diff review)

Outcome: All selected checks pass and the requested review has no unresolved blockers.

Implementation context: Use the commands, environments, and pass criteria in [Testing Strategy](design.md#testing-strategy). Record one current checkpoint under each section and keep failures or pending results visible.

- [x] 8.1 Run the selected full QueryX unit suite; record results.
- [x] 8.2 Run the selected EF Core/Npgsql PostgreSQL integration checks; record results and versions.
- [x] 8.3 Run the selected sample Web API smoke tests; record binding, typed request, and count-before-paging evidence.
- [x] 8.4 Formally review the full diff after implementation checkpoints. Cover spec alignment, regression gaps, compatibility, duplication, and applicable format/build/analyzer/security checks; record findings, unavailable checks, and whether review was independent. Repair blockers and rerun affected checks.
- [x] 8.5 Verify: selected checks and required gates pass, evidence is recorded, and review has no unresolved blockers.

Checkpoint: pass - .NET SDK 8.0.428, `dotnet test test/QueryX.Tests/QueryX.Tests.csproj --no-restore --tl:off` (51 passed), and `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --no-restore --tl:off` with `--filter Category=PostgreSql` (9 passed) and `--filter Category=WebApiSmoke` (8 passed); no skips. Both integration categories used PostgreSQL 17.12, EF Core 8.0.28, and Npgsql EF provider 8.0.11. The smoke tests verified URL validation and paging, shared MediatR handler execution, and a count of 5 for a 2-row page.

Formal review: Self-review of the full implementation diff; no independent reviewer was available in this runtime. Checked spec alignment, migration/API compatibility, request validation, provider execution, regression coverage, duplication, and complexity. Reproduced and fixed scalar rejection of mapped reference-null comparisons in `src/QueryX/Filtering/FilterExpressions.cs`, then reran the scalar, PostgreSQL, and final acceptance checks. Fixed reported whitespace and reran `dotnet format QueryX.sln --verify-no-changes --no-restore`; passed. Builds and SDK analyzers ran with the suites. `dotnet list QueryX.sln package --vulnerable --include-transitive --source https://api.nuget.org/v3/index.json` reported no known vulnerabilities from NuGet.org. The configured private audit feed returned NU1900, so its data was unavailable. Manual review and a diff scan for common secret patterns found no matches. No CI, standalone security or license scanner, or duplication/complexity analyzer was configured; those tools were not run. No unresolved blocking findings. Provider behavior outside PostgreSQL and case folding across collations remain outside the verified contract.