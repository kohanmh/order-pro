# Search (typeahead)

Canonical: `src/Modules/Customers/src/OrderPro.Modules.Customers.{Application,Presentation}/Customers/…SearchCustomers*`

Application: `Queries/SearchCustomers/` (`SearchCustomersQuery`, handler, `SearchCustomerResponse`, cursor helper)  
Presentation: `SearchCustomers.cs` — path `customers/search`

This is **autocomplete**, not the admin grid. Grid + `page`/`pageSize`/`searchTerm` is [list.md](list.md).

## Files to add

```text
Application/<Concept>/Queries/Search<Xs>/
  Search<Xs>Query.cs
  Search<Xs>QueryHandler.cs
  Search<X>Response.cs          # items + cursor envelope
Presentation/<Concept>/Search<Xs>.cs
```

Copy the Module's existing `*search*` slice if one exists (Stores, vendor-products). Only invent cursor encoding if that Module already uses it.

## Endpoint

- Verb: `MapGet`
- Path: `{resource}/search` (Customers: `customers/search`)
- Query: `q`, optional `limit`, `cursor`, flags the sibling already has (`all`)
- Slim JSON: `{ id, name }` (Customers: `SearchCustomerResponse`)
- Envelope: `Items`, `NextCursor`, `HasNextPage`

Customers passes `UserId` from JWT into the query for scoping. Copy **only** if the target search is similarly scoped. Many admin searches are unscoped.

```csharp
app.MapGet("customers/search", async (
    [AsParameters] Request request,
    ISender sender,
    CancellationToken cancellationToken) =>
{
    Result<SearchXsResponse> result = await sender.Send(
        new SearchXsQuery(request.Q ?? "", request.Limit ?? 20, request.Cursor),
        cancellationToken);
    return result.Match(Results.Ok, ApiResults.Problem);
})
```

## Query

```csharp
public sealed record SearchXsQuery(string? Search, int Limit, string? Cursor)
    : IQuery<SearchXsResponse>;
```

## Handler

- Default limit 20, max 100
- `search` null when whitespace
- `WHERE` active rows + `LIKE` on name (and code if the sibling search does)
- Invalid cursor → Domain `*Errors.InvalidCursor` if the Module has it
- Fetch `limit + 1` to detect `hasNextPage`, then drop the extra row
- Parameterized SQL, own schema only

Do not return the full admin list DTO from search.
