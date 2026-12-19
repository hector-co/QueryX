# QueryX Configured Profiles

## Purpose

Define profile selection for direct filtering and paging extensions, including startup defaults, explicit overrides, and opt-in scalar conventions.

## Requirements

### Requirement: Direct query extensions and startup defaults
QueryX SHALL expose filter-only `ApplyQuery` with an optional profile and an ordering/paging call that does not require a profile argument. The extensions SHALL resolve an explicitly supplied profile first, the registered default for the exact entity type second, then an opt-in convention profile. Explicit profiles SHALL replace, not merge with, defaults. QueryX SHALL allow one shared default per entity type to be configured during startup, reject duplicate registrations, and prevent implicit profile selection from changing after first use for that type. No executor object SHALL be required or exposed as part of this capability. Existing explicit-profile `ApplyFilters` and `ApplyOrderingAndPaging` calls SHALL remain supported.

#### Scenario: Default is shared and explicit override is isolated
- **WHEN** startup registers a default for an entity and one caller supplies a more restrictive explicit profile for the same entity while another omits the profile
- **THEN** the explicit call uses only the restricted profile, and the other call still uses the registered default

#### Scenario: Startups cannot silently replace a default
- **WHEN** startup registers a second default for the same entity type, or a caller attempts to change that type's implicit configuration after its first implicit lookup
- **THEN** QueryX rejects that configuration attempt without changing existing resolution

### Requirement: Opt-in scalar convention fallback
Convention discovery SHALL be disabled by default and enabled explicitly per entity type. If enabled and neither an explicit nor a registered profile is available, QueryX SHALL reuse one generated profile for the entity type. The generated profile SHALL expose only supported public readable instance scalar properties under their property names. It SHALL NOT include indexers, static properties, or automatically traverse navigation or collection properties. Convention discovery SHALL NOT infer a unique ordering from property names.

#### Scenario: Convention lookup without a registered default
- **WHEN** convention mode is enabled for an entity with a public scalar property and a navigation property, and a caller omits the profile
- **THEN** the scalar alias is available in filtering and sorting, but the navigation path is rejected; paging without an established unique order is still rejected

### Requirement: Preserve scoped, two-phase query execution
`ApplyQuery` SHALL compose mapped and trusted predicates with AND on the caller's scoped query and SHALL NOT sort, page, or materialize it. A blank URL filter SHALL NOT require or resolve a profile. A nonblank URL filter or a sort or paging request that needs a profile SHALL be rejected with a clear error if no applicable profile exists. Ordering and paging SHALL preserve typed sort keys and deterministic ordering validation.

#### Scenario: Filtered count stays separate from a stable page
- **WHEN** a caller filters its scoped source with a mapped term and a trusted predicate, then pages the resulting query using the same profile
- **THEN** the filtered query remains available for an unpaged count and the page respects the selected profile's sort keys and tie-breaker

#### Scenario: Blank URL filter with trusted predicate
- **WHEN** a caller passes a blank URL filter and a trusted predicate on a scoped query
- **THEN** only the trusted predicate further filters the source, without resolving a profile or requiring an alias for the referenced members

#### Scenario: No implicit profile for a nonblank filter
- **WHEN** a caller supplies a nonblank filter without a profile, and the entity has no registered default or enabled convention mode
- **THEN** QueryX rejects the filter rather than ignoring it or exposing public properties automatically