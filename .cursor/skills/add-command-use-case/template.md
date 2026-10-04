# Command slice layout

Replace `Customers` / `Customer` / `customers` with the owning Module, Aggregate, and route prefix.

```text
src/Modules/<Module>/src/
  OrderPro.Modules.<Module>.Application/<Concept>/Commands/<Name>/
    <Name>Command.cs
    <Name>CommandHandler.cs
    <Name>CommandValidator.cs
  OrderPro.Modules.<Module>.Presentation/<Concept>/
    <Name>.cs
```

## Naming

| Kind | Shape |
|---|---|
| Command | `public sealed record …Command : ICommand` or `ICommand<T>` |
| Handler | `internal sealed class …CommandHandler` |
| Validator | `internal sealed class …CommandValidator` |
| Endpoint | `internal sealed class … : IEndpoint` |

Namespaces follow folders. File-scoped. One HTTP verb per Presentation file.

## HTTP chrome (every command endpoint)

- Path has no leading `/` and no `v1` (host maps `/v{version}`).
- `.RequireAuthorization()`, `.HasApiVersion(ApiVersions.V1)`, `.WithTags(Tags.*)`.
- Admin: `{module}/admin/{resource}` when that Module already uses admin routes.
- Mobile: `mobile/{module}/...` only if that Module already has mobile APIs.
- `CancellationToken` on the handler lambda.

## Result mapping

| Outcome | HTTP |
|---|---|
| `Result` success | `Results.NoContent()` |
| `Result<Guid>` create | `Results.Created($"/{resource}/{id}", new { id })` |
| Failure | `ApiResults.Problem` |

## Handler skeleton

```csharp
internal sealed class DeleteXCommandHandler(
    IXRepository repository,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteXCommand>
{
    public async Task<Result> Handle(DeleteXCommand request, CancellationToken cancellationToken)
    {
        X? entity = await repository.GetAsync(request.Id, cancellationToken);
        if (entity is null)
        {
            return Result.Failure(XErrors.NotFound(request.Id));
        }

        entity.Delete();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
```

Use `SaveAsync(concurrencyError, conflictError, …)` when the Module already maps `DbUpdateConcurrencyException`.

Never inject `IDbConnectionFactory` or run Dapper in a command handler. Never inject `DbContext`. The repository port is in Domain; the EF implementation is in Infrastructure.

## Validator

Input shape only (`NotEmpty`, `MaximumLength`). Domain invariants stay on the Entity + `*Errors`.
