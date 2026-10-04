# Add (create)

Canonical: `src/Modules/Customers/src/OrderPro.Modules.Customers.{Application,Presentation}/Customers/…CreateCustomer*`

## Files to add

```text
Application/<Concept>/Commands/Create<X>/
  Create<X>Command.cs
  Create<X>CommandHandler.cs
  Create<X>CommandValidator.cs
Presentation/<Concept>/Create<X>.cs
```

## Endpoint

- Verb: `MapPost`
- Path: collection, no id — Customers uses `customers`
- Nested `Request` type on the endpoint for the JSON body
- Map body → Command; do not bind Domain types
- Success: `Results.Created($"/{resource}/{id}", new { id })` with `ICommand<Guid>`

Customers also reads `ClaimsPrincipal` and `CurrentUser.TryGetId` for `ActorUserId`. Copy that **only** if the target Aggregate grants membership / records an actor the same way. Otherwise omit.

```csharp
app.MapPost("customers", async (
    Request request,
    ISender sender,
    CancellationToken cancellationToken) =>
{
    Result<Guid> result = await sender.Send(new CreateXCommand(/* from request */), cancellationToken);
    return result.Match(id => Results.Created($"/customers/{id}", new { id }), ApiResults.Problem);
})
```

## Command

`public sealed record CreateXCommand(...) : ICommand<Guid>;`

Customers extras (copy only if the Module already has them):

- `IdempotencyKey` on the command + `ICustomerMutationReceiptRepository` / `IdempotencyGuard`
- `ActorUserId` from JWT
- Related collections set through Aggregate methods (`ReplaceCategoryMemberships`), not by inserting children from the handler

## Handler flow

1. Optional idempotency evaluate → replay id or conflict
2. Validate related ids in **this** Module (`AreAllActiveAsync`) — never HTTP into another Module unless the use case already has a port
3. `Entity.Create(...)` → `Result<T>`; return `Result.Failure` on invariant errors
4. Uniqueness check via repository (`IsCodeTakenAsync`)
5. `repository.Insert(entity)`
6. `unitOfWork.SaveAsync` / `SaveChangesAsync`

Do not set properties from the handler. Do not call `DateTime.UtcNow` if the Module injects `IDateTimeProvider`.

## Validator

Required name/key fields, max lengths matching EF `HasMaxLength`. `CreditLimit >= 0` is shape; uniqueness is Domain/repository.
