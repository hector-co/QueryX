## MODIFIED Requirements

### Requirement: Explicit mapping and actionable validation
URL filtering SHALL use a selected profile that exposes public readable paths and can define case-insensitive aliases, literal converters, and independent filter/sort restrictions. A profile SHALL be explicitly supplied or registered unless the application explicitly enables scalar convention discovery for the entity type. A converter SHALL run only for literals on the mapped operand, not for right-hand member references. A derived profile SHALL retain all unmodified rules. Unknown or prohibited paths, malformed input, unsupported operator/type combinations, and configured size-limit violations SHALL be rejected with a reason and the offending token or position when available; invalid terms SHALL NOT be silently removed.

#### Scenario: Alias converter survives a profile override
- **WHEN** a profile maps `statusCode` with a literal converter and a derived profile changes an unrelated sort key
- **THEN** filtering through `statusCode` still invokes that converter for scalar and list literals

#### Scenario: Invalid reference cannot widen results
- **WHEN** a URL filter includes a valid term OR an unknown or ignored term
- **THEN** QueryX rejects the request rather than executing the valid term alone