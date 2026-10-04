# Delete

Canonical: `src/Modules/Customers/src/OrderPro.Modules.Customers.{Application,Presentation}/Customers/…DeleteCustomer*`

## Files to add

```text
Application/<Concept>/Commands/Delete<X>/
  Delete<X>Command.cs
  Delete<X>CommandHandler.cs
  Delete<X>CommandValidator.cs
Presentation/<Concept>/Delete<X>.cs
```

## Endpoint

- Verb: `MapDelete`
- Path: `{resource}/{id:guid}`
- No body
- Success: `Results.NoContent()`

```csharp
app.MapDelete("customers/{id:guid}", async (
    Guid id,
    ISender sender,
    CancellationToken cancellationToken) =>
{
    Result result = await sender.Send(new DeleteXCommand(id), cancellationToken);
    return result.Match(() => Results.NoContent(), ApiResults.Problem);
})
```

## Command

```csharp
public sealed record DeleteXCommand(Guid Id) : ICommand;
```

```csharp
internal sealed class DeleteXCommandValidator : AbstractValidator<DeleteXCommand>
{
    public DeleteXCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
```

## Handler flow

1. `GetAsync(id)`
2. Null → `*Errors.NotFound`
3. Entity method (`Delete()`, soft-delete, archive) — match the Aggregate, do not `DbSet.Remove` from the handler
4. `SaveChangesAsync`

Hard vs soft delete is Domain policy. Customers uses an Entity `Delete()`; follow the target Aggregate.

Do not add idempotency keys to delete unless that Module already does for deletes.
