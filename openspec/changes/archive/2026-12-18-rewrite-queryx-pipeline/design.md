## Context

This major-version rewrite will be built and verified in this workspace. The upstream QueryX source was inspected at `hector-co/QueryX@76854d5`; it is reference material, not code already present in this workspace.

### Technical context

Confirmed upstream paths and behavior:

- `src/QueryX/Parsing/QueryTokenizer.cs` and `QueryParser.cs` under the same directory use Superpower and already parse grouped Boolean expressions, quoted strings, and collection predicates. Reuse the grammar patterns and token precedence; add operand kinds instead of extending the old string-array-only `FilterNode`.
- `src/QueryX/QueryExpressionBuilder.cs` resolves and emits filters together, collects custom filters by name, and looks up nested collection members against the root type. `FilterNodeExtensions.cs` under the same directory re-resolves converters by CLR name. Replace these paths with scoped binding and separate emission.
- `src/QueryX/ModelMappingConfig.cs` and `ModelMapping.cs` support fluent aliases, converters, and ignore flags; cloning drops filter ignores and custom hooks. `Utils/PropertyHelper.cs` also considers non-public properties. Preserve configuration intent, not the reflection defaults or mutable global lifecycle.
- `src/QueryX/QueryExtensions.cs` splits filtering from ordering/paging, defers custom sort keys, and boxes ordinary keys. Keep the two execution phases, but bind and apply typed sort keys in sequence.
- `samples/QueryX.Samples.WebApi/Controllers/CardsController.cs` and `Queries/Cards/ListCardDto.cs` under the sample currently bind and send the same model; `DataAccess/Cards/Queries/ListCardDtoHandler.cs` installs `bTitle` and a custom `EstimatedPoints` filter, counts before paging, and maps to `CardDto`. `Program.cs` uses EF Core/Npgsql with PostgreSQL; MediatR and Mapster are application concerns, not core dependencies.
- `test/QueryX.Tests/QueryableTests.cs`, `MappingTests.cs`, `OrderingAndPagingTests.cs`, and `ExceptionsTest.cs` provide xUnit, LINQ-to-Objects, and fixture patterns. Port behavior as equivalent tests and replace assertions that intentionally change. The upstream library targets `netstandard2.0`; its sample and tests target .NET 8.

Planned new paths: `QueryX.sln`, `src/QueryX/`, `test/QueryX.Tests/`, `test/QueryX.IntegrationTests/`, and `samples/QueryX.Samples.WebApi/`. Use `netstandard2.0` for the core and .NET 8 for sample/tests unless a confirmed tooling or dependency constraint requires revisiting this choice. Keep the solution portable; no upstream checkout or deployment is required.

## Goals / Non-Goals

**Goals:** Predictable URL filtering, extensible mappings, provider-translatable query expressions, a trusted C# entry point, and a sample that proves both routes use the same list logic.

**Non-Goals:** A C#-to-DSL translator, expression deserialization, a general transformation DSL, cursor pagination, guarantees for untested providers, or moving code to the upstream repository.

## Decisions

