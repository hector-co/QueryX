## Context

Passing a profile explicitly makes the URL exposure policy clear. Most callers should instead be able to use an application-selected default without constructing an executor. The executor implemented in the first iteration is not part of the target API.

### Technical context

- [QueryExtensions](../../../src/QueryX/QueryExtensions.cs) owns the two-phase flow. `ApplyFilters` adds the optional trusted predicate to the caller's source and invokes `QueryFilter.Create` only for a nonblank URL filter. `ApplyOrderingAndPaging` resolves sort aliases, validates paging, and enforces a unique order. Reuse these methods; do not duplicate binding or sorting logic.
- [QueryProfile](../../../src/QueryX/Mapping/QueryProfile.cs) already uses immutable fluent configuration and case-insensitive aliases. Profiles can contain converters, factories, sort selectors, and tie-breakers. Store the configured instance rather than copying or deriving its policies.
- [ListCardsHandler](../../../samples/QueryX.Samples.WebApi/ListCards.cs) already has a configured profile, an explicitly scoped query, an unpaged count, and a separate page query. Move profile registration to application startup without changing the route, DTO, error handling, or caller scope.
- [ListExecutionTests](../../../test/QueryX.Tests/ListExecutionTests.cs) contains reusable LINQ-to-Objects fixtures. [WebApiSmokeTests](../../../test/QueryX.IntegrationTests/WebApiSmokeTests.cs) exercises HTTP and trusted requests using the disposable [PostgreSQL fixture](../../../test/QueryX.IntegrationTests/PostgreSqlDatabase.cs).
- Remove [QueryExecutor](../../../src/QueryX/QueryExecutor.cs). The core remains .NET Standard 2.0 and independent of DI and EF Core.

## Goals / Non-Goals

**Goals:** Configure a shared default once per entity, allow endpoints to override it explicitly, and preserve separate filter and page queries.

**Non-goals:** Runtime default replacement, discovery without opt-in, attribute or navigation discovery, a new query provider, or changes to the URL contract.

## Decisions

1. Register the immutable profile at application startup with `QueryDefaults.Register<Card>(profile)`. Key configuration by the exact entity type and synchronize publication so concurrent requests see one shared result. Reject null profiles, duplicate registrations, and changes after the first implicit lookup for that type. Do not retain request, query, or service-provider state.
2. Resolve at most one profile per phase: explicit argument, then registered default, then a cached convention profile when explicitly enabled for the entity. Do not merge profiles or fall back on alias failure. Build convention mappings using the existing scalar support and typed member selectors. Do not infer uniqueness, including from `Id`.
3. Add filter-only `source.ApplyQuery(request, profile: profile, trustedPredicate: predicate, limits: limits)` with optional profile, predicate, and limits. Skip resolution for null, empty, or whitespace filters; return the caller's source unchanged when there is no trusted predicate. Reuse existing filter validation and composition. Keep the explicit `ApplyFilters` API.
4. Add `filtered.ApplyOrderingAndPaging(request)` alongside the existing explicit overload. A request without sorting or pagination does not require implicit resolution. Otherwise reuse the same selection policy and existing typed order and paging validation. A caller overriding both phases passes the same explicit profile to both calls. No query is materialized by either phase.

## Risks / Trade-offs

- A shared entity default cannot distinguish public and admin endpoints. Register only mappings appropriate for all callers that omit a profile, and use explicit profiles wherever endpoint policy differs.
- Filters, sorts, and counts can reveal data not projected in the response. Leave convention discovery off for external endpoints unless the full supported scalar surface is intentionally public; newly added scalar properties can expand that surface.
- An immutable profile can still contain delegates that capture mutable state. Registered converters and predicate factories must be safe for their shared lifetime and concurrent use.

## Migration Plan

Replace executor calls with the direct extensions. The Cards sample registers its existing allowlist and tie-breaker at startup, leaves discovery off, filters its scoped source with `ApplyQuery`, and applies ordering/paging separately. Callers with different policies can keep using explicit profiles. No data or URL migration is required.

## Testing Strategy

Add failing tests before behavior changes, observe the expected failure, implement the smallest change, and refactor only with green tests. Use distinct entity fixtures for cases with different startup settings so tests need no runtime reset. Replace executor-specific tests with direct extension coverage, retaining behavioral assertions. The sample substitution intentionally preserves observable behavior, so use the existing HTTP and trusted smoke tests as its alternate check. Check documentation snippets against the sample and core API.

| Final check | Scope and procedure | Environment / owner | Pass criteria |
| --- | --- | --- | --- |
| Full unit suite (automated) | `dotnet test test/QueryX.Tests/QueryX.Tests.csproj` | .NET 8 SDK; implementation agent | Precedence, entity isolation, opt-in exposure, blank filters, validation, and deterministic paging pass. |
| PostgreSQL integration (automated) | `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --filter Category=PostgreSql` | .NET 8 SDK, disposable PostgreSQL 17.12 and `QUERYX_TEST_POSTGRES`; implementation agent | Existing translation probes execute on PostgreSQL with expected rows and no skips. |
| Web API smoke (automated) | `dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --filter Category=WebApiSmoke` | Same PostgreSQL environment and in-process sample host; implementation agent | Direct calls use the registered profile, mapped requests return expected counts/pages, and invalid requests still return 400, with no skips. |
| Formal review | Review the full diff and applicable build, formatting, analysis, and security gates per the [workflow](../../WORKFLOW.md). | Implementation agent; independent reviewer if available and authorized, otherwise labeled self-review | No unresolved blocking findings; rerun affected checks after repairs and record any unavailable checks. |

## Open Questions

None blocking.