# QueryX List Execution

## Purpose

Define how QueryX list requests combine URL filters and trusted predicates with ordering, pagination, and total counts.

## Requirements

### Requirement: Separate URL and trusted query inputs
The URL contract SHALL expose nullable `Filter`, `OrderBy`, `Skip`, and `Take`. `Offset` and `Limit` SHALL NOT be aliases for new HTTP paging inputs. Trusted callers SHALL be able to supply an `Expression<Func<TEntity, bool>>` to the same list handler used for URL requests. The expression SHALL NOT be HTTP-bindable, SHALL bypass URL mappings, and SHALL combine with the mapped URL filter using AND. Both inputs SHALL compose on the caller's scoped `IQueryable` without compiling delegates or materializing before filtering, sorting, or paging.

#### Scenario: Same handler accepts both inputs
- **WHEN** server code sends a list request with a typed predicate and a URL-style mapped filter
- **THEN** the handler returns only rows satisfying both conditions, and the typed predicate does not invoke mapping callbacks

### Requirement: Typed sorting and deterministic pagination
QueryX SHALL accept comma-separated sort keys, ascending by default and descending with a `-` prefix. It SHALL validate keys through the mapping profile and apply mapped and ordinary keys in their requested precedence. It SHALL apply `Skip` before `Take` after sorting. Negative values SHALL be rejected; `Take = 0` SHALL return no rows. Paging SHALL use a deterministic order, appending a configured unique tie-breaker when needed or rejecting the request if none can be established. The sample HTTP endpoint SHALL configure a bounded default page size and reject a `Take` above its configured maximum.

#### Scenario: Mapped sort retains primary precedence
- **WHEN** a request orders by a custom key followed by a normal key and pages across duplicate key values
- **THEN** the custom key remains primary, the normal key is secondary, and the configured unique tie-breaker stabilizes page boundaries

#### Scenario: Zero and invalid page sizes are distinct
- **WHEN** a request supplies zero, a negative value, or a value above the sample maximum for `Take`
- **THEN** zero returns an empty page while the negative and oversized requests are rejected

### Requirement: Count before pagination and report invalid requests
The sample list handler SHALL count rows after all active filters and before sorting and paging. The Web API SHALL return a client error for invalid query syntax, field access, or paging, without substituting an unfiltered query.

#### Scenario: Count represents all matches
- **WHEN** five scoped rows satisfy the filters and a valid request uses `Skip = 1` and `Take = 2`
- **THEN** the response contains two rows and `TotalCount = 5`

#### Scenario: Invalid URL filter receives HTTP 400
- **WHEN** a URL filter references a field outside the endpoint profile
- **THEN** the sample responds with HTTP 400 and a diagnostic identifying the invalid input