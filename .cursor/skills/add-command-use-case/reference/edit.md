# Edit (update)

Canonical: `src/Modules/Customers/src/OrderPro.Modules.Customers.{Application,Presentation}/Customers/…UpdateCustomer*`

## Files to add

```text
Application/<Concept>/Commands/Update<X>/
  Update<X>Command.cs
  Update<X>CommandHandler.cs
  Update<X>CommandValidator.cs
Presentation/<Concept>/Update<X>.cs
```

## Endpoint

- Verb: `MapPut` (use `MapPatch` only if that Module already patches that resource)
- Path: `{resource}/{id:guid}` — id from route, not body
- Nested `Request` for the body
- Success: `Results.NoContent()` (`ICommand` with no payload)

```csharp
app.MapPut("customers/{id:guid}", async (
    Guid id,
    Request request,
    ISender sender,
    CancellationToken cancellationToken) =>
{
    Result result = await sender.Send(new UpdateXCommand(Id: id, /* request */), cancellationToken);
    return result.Match(() => Results.NoContent(), ApiResults.Problem);
})
```

## Command

`public sealed record UpdateXCommand(Guid Id, ...) : ICommand;`

Customers extras (copy only if siblings in the **target** Module have them):

- `RowVersion` as Base64 `string` on the request; handler `Convert.FromBase64String` → `InvalidRowVersion` on `FormatException`
- `repository.SetOriginalRowVersion(entity, rowVersion)` before save
- `IdempotencyKey` + receipt insert after a successful domain mutation
- `GetForUpdateAsync` when the Aggregate has collections that must load for replace-diff

## Handler flow

1. Optional idempotency replay → `Result.Success()` without a second write
2. Load Aggregate; missing → `*Errors.NotFound`
3. Call Entity methods (`UpdateProfile`, `SetCode`, …)
4. Persist with `SaveAsync` when concurrency/unique conflicts are modeled

If the update replaces child collections (`RemoveAll` on required FKs), the Module EF config must delete orphans (`ClientCascade` or explicit `Remove`). Do not leave required FKs as `Restrict` if the collection is cleared on edit.

## Validator

`Id` and required fields `NotEmpty`. `RowVersion` / `IdempotencyKey` required **only** when the command carries them (Customers admin updates do).