1. **Parse, bind, emit.** Keep Superpower unless a specific limitation is demonstrated. Parse into syntax with source positions; bind against immutable endpoint profiles; emit expression trees. Unlike string-array operands, explicit literal/list/member/size nodes let binding distinguish both sides and validate types before emission. Use invariant numeric/date parsing, case-insensitive ordinal lookup for member names, and a configurable bound on filter length, nesting, and list size.
2. **Mapping belongs to binding.** Use public readable members exposed by the profile; carry resolved paths, converters, operation restrictions, and predicate/sort factories together. Validate duplicate aliases at profile construction. For child predicates, bind against the collection element profile. Replace callback transformations with per-occurrence predicate factories and compose by rebinding parameters (no `Compile` or `Invoke`). Reshaping operations can be applied explicitly by application code outside QueryX.
3. **Choose semantics, then verify translation.** Treat a missing scalar path as null and a null collection as empty; guard dereferences. Emit supported typed comparisons, nullable lifting and numeric widening without lossy coercion. For case folding, favor provider-translatable lowercasing and document provider/collation differences rather than promising ordinal-ignore-case parity. Use PostgreSQL integration tests to prove actual execution of representative expressions, not just SQL generation.
4. **Separate transport from trusted execution.** Keep `QueryRequest` as a URL DTO; adapt it to an internal MediatR request that can carry an entity predicate. Apply both filters with AND to the caller's already scoped query; count once before ordering/paging. A typed predicate does not use or weaken URL mapping rules. Reject known query-input errors as HTTP 400; do not hide provider or application failures as invalid input.
5. **Order before paging.** Bind custom and ordinary keys to typed selectors and apply in request order. When paging, append an endpoint-configured unique tie-breaker unless the requested ordering is already guaranteed unique; reject paging if deterministic ordering cannot be established. HTTP endpoints configure a positive default page size and maximum; the core does not apply an implicit page size. Reject negative paging and oversized HTTP requests rather than silently changing them.

## Risks / Trade-offs

- Relational providers differ in null handling, case folding, collection operations, and temporal storage. Use PostgreSQL as the sample reference, record unsupported semantics clearly, and never fall back to client evaluation.
- Explicit field exposure and strict errors change legacy behavior but prevent a typo or stale field name from broadening a URL query. Authorization remains part of the caller's base query.
- Predicate factories cannot express arbitrary query transformations. Migrate `Where`-only callbacks to factories, and move joins, limits, and other reshaping logic to explicit application code.

## Migration Plan

Document `Offset` to `Skip`, `Limit` to `Take`, explicit profiles, custom predicate factories, and typed sort selectors. Retain the old unbracketed list grammar but show brackets in new examples. Keep callers on the old major version until their client URLs and mappings are migrated. Verify locally before any separate upstream move.

## Relational Fixture

Use PostgreSQL 17.12 (Docker image `postgres:17.12` or Windows package `embedded-postgres@17.12.0-beta.19`), EF Core 8.0.28, and the Npgsql EF provider 8.0.11. Set `QUERYX_TEST_POSTGRES` to a disposable server's admin connection string with `CREATEDB` access. Each fixture creates and drops its own database. The relational probes seed fixed IDs, UTC timestamps, nullable navigation paths, and tied sort keys.

## Testing Strategy

For each behavioral section, add a scoped failing test first, confirm the intended failure, implement the minimum, then refactor with the test green. In the empty workspace, a reference/compile failure for a missing API is an acceptable first red when followed by a behavioral assertion. Project scaffolding and migration docs have no meaningful behavioral red; build/discovery and an executable migration example are their alternate checks.

| Final check | Scope and procedure | Environment / owner | Pass criteria |
|---|---|---|---|
| Full QueryX unit suite (automated) | `dotnet test test/QueryX.Tests/QueryX.Tests.csproj` | .NET 8 SDK; implementation agent | All tests pass, including grammar, binding, mapping regressions, trusted filtering, and ordering/paging |
| EF Core/Npgsql integration (automated) | `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --filter Category=PostgreSql` | .NET 8 SDK and a disposable seeded PostgreSQL instance; implementation agent | Queries execute on PostgreSQL with expected rows/order/count, including nested predicates, nulls, strings, and temporal cases; no skipped tests or client fallback |
| Sample Web API smoke (automated) | `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --filter Category=WebApiSmoke` | .NET 8 SDK, in-process sample host and same disposable PostgreSQL environment; implementation agent | HTTP URL binding and validation work, in-process typed request reaches the same handler, and `TotalCount` reflects filtering before paging |
| Formal review | Review full diff after section checkpoints; inspect correctness, migration, duplication, and applicable static checks. Record tool evidence and gaps. | Implementation agent; independent reviewer if available and authorized, otherwise labeled self-review | Blocking findings resolved and affected checks rerun |