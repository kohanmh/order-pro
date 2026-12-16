# Paged list

Use this shape for a page-based collection or grid. It is not a typeahead; use [search.md](search.md) for autocomplete. The Query can be exposed through HTTP or PublicApi; add the entry only when requested.

## Application files

```text
Application/<Concept>/Queries/Get<X>s/Get<X>sQuery.cs
Application/<Concept>/Queries/Get<X>s/Get<X>sQueryHandler.cs
Application/<Concept>/Queries/Get<X>s/<X>ItemResponse.cs
```

Each line is a separate file and contains one type. Use a public Query record, internal handler, and public item-response record. Keep list response data smaller than detail data unless the caller has a documented need.

## Inputs and result

Define the page, page size, search term, sort, and filters from the caller contract. Set a documented default and maximum page size; do not copy Customers' values without checking the target use case. Normalize or reject out-of-range values in the handler and return `Result<PaginatedResult<XItemResponse>>` using the project's pagination type.

## SQL and consistency

- Parameterize every value and select only the required fields from the owning Module's schema.
- Use explicit deterministic ordering with a unique tie-breaker before `OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY`.
- Make the count and page queries use identical filters. If callers require a consistent total and page under concurrent writes, use the Module's established transaction/isolation approach; document that consistency choice.
- Apply soft-delete, active, ownership, and visibility predicates only when the target schema and business contract define them. Do not copy generic predicates from another table.
- Join related tables only within the owning Module's schema. For other Modules, call PublicApi and compose data in memory; use HTTP only across a real network boundary.
- Guard empty ID collections before using Dapper `IN @Ids` expansion.

## HTTP entry (only when requested)

Put the endpoint in its own Presentation file. Bind request parameters, construct the Query, pass cancellation to `ISender.Send`, and map success/failure per `06-api.mdc`. The success metadata is the actual paginated response type, not `Result<T>`. Add auth, permission, and caller-scope checks according to the actual route contract.
