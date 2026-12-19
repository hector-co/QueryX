## Why

The first implementation introduced `QueryExecutor<TEntity>` to avoid repeating a profile, but callers still have to construct and use an extra object. Restore direct query extension calls with a startup-configured default and a deliberate opt-in to legacy-style discovery.

## What Changes

- **BREAKING** relative to the in-progress implementation: remove `QueryExecutor<TEntity>` and migrate its sample and documentation to direct query extensions.
- Add filter-only `ApplyQuery(request, profile: ..., trustedPredicate: ..., limits: ...)` and no-profile ordering/paging. Preserve the existing explicit-profile `ApplyFilters` and `ApplyOrderingAndPaging` calls.
- Select an explicit call-site profile first, then the shared startup-registered default for the entity, then a cached convention profile if explicitly enabled. An override replaces the default; profiles are never merged.
- Convention discovery is off by default and covers supported public scalar properties only. A blank URL filter needs no profile; a nonblank filter with no available profile is rejected. Paging still requires an explicitly established unique order.

## Capabilities

### New Capabilities

- `queryx-configured-profiles`: direct query extensions with shared startup defaults, explicit overrides, and opt-in convention profiles.

### Modified Capabilities

- `queryx-filtering`: allow explicitly opted-in scalar convention profiles as an alternative to explicitly mapped fields, without changing validation or expression semantics.

## Impact

Core API, startup configuration, sample wiring, tests, and README examples. The sample retains its existing public aliases and does not enable discovery. No change to HTTP binding or filter grammar, and no new framework dependency or package.

## Verification Decisions

- Retain the selected full unit, PostgreSQL, and Web API smoke suites. Re-run them after the revision; the earlier executor results do not verify default resolution, convention exposure, or the revised sample.
- Perform a formal code review after implementation. No separate manual HTTP smoke test was selected; the automated Web API smoke suite exercises the HTTP contract.