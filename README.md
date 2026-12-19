# QueryX

QueryX adds filtering, sorting, and paging to `IQueryable<T>`. It translates URL query terms into typed LINQ expressions using a query profile. Queries stay deferred and can be composed with trusted C# predicates. The core targets .NET Standard 2.0 and does not depend on ASP.NET Core or EF Core.

## Breaking changes from the previous version

This rewrite is not a drop-in upgrade. Update C# callers, public URLs, and endpoint mappings together.

| Previous version | This implementation |
| --- | --- |
| `QueryModel` with `Filter`, `OrderBy`, `Offset`, and `Limit` | `QueryRequest` keeps `Filter` and `OrderBy`. Rename `Offset` to `Skip` and `Limit` to `Take`; legacy paging names have no effect. |
| Legacy `ApplyQuery` and string-based ordering/paging overloads | Use filter-only `ApplyQuery(request[, profile])` and a separate `ApplyOrderingAndPaging(request[, profile])` call. |
| Global `QueryMappingConfig` and implicit member exposure | Pass an explicit, immutable `QueryProfile<TEntity>` or register one default per entity type at startup. Convention discovery is opt-in. Unmapped and prohibited aliases are rejected. |
| `CustomFilter` callbacks that run after normal filtering | Use `MapPredicate<TValue>` for `Where`-style logic. Each predicate is evaluated in its original Boolean and collection scope. Keep joins, limits, and other query transformations outside QueryX. |
| `CustomSort` callbacks | Use typed selectors with `MapSort` for a new alias or `WithSort` for an existing alias. Ordinary and custom keys are applied in the requested order. |
| Invalid terms could be ignored | Invalid terms raise `QueryInputException`; the sample returns HTTP 400. |
| Paging without a guaranteed unique order | Declare a unique sort key or configure a unique tie-breaker. Negative paging values are rejected, and `Take=0` returns an empty page. |

Legacy unbracketed membership lists such as `number |= 1,2` still work. Prefer `number |= [1,2]` in new filters.

## Installation

This checkout contains the rewritten source. From the repository root, add a reference to [the core project](src/QueryX/QueryX.csproj) from your application:

```sh
dotnet add path/to/MyApp.csproj reference src/QueryX/QueryX.csproj
```

## Usage

Map only the fields clients should be able to query. Start with an `IQueryable<Card>` that already enforces the caller's access rules. In this example, the trusted C# predicate and URL filter are combined with AND; neither can widen the base query.

```csharp
using QueryX;

var profile = new QueryProfile<Card>()
    .Map("number", card => card.Id, uniqueSort: true)
    .Map("bTitle", card => card.Title)
    .MapSort("estimatedPoints", card => card.Points * 2)
    .WithTieBreaker(card => card.Id);

var request = new QueryRequest
{
    Filter = "bTitle =-* 'backend'",
    OrderBy = "-estimatedPoints,number",
    Skip = 0,
    Take = 10
};

var filtered = scopedCards.ApplyFilters(request, profile, card => card.Points >= 3);
var page = filtered.ApplyOrderingAndPaging(request, profile);
var totalCount = await filtered.CountAsync(cancellationToken);
var items = await page.ToListAsync(cancellationToken);
```

`CountAsync` and `ToListAsync` in this example are EF Core methods. To use only the URL filter, omit the trusted predicate. To build just the filter expression, call `QueryFilter.Create(filter, profile)`.

### Share a default profile

Register the example profile once at application startup with `QueryDefaults.Register<Card>(profile)`. Then omit the profile when calling either extension:

```csharp
var filtered = scopedCards.ApplyQuery(request, trustedPredicate: card => card.Points >= 3);
var page = filtered.ApplyOrderingAndPaging(request);
```

The registered profile is shared by all callers using that exact entity type. Duplicate registrations and configuration changes after the first implicit lookup are rejected. For endpoints that expose different fields, pass the endpoint's profile explicitly to both phases. It replaces the shared default for those calls; aliases are not merged. The explicit `ApplyFilters(request, profile)` call still works. Replace any `QueryExecutor<TEntity>` calls with these extensions.

