# Command slice layout

Replace the placeholders with the owning Module, concept, and use case. Follow `11-application-slice-files.mdc`; each type shown below is a separate source file.

```text
src/Modules/<Module>/src/
  OrderPro.Modules.<Module>.Application/<Concept>/Commands/<UseCase>/
    <UseCase>Command.cs
    <UseCase>CommandHandler.cs
    <UseCase>CommandValidator.cs       # only when input-shape validation is needed
  OrderPro.Modules.<Module>.Presentation/<Concept>/
    <UseCase>.cs                      # only for a requested HTTP entry
```

## Standard names and types

| File | Type |
|---|---|
| `<UseCase>Command.cs` | `public sealed record <UseCase>Command(...) : ICommand<TResponse>` or `ICommand` |
| `<UseCase>CommandHandler.cs` | `internal sealed class <UseCase>CommandHandler : ICommandHandler<...>` |
| `<UseCase>CommandValidator.cs` | `internal sealed class <UseCase>CommandValidator : AbstractValidator<...>` |
| `<UseCase>.cs` | `internal sealed class <UseCase> : IEndpoint` (HTTP only) |

Use PascalCase and a specific verb-object name. Match namespace to folder. Keep one type per `.cs` file; omit an unnecessary or empty validator.

## Handler shape

The handler uses the Domain repository port and UnitOfWork; Infrastructure implements persistence with EF Core. Do not inject EF/DbContext into Application or place EF implementation code in this slice.

```csharp
internal sealed class DeleteWidgetCommandHandler(
    IWidgetCommandRepository repository,
    IWidgetsUnitOfWork unitOfWork) : ICommandHandler<DeleteWidgetCommand>
{
    public async Task<Result> Handle(
        DeleteWidgetCommand request,
        CancellationToken cancellationToken)
    {
        Widget? widget = await repository.GetByIdAsync(request.Id, cancellationToken);
        if (widget is null)
        {
            return Result.Failure(WidgetErrors.NotFound(request.Id));
        }

        widget.Delete();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
```

This is a shape example; use the actual repository, Aggregate operation, and UnitOfWork signature in the target Module. If the Aggregate operation returns a `Result`, propagate its failure before saving. Never assign Aggregate state directly from the handler. Keep expected failures as `Result` values and pass cancellation through every async call.

## Validator

Validate input shape (required IDs, formats, and lengths). Keep state-dependent invariants in Domain. Do not duplicate the same rule across endpoint, validator, and Aggregate.

## HTTP entry (only when requested)

Create a separate Presentation file. Bind an HTTP request type, map it to the Command, pass `CancellationToken` to `ISender.Send`, and map the returned `Result` with the conventions in `06-api.mdc`. Do not bind Domain types. Match the actual resource route, authentication/permission needs, and API response contract; document any deliberate status/body choice in OpenAPI and contract tests. Never register the route directly in `Program.cs`.

## Other entry paths

For synchronous in-process callers, expose a PublicApi contract and facade only when requested. For an incoming Integration Event, add the consumer outside Application and have it dispatch this Command. Neither path adds HTTP endpoints or transport concerns to the Command.

## Persistence safeguards

- Use a unique database constraint for uniqueness; a repository pre-check alone is race-prone. Translate only the known constraint violation to a stable conflict Result.
- Add optimistic concurrency when required by the use-case contract, using the existing EF and UnitOfWork pattern.
- Add idempotency only for an explicit retry/duplicate-side-effect requirement; reuse the request key and follow the repository's idempotency rules.
- Do not add a Dapper connection or SQL to a Command handler.
