# Create a resource

Use this reference for a create operation. The Application use case and any entry adapter are separate. Follow `11-application-slice-files.mdc`; each item below is a separate source file.

## Application files

```text
Application/<Concept>/Commands/Create<X>/Create<X>Command.cs
Application/<Concept>/Commands/Create<X>/Create<X>CommandHandler.cs
Application/<Concept>/Commands/Create<X>/Create<X>CommandValidator.cs  # only when needed
```

Name the public record `Create<X>Command` and implement the shared `ICommand<TResponse>` contract. Return `Result<TResponse>` through the established handler contract. Use a response record in its own file if the result needs more than a primitive ID.

## Handler and persistence

1. Validate input shape in the validator; keep stateful invariants in the Aggregate.
2. Load or validate related state through the owning Module's repository. For another co-hosted Module, use its PublicApi; use HTTP only across a real network boundary.
3. Create the Aggregate through its factory/domain method and return its failure `Result` unchanged.
4. If uniqueness needs a friendly pre-check, perform it through the repository, but rely on a database unique constraint for race safety and map that known constraint violation to a stable conflict Result.
5. Add through the repository and save through `IUnitOfWork`, passing `CancellationToken`.

The repository is backed by EF Core in Infrastructure. Do not inject EF/DbContext, Dapper, or SQL into the handler. Add idempotency, actor context, or other cross-cutting behavior only when the operation contract requires it and the matching rule defines the design.

## Entry adapter (only when requested)

- **HTTP:** Add `Presentation/<Concept>/Create<X>.cs` as a separate `IEndpoint` file. Bind a request DTO, map it to the Command, pass cancellation to `ISender.Send`, and map `Result<T>` following `06-api.mdc`. Do not bind Domain types. Document the actual status, Location, and JSON response in OpenAPI and contract tests.
- **PublicApi:** Add a contract in the provider's PublicApi project and a separate facade implementation under `Application/PublicApi/`; the facade dispatches this use case and returns its `Result`.
- **Integration Event:** Add the consumer outside Application and map the event to this Command. Follow `08-integration-events.mdc` for Inbox/idempotency and failure behavior.

## Validator

Validate required values, format, and maximum input lengths. Align length limits with the persisted contract where appropriate, but do not move uniqueness or state-dependent invariants into FluentValidation.
