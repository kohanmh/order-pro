# Update a resource

Use this reference for an update operation. Follow `11-application-slice-files.mdc`; each type is in its own file.

## Application files

```text
Application/<Concept>/Commands/Update<X>/Update<X>Command.cs
Application/<Concept>/Commands/Update<X>/Update<X>CommandHandler.cs
Application/<Concept>/Commands/Update<X>/Update<X>CommandValidator.cs  # only when needed
```

The command carries the resource ID and intended changes. Use a public sealed record named `Update<X>Command` and the shared `ICommand` / `ICommand<TResponse>` contract.

## Handler and persistence

1. Load the Aggregate through its Domain repository with the provided `CancellationToken`; return the established not-found Result if absent.
2. Invoke Aggregate methods for the requested state change. Do not set Aggregate properties directly in the handler.
3. Return a domain failure Result without saving when an invariant fails.
4. Save through the owning Module's `IUnitOfWork`; persistence is implemented with EF Core in Infrastructure.

Do not inject `DbContext`, EF types, `IDbConnectionFactory`, or Dapper into a Command handler.

## Concurrency and collection replacement

Add optimistic concurrency only when the public operation must prevent lost updates. Agree on the request/response token contract, validate token format at the input boundary, configure EF's concurrency token, and map only the known concurrency exception to a stable conflict Result through the established UnitOfWork pattern. Do not add a RowVersion merely because Customers or another Module has one.

When replacing related collections, inspect Aggregate invariants and EF relationship configuration. Choose explicit child removal or cascade behavior based on ownership and required-FK semantics; never prescribe `ClientCascade` or clear collections without verifying effects and tests.

Idempotency is a separate decision: add it only for an explicit retry/duplicate-side-effect requirement and follow the shared idempotency rules.

## Entry adapter (only when requested)

Add HTTP, PublicApi, or Integration Event entry pieces only when requested, in their own files and layers. HTTP maps the returned Result using `06-api.mdc`; a PublicApi facade returns Result in-process; an event consumer is outside Application and follows `08-integration-events.mdc`.

## Validator

Validate required IDs and input shape. Require a concurrency token or idempotency key only when that contract includes it. Do not duplicate Aggregate invariants in the validator.