```csharp
var filtered = scopedCards.ApplyQuery(request, profile: endpointProfile);
var page = filtered.ApplyOrderingAndPaging(request, endpointProfile);
```

As a fallback, opt in at startup with `QueryDefaults.EnableConventions<Card>()`. With no explicit or registered profile, QueryX caches a profile of supported public readable scalar properties by name. It does not expose navigations or collections or treat `Id` as a unique sort key. Use a configured profile for paging. Leave discovery disabled unless every supported scalar is safe to expose: filters, order, and counts can reveal information even about fields omitted from the response.

A blank URL filter needs no profile and applies only the trusted predicate, if supplied. A nonblank URL filter without an applicable profile is rejected rather than ignored.

## Filtering

| Operators | Meaning |
| --- | --- |
| `==`, `!=` | Equality and inequality |
| `<`, `<=`, `>`, `>=` | Comparison of compatible operands |
| `-=-`, `=-`, `-=` | String contains, starts with, and ends with |
| `\|=` | Membership in a list; `[]` matches nothing |
| `!`, `&`, `;`, `\|` | NOT, AND, alternate AND, and OR |

NOT binds before AND, and AND binds before OR. Use parentheses to override precedence. A bare Boolean alias means equality to `true`; negating it also matches null when the Boolean is nullable.

```text
number > 1; !(bTitle =-* 'draft' | number |= [2,3])
bTitle -=- 'O''Brien'
bTitle# >= 8
```

- Quote strings, characters, GUIDs, enum names, and ISO dates or timestamps with single quotes. Double an apostrophe to escape it. Write numbers, enum integers, `true`, `false`, and `null` without quotes. Date-only `DateTimeOffset` literals mean midnight UTC; timestamps for that type require `Z` or an explicit offset.
- Append `*` to a string equality, inequality, membership, or substring operator to fold case, as in `bTitle ==* 'BACKEND'`. Case folding uses lowercasing; behavior can vary with culture, provider, and database collation.
- Use mapped names on both sides to compare compatible members, for example `quantity > product.stock`. A missing scalar path behaves like null. Two nulls compare equal; relational and substring comparisons with a null operand are false before negation.
- Register an element profile with `MapCollection` to use `owners(active)` for any matching element or `owners*(active)` for all elements. Nested predicates resolve names in their own element profile. Null collections behave like empty collections: `Any` is false, `All` is true, and `owners#` is zero. For strings, `#` returns length or null.

For example, `owners(active & name =-* 'ann')` requires an `owners` collection mapping and an element profile that exposes `active` and `name`. Those aliases are not exposed by the sample Cards endpoint.

## Sorting and paging

Separate `OrderBy` keys with commas. Keys sort ascending unless prefixed with `-`. For example, `-estimatedPoints,bTitle` sorts by estimated points descending, then title ascending. When `Skip` or `Take` is supplied, set `uniqueSort: true` on an actually unique `Map` key, use `unique: true` on a unique custom selector, or configure `WithTieBreaker` with a unique selector such as the primary key. QueryX appends the tie-breaker when the requested keys do not establish uniqueness, and rejects paging if no deterministic order is configured.

Sorting runs before `Skip`, then `Take`. The core applies no implicit page size. The sample HTTP endpoint defaults `Take` to 25 and rejects values above 100. Count the filtered query, not the page, for the total number of matches.

## Customize a profile

- Use `Map` to expose a public readable property path under a case-insensitive alias. Set `allowFilter` and `allowSort` independently. An optional literal converter applies to scalar and list literals, not to member references.
- Use `WithAccess` to derive a profile with different access rules without mutating the original. Each fluent configuration call returns a profile; keep the returned value or chain the calls.
- Pass `FilterLimits` to `ApplyQuery`, `ApplyFilters`, or `QueryFilter.Create` to set the maximum filter length, nesting depth, and membership list size. Invalid input raises `QueryInputException`, with a zero-based filter position when available.

