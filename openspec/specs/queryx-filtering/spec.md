# QueryX Filtering

## Purpose

Define the QueryX filter language and how filters are bound to exposed members and composed into typed predicates.

## Requirements

### Requirement: Filter grammar and precedence
QueryX SHALL support `==`, `!=`, `<`, `<=`, `>`, `>=`, `=-`, `-=-`, `-=`, `|=`, grouping, and unary negation. `&` and `;` SHALL mean AND and bind more tightly than `|`. `!` SHALL negate the following predicate or group. A bare Boolean path SHALL mean comparison with `true`; for nullable Booleans the negation SHALL be its Boolean complement, including null. Strings SHALL be single-quoted with doubled single quotes for escaping. `|=` SHALL accept bracketed lists and legacy comma-separated literals; `[]` SHALL match no row.

#### Scenario: Mixed Boolean predicates and membership
- **WHEN** a caller supplies `active; id |= [1, 2] | !(active)`
- **THEN** QueryX matches active rows with IDs 1 or 2 and rows for which `active` is not true

#### Scenario: Quoted delimiters and escape characters
- **WHEN** a caller filters using `name |= ['O''Brien, Jr.', 'A|B']`
- **THEN** apostrophes, commas, and pipes inside the quotes are treated as part of the values

### Requirement: Typed operands and defined null behavior
QueryX SHALL resolve both sides of property comparisons case-insensitively in the current scope and permit only type-compatible operands. It SHALL accept quoted ISO dates or timestamps for temporal properties, treating date-only `DateTimeOffset` literals as midnight UTC and requiring an explicit offset for timestamp-form `DateTimeOffset` literals. It SHALL accept quoted enum names and integral values that fit the underlying enum type, Boolean literals, and `null` for nullable/reference comparisons. Missing scalar paths SHALL act as null: null equals null, relational and substring predicates with null operands are false, and negation complements the predicate result. QueryX SHALL support `*` on equality, inequality, membership, and substring comparisons for string operands and document provider/collation-dependent case folding.

#### Scenario: Property comparison in collection scope
- **WHEN** a caller supplies `details(quantity > product.stock)`
- **THEN** each detail compares its quantity to its own product stock and a missing product does not satisfy the comparison

#### Scenario: Scalar literals bind to their destination types
- **WHEN** a caller supplies `emailState == 'NotConfirmed' & birthday > '2000-01-01' & deletedAt == null`
- **THEN** QueryX compares the enum, the UTC date boundary for `DateTimeOffset`, and the nullable field rather than comparing their string representations

### Requirement: Collection predicates and size
QueryX SHALL support `path(predicate)` for `Any`, `path*(predicate)` for `All`, and `path#` for collection count or string length. Collection predicates SHALL support nesting and use the element model at each level. A null collection SHALL behave like an empty collection; the length of a null string SHALL be null.

#### Scenario: Nested count and negation
- **WHEN** a caller uses `saleOrders(details# == 2 & !cancelled)`
- **THEN** only customers with at least one non-cancelled order with two details match

#### Scenario: All on an empty collection
- **WHEN** a customer has no sale orders and is filtered by `saleOrders*(!cancelled)`
- **THEN** the customer matches

### Requirement: Explicit mapping and actionable validation
URL filtering SHALL use a selected profile that exposes public readable paths and can define case-insensitive aliases, literal converters, and independent filter/sort restrictions. A profile SHALL be explicitly supplied or registered unless the application explicitly enables scalar convention discovery for the entity type. A converter SHALL run only for literals on the mapped operand, not for right-hand member references. A derived profile SHALL retain all unmodified rules. Unknown or prohibited paths, malformed input, unsupported operator/type combinations, and configured size-limit violations SHALL be rejected with a reason and the offending token or position when available; invalid terms SHALL NOT be silently removed.

#### Scenario: Alias converter survives a profile override
- **WHEN** a profile maps `statusCode` with a literal converter and a derived profile changes an unrelated sort key
- **THEN** filtering through `statusCode` still invokes that converter for scalar and list literals

#### Scenario: Invalid reference cannot widen results
- **WHEN** a URL filter includes a valid term OR an unknown or ignored term
- **THEN** QueryX rejects the request rather than executing the valid term alone

### Requirement: Custom predicates compose in place
QueryX SHALL invoke a configured predicate factory per occurrence with its bound operands and operator. It SHALL use the returned predicate in the current scope and at the corresponding Boolean position. If the factory does not support a supplied operand kind, QueryX SHALL report a validation error. Whole-query transformation callbacks SHALL NOT be evaluated implicitly by the filter grammar.

#### Scenario: Repeated mapped conditions retain their positions
- **WHEN** a custom `estimatedPoints` predicate occurs in `estimatedPoints < 5 | !(estimatedPoints < 10)`
- **THEN** both operands reach the factory and the returned predicates are combined by OR with negation applied only to the second result

#### Scenario: Nested custom predicate binds to the element
- **WHEN** a configured order-detail predicate is used inside `saleOrders(details(...))`
- **THEN** its returned expression runs for each detail in its own collection scope, not as a separate root filter