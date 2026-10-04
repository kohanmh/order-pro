# Get by id

Canonical: `src/Modules/Customers/src/OrderPro.Modules.Customers.{Application,Presentation}/Customers/…GetCustomer*`

Application: `Queries/GetCustomer/GetCustomerQuery.cs`, `GetCustomerQueryHandler.cs`, `CustomerResponse.cs`  
Presentation: `GetCustomer.cs`

## Files to add

```text
Application/<Concept>/Queries/Get<X>/
  Get<X>Query.cs
  Get<X>QueryHandler.cs
  <X>Response.cs
Presentation/<Concept>/Get<X>.cs
```

## Endpoint

- Verb: `MapGet`
- Path: `{resource}/{id:guid}`
- Success: `Results.Ok`

```csharp
app.MapGet("customers/{id:guid}", async (
    Guid id,
    ISender sender,
    CancellationToken cancellationToken) =>
{
    Result<XResponse> result = await sender.Send(new GetXQuery(id), cancellationToken);
    return result.Match(Results.Ok, ApiResults.Problem);
})
```

Customers wraps GetCustomer with `ICacheService` (`customer:{id}`). **Do not copy cache** unless the target Module already caches that resource.

## Query and response

```csharp
public sealed record GetXQuery(Guid Id) : IQuery<XResponse>;
```

Response is a **detail** record (full fields the admin/detail screen needs). List DTOs stay on the list slice. Nested `{ id, name }` for related same-Module rows via JOIN in this schema; other Modules via HTTP.

Include `RowVersion` as Base64 `string` when the client will PUT with concurrency (Customers does).

## Handler

- Dapper `QuerySingleOrDefault` (or `QueryMultiple` when extra counts live in the same schema)
- Missing row → `*Errors.NotFound`
- SQL only `[schema].…` of this Module
- Computed values (e.g. remaining credit) in the handler mapping, not by selecting ignored Domain properties
