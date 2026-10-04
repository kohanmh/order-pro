# Query slice layout

Replace `Customers` / `Customer` / `customers` with the owning Module, Aggregate, and schema.

```text
src/Modules/<Module>/src/
  OrderPro.Modules.<Module>.Application/<Concept>/Queries/<Name>/
    <Name>Query.cs
    <Name>QueryHandler.cs
    <Something>Response.cs
  OrderPro.Modules.<Module>.Presentation/<Concept>/
    <Name>.cs
```

## Naming

| Kind | Shape |
|---|---|
| Query | `public sealed record …Query : IQuery<TResponse>` |
| Handler | `internal sealed class …QueryHandler` |
| Response | `public sealed record` in the same slice |
| Endpoint | `internal sealed class … : IEndpoint` |

Query FluentValidation is uncommon (pipeline does not run for `IQuery`). Guard in the handler unless the Module already has a query validator.

SQL is written **inside the Application query handler** (Customers `GetCustomerQueryHandler` / `GetCustomersQueryHandler`). Do not add an `I*QueryRepository`. Do not inject `I*Repository` or `IUnitOfWork` on a query.

## HTTP chrome

- Path has no leading `/` and no `v1`.
- `.RequireAuthorization()`, `.HasApiVersion(ApiVersions.V1)`, `.WithTags(Tags.*)`.
- Many list/search endpoints also `.Produces<Result<T>>(…)` — match the sibling.
- Admin / mobile prefixes: same rules as command slices.

## Result mapping

Success → `Results.Ok(value)`. Failure → `ApiResults.Problem`.

## SQL

- Fully qualified `[schema].Table`
- Named parameters (`@Id`, `@Search`, `@Offset`)
- `OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY` for page lists
- `IN @Ids` for by-ids (Dapper expands enumerables)

## Handler skeleton

```csharp
internal sealed class GetXQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetXQuery, XResponse>
{
    public async Task<Result<XResponse>> Handle(GetXQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT x.Id, x.Name
            FROM [schema].Xs AS x
            WHERE x.Id = @Id;
            """;

        XRow? row = await connection.QuerySingleOrDefaultAsync<XRow>(sql, new { request.Id });
        if (row is null)
        {
            return Result.Failure<XResponse>(XErrors.NotFound(request.Id));
        }

        return new XResponse(row.Id, row.Name);
    }

    private sealed record XRow(Guid Id, string Name);
}
```
