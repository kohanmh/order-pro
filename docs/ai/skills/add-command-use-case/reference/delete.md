# Delete or archive a resource

Use this reference for a state-changing delete/archive operation. Hard delete, soft delete, and archive are Domain policies; determine the intended behavior before implementation. Follow `11-application-slice-files.mdc`; each type is in its own file.

## Application files

```text
Application/<Concept>/Commands/Delete<X>/Delete<X>Command.cs
Application/<Concept>/Commands/Delete<X>/Delete<X>CommandHandler.cs
Application/<Concept>/Commands/Delete<X>/Delete<X>CommandValidator.cs  # only when needed
```

Use a public sealed `Delete<X>Command` record implementing the shared Command contract. Use a clearer operation name such as `Archive<X>Command` when that matches the business action.

## Handler and persistence

1. Load the Aggregate through its Domain repository, passing `CancellationToken`.
2. Return the established not-found Result when absent.
3. Invoke the Aggregate's delete/archive operation; do not call `DbSet.Remove` or mutate state directly from Application.
4. Return any invariant failure Result without saving.
5. Save through `IUnitOfWork` and return `Result.Success()` (or the established success Result).

The repository uses EF Core in Infrastructure. Do not inject DbContext or Dapper into the handler. Handle concurrency only when required by the operation contract and the Module's configured EF behavior.

## Entry adapter (only when requested)

Add a separate HTTP endpoint, PublicApi facade, or event consumer only for the requested entry path. HTTP response mapping follows `06-api.mdc`. PublicApi returns the use case's Result. Incoming event handling follows `08-integration-events.mdc`.

Do not add an idempotency key solely because the operation is a delete. Decide based on the retry contract and duplicate side effects, then use the shared idempotency design.
