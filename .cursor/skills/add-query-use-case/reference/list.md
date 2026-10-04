# List (paged)

Canonical: `src/Modules/Customers/src/OrderPro.Modules.Customers.{Application,Presentation}/Customers/…GetCustomers*`

Application: `Queries/GetCustomers/GetCustomersQuery.cs`, `GetCustomersQueryHandler.cs`, `CustomerItemResponse.cs`  
Presentation: `GetCustomers.cs` + `GetCustomersRequest`

This is the **admin/grid** list, not typeahead. For combobox/`q`/cursor see [search.md](search.md).

## Files to add

```text
Application/<Concept>/Queries/Get<Xs>/
  Get<Xs>Query.cs
  Get<Xs>QueryHandler.cs
  <X>ItemResponse.cs
Presentation/<Concept>/Get<Xs>.cs
```

## Endpoint

- Verb: `MapGet` on the collection (`customers`)
- Query: `page`, `pageSize`, optional `searchTerm` (and existing filters like `customerId`)
- Bind with `[AsParameters]` request type when the sibling does
- Default `pageSize` like the sibling (Customers: 10)
- Return `PaginatedResult<T>`

```csharp
app.MapGet("customers", async (
    [AsParameters] GetXsRequest request,
    ISender sender,
    CancellationToken cancellationToken) =>
{
    var query = new GetXsQuery(
        Page: request.Page,
        PageSize: request.PageSize ?? 10,
        SearchTerm: request.SearchTerm ?? "");
    Result<PaginatedResult<XItemResponse>> result = await sender.Send(query, cancellationToken);
    return result.Match(Results.Ok, ApiResults.Problem);
})
```

## Query

```csharp
public sealed record GetXsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<XItemResponse>>;
```

## Handler

Clamp in the handler (Customers):

- `page < 1` → 1
- `pageSize` 1–100 (default 10 if `< 1`)
- trim `searchTerm`, cap length (Customers: 100)

SQL:

- `COUNT(*)` + page `SELECT` with the same `WHERE`
- `OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY`
- parameterized `LIKE` on `@Search`
- extra same-schema lookups (`IN @Ids`) composed in memory after the page
- `IsDeleted = 0` only if that table has it

Return `new PaginatedResult<T>(items, page, pageSize, totalCount)`.

List item records are **flatter/smaller** than detail. Do not force nested HTTP lookups on every list row unless the user asked and a sibling list already does.
