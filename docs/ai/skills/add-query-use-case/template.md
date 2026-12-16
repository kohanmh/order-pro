# Query slice layout

Replace the placeholders with the owning Module, concept, and use case. Follow `11-application-slice-files.mdc`; every listed type is in its own source file.

```text
src/Modules/<Module>/src/
  OrderPro.Modules.<Module>.Application/<Concept>/Queries/<UseCase>/
    <UseCase>Query.cs
    <UseCase>QueryHandler.cs
    <Response>.cs
  OrderPro.Modules.<Module>.Presentation/<Concept>/
    <UseCase>.cs                   # only for a requested HTTP entry
```

## Standard names and types

| File | Type |
|---|---|
| `<UseCase>Query.cs` | `public sealed record <UseCase>Query(...) : IQuery<TResponse>` |
| `<UseCase>QueryHandler.cs` | `internal sealed class <UseCase>QueryHandler : IQueryHandler<...>` |
| `<Response>.cs` | `public sealed record` shaped for this use case |
| `<UseCase>.cs` | `internal sealed class <UseCase> : IEndpoint` (HTTP only) |

Use PascalCase and clear verb-object names. Match file name, type name, folder, and namespace. Do not put multiple types/classes in one source file. Do not return Domain Entities.

## Data access

Write parameterized SQL in the Application Query handler using Dapper and `IDbConnectionFactory`. Query only the owning Module's schema. Do not inject EF/DbContext, a Domain repository, or `IUnitOfWork`; do not add a query repository. Use a response record as the Dapper projection when its shape matches; otherwise create a dedicated projection in its own file rather than nesting an extra type in the handler.

```csharp
internal sealed class GetWidgetQueryHandler(IDbConnectionFactory connections)
    : IQueryHandler<GetWidgetQuery, WidgetResponse>
{
    public async Task<Result<WidgetResponse>> Handle(
        GetWidgetQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection =
            await connections.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT w.Id, w.Name
            FROM [widgets].Widgets AS w
            WHERE w.Id = @Id;
            """;

        WidgetResponse? response = await connection.QuerySingleOrDefaultAsync<WidgetResponse>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));

        if (response is null)
        {
            return Result.Failure<WidgetResponse>(WidgetErrors.NotFound(request.Id));
        }

        return response;
    }
}
```

The snippet represents `<UseCase>QueryHandler.cs`; `GetWidgetQuery` and `WidgetResponse` belong in their own files. Match the actual Result and error APIs in the target Module. A missing row may use the established not-found error; malformed paging/filter/cursor input uses the established Application/use-case error, not a fabricated Domain invariant.

## Result pattern and HTTP metadata

The Query handler returns `Result<TResponse>`; it never returns HTTP types or serializes the Result wrapper. For HTTP, map success and failure exactly as defined by `06-api.mdc` (normally `Results.Ok(value)` and `ApiResults.Problem`). Describe the actual success body with `.Produces<TResponse>(StatusCodes.Status200OK, "application/json")`; describe ProblemDetails for possible failures. Do not use `.Produces<Result<TResponse>>()`.

## SQL conventions

- Use the exact schema/table and column names from the owning Module's mappings and existing SQL.
- Select only required columns; parameterize values; never concatenate user input into SQL.
- Use explicit deterministic ordering for paging. OFFSET/FETCH is suitable for page-based lists; cursor paging needs a stable sort key plus unique tie-breaker.
- Guard empty ID collections before using Dapper's `IN @Ids` expansion.
- Define search behavior for null/empty input and use only filters supported by the actual schema/domain semantics.
- For foreign data, use the owner Module's PublicApi in-process and compose in memory. HTTP is only for a real deployment boundary; never cross-join Module schemas.

## Query validation

The current validation pipeline handles Commands, not Queries. Normalize or reject invalid paging/filter inputs in the handler unless Query validation has been deliberately configured and registered. Return a stable `Result` error for invalid values; do not throw for expected input failures.

## HTTP entry (only when requested)

Create a separate Presentation file. Bind a request DTO, map it to the Query, pass `CancellationToken` to `ISender.Send`, and map the returned Result using `06-api.mdc`. Add authentication/permission only according to the actual operation and API rules. Do not place route, HTTP, or authorization types in Application.

## Other entry paths

For synchronous in-process callers, add a PublicApi contract and provider facade only when requested. The facade dispatches the same Query and returns its Result. Do not add a network call for co-hosted Modules.
