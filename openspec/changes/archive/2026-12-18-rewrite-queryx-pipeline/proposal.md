## Why

QueryX list handlers currently require strings even from C# callers, while custom filters can change the meaning of Boolean expressions by running after them. A major-version rewrite can fix both while preserving the mappings that let applications define their public query vocabulary.

## What Changes

- **BREAKING**: Use `QueryRequest` with `Filter`, `OrderBy`, `Skip`, and `Take` for URL binding. Document migration from `QueryModel` and `Offset`/`Limit`; those names are not accepted as paging inputs by the new contract.
- Extend the existing grammar with Boolean shorthand, property comparisons, bracketed membership lists, and collection count/string length. Retain the unbracketed membership spelling and existing operators.
- **BREAKING**: Replace implicit post-filter callbacks with in-place predicate mappings. Preserve aliases, converters, and operation-specific field restrictions, with explicit opt-in exposure for HTTP queries.
- Accept trusted C# predicates separately from URL input. Demonstrate both in the same list handler and count filtered rows before sorting and paging.
- **BREAKING**: Reject invalid filter/sort terms and invalid page sizes instead of silently dropping them. Apply sort keys in their requested order, including mapped keys, and require deterministic paging.

## Capabilities

### New Capabilities

- `queryx-filtering`: URL grammar, operand binding, mapping profiles, and in-place custom predicates.
- `queryx-list-execution`: URL contract, trusted predicates, ordering, pagination, and handler integration.

### Modified Capabilities

None. This workspace has no existing main specs.

## Impact

- Implement in this workspace using a portable QueryX-style library, tests, and Web API sample. Moving the result to the upstream QueryX repository is a later operation and is not part of this change.
- Existing QueryX callers need migration guidance for request models, mappings, custom transformations, invalid requests, and paging. The core stays independent of EF Core and ASP.NET Core; the sample and relational tests exercise EF Core/Npgsql with PostgreSQL.

## Verification Decisions

- Run the full QueryX test suite, EF Core/Npgsql integration tests against PostgreSQL, and a sample Web API smoke test that covers URL binding, trusted predicates, and count-before-paging.
- Perform a formal code review after implementation. No browser UI testing applies because the sample is an HTTP API.