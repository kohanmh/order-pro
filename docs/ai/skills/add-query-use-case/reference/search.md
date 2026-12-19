# Search and typeahead

Use this shape for autocomplete/typeahead, not an admin grid with page/pageSize. Do not introduce cursor pagination unless the caller contract needs it and the target Module has a compatible cursor design.

## Application files

```text
Application/<Concept>/Queries/Search<X>s/Search<X>sQuery.cs
Application/<Concept>/Queries/Search<X>s/Search<X>sQueryHandler.cs
Application/<Concept>/Queries/Search<X>s/Search<X>sResponse.cs
```

Each file contains one type. The Query record, internal handler, and response are separate files. The response may be an envelope with items and cursor metadata when that is part of the contract; otherwise return the smallest useful result shape.

## Define behavior first

- Specify what null, whitespace, and empty search text mean (for example, return no items or a documented default set).
- Define the maximum result limit, accepted filters, ordering, and whether caller identity scopes results.
- Derive user/owner scope from trusted authenticated context, not a caller-controlled owner ID. Apply active/deleted/visibility filters only when supported by the owning schema and domain contract.
- Use a stable sort for paging. Cursor pagination needs a unique tie-breaker and cursor fields that match the sort/filter contract. Validate malformed or incompatible cursors and return a stable Application/use-case `Result` error; do not invent a Domain invariant error for syntactic cursor input.

## Query handler

Implement the read port with the module's Dapper executor, select only needed columns, and parameterize filters. Pass cancellation through the port. Use `ReadSearchTerm` only when the target column uses the shared collapsed representation, and preserve the original value for exact matches. Query only the owning Module schema. Use the owning Module's PublicApi for foreign data in-process; use HTTP only over a real network boundary.

## HTTP entry (only when requested)

Create a separate Presentation endpoint file. Map request query parameters to the Query, pass cancellation through `ISender.Send`, and map the returned Result using `06-api.mdc`. Describe the actual response envelope in OpenAPI; do not declare `Result<T>` as the JSON response. Apply authentication, permissions, and row-level scope according to the real contract.