### Custom filters

Use `MapPredicate<TValue>` when a filter alias represents a calculation or business rule rather than a single property. The factory returns an `Expression<Func<TEntity, bool>>`. `TValue` is the type QueryX binds literal operands to, not the type of the entity or the predicate result.

```csharp
using System.Linq.Expressions;
using QueryX;

var common = new QueryProfile<Card>()
    .Map("number", card => card.Id, uniqueSort: true)
    .WithTieBreaker(card => card.Id);

QueryProfile<Card> WithEstimate(int multiplier) => common
    .MapPredicate<int>("estimatedPoints", operand => operand is
        {
            Operator: "<",
            Kind: QueryOperandKind.Literal,
            FoldCase: false,
            Values: [ConstantExpression { Value: int limit }]
        }
        ? card => card.Points * multiplier < limit
        : null)
    .WithSort("estimatedPoints", card => card.Points * multiplier);

var standard = WithEstimate(2);
var alternative = WithEstimate(3);
var sortOnly = standard.WithAccess("estimatedPoints", allowFilter: false);
```

**Overriding behavior.** Pass the profile you want to `ApplyFilters`. To give the same alias different filter logic, build a second profile from shared mappings **before** registering that alias, as above. Calling `MapPredicate` again on a profile that already defines the alias throws; there is no in-place factory override. `WithAccess` can disable filtering without removing the sort selector, and `WithSort` can replace the sort selector without changing the filter. Neither changes the original profile.

**Evaluation.** QueryX calls the factory once per occurrence while building the query, not once per row. It passes the operator, the `FoldCase` flag, and the bound operand kind and expressions (`Literal`, `List`, or `Member`). The factory decides which combinations it supports. In the example, `estimatedPoints |= [1,2]` is rejected because the factory returns `null`; QueryX does not drop the term or fall back to another filter.

With `standard`, `estimatedPoints < 5 | !(estimatedPoints < 9)` calls the factory twice and produces the equivalent of `card.Points * 2 < 5 || !(card.Points * 2 < 9)`. QueryX inserts each returned expression where the term appeared, so grouping, negation, and `Any`/`All` scope are preserved. The query provider evaluates the composed expression when the query runs. For EF Core, return expressions the database provider can translate rather than invoking arbitrary C# methods.

## ASP.NET Core sample

Bind only `QueryRequest` from the URL. The [Cards controller](samples/QueryX.Samples.WebApi/CardsController.cs) sends that DTO to the list handler. Server-side code can send the same MediatR request with an expression, for example `new ListCards(new QueryRequest { Take = 10 }, card => card.Points >= 3)`. That expression is not an HTTP field and does not go through URL mappings. The handler filters the scoped query, counts all matches, then returns the requested page.

To run the sample, set `ConnectionStrings__QueryX` to a disposable PostgreSQL database and `SeedDemoData=true` to create the schema and sample data on first run. Run `dotnet run --project samples/QueryX.Samples.WebApi`, then request `/cards?Filter=bTitle%20%3D-%2A%20%27backend%27&OrderBy=-estimatedPoints&Take=2` on the reported URL. URL-encode filter values before sending them.

## Verify

Use the .NET 8 SDK and a disposable PostgreSQL 17.12 server (for example, `postgres:17.12`). Put the admin connection string for the disposable server in `QUERYX_TEST_POSTGRES` with `CREATEDB` access. The integration fixtures create, seed, and remove their own databases. The tests fail rather than skip if the server is unavailable.

```sh
dotnet test test/QueryX.Tests/QueryX.Tests.csproj
dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --filter Category=PostgreSql
dotnet test test/QueryX.IntegrationTests/QueryX.IntegrationTests.csproj --filter Category=WebApiSmoke
```

The relational and Web API tests verify execution on PostgreSQL. Other `IQueryable<T>` providers may translate expressions differently.