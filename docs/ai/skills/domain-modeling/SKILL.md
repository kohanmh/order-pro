---
name: domain-modeling
description: >-
  Models a Module's Domain: Aggregate Roots, child Entities, Value Objects, invariants,
  Domain Services, domain events, enums, or repository ports. Use when changing business
  state, rules, or the Domain model; use the relevant Command/Query Skill for use cases.
---

# Domain modeling

Read [Domain rules](../../rules/03-domain.mdc) and [Module boundaries](../../rules/02-modules.mdc) first. Read [Application rules](../../rules/04-application.mdc) when the change involves orchestration, time acquisition, PublicApi, or event handling; read [Integration Event rules](../../rules/08-integration-events.mdc) when another Module reacts to a Domain Event. Inspect the owning Module's nearest model and relevant tests. Rules define intended design; existing code is an example, not automatic permission to repeat a defect.

## Choose the right Domain concept

| Concept | Use it when | Keep it responsible for |
|---|---|---|
| Aggregate Root | A cluster of state must change under one consistency boundary and be loaded/persisted as a unit. | Enforcing invariants and coordinating changes to its child Entities. |
| Child Entity | A child has identity or lifecycle within one Aggregate and is not independently consistent. | Its own local behavior, changed through the Root. |
| Value Object | Values are defined by their attributes and need validation, normalization, or value equality. | Protecting a concrete value-level rule; avoid wrappers with no domain benefit. |
| Enum | A small, closed set of states/options with no independent data or behavior. | A concept-local set of alternatives. Use a richer type if each alternative has data or behavior. |
| Domain Service | A stateless business rule spans multiple Aggregates in the same Module and belongs to no single Aggregate. | Domain decisions only; keep use-case orchestration and external lookups in Application. |
| Repository port | A use case needs to load or persist an Aggregate. | A Domain-language persistence contract; implementation belongs in Infrastructure. |
| Domain Event | A successful Domain behavior creates a fact that the owning Module needs to handle. | An immutable, transport-independent fact with only required stable values. |

Do not make every table an Aggregate or every primitive a Value Object. Keep a single invariant with its owner; do not introduce a Domain Service just to move code out of an Aggregate.

## Use project base classes and conventions

Follow the [mandatory Entity inheritance rule](../../rules/03-domain.mdc#entities-and-aggregate-roots). Determine the Entity's consistency boundary before selecting the base class. A child Entity is not a Root merely because it has a database table.

Guid identity, private constructors, sealed classes, private setters, file-scoped namespaces, and private collection backing fields are current project conventions verified by Architecture Tests. Follow them for this repository, but do not describe them as universal DDD requirements. Keep each type in its own appropriately named file and organize files by business concept and Aggregate; see `03-domain.mdc`.

## Put behavior on its owner

Factories establish valid initial state. Return `Result<T>` when creation can fail; return `Result` / `Result<T>` for expected transition failures. Keep state changes behind methods and keep invariant decisions in the owning Entity or Aggregate Root. Application may load Aggregates, coordinate repositories, obtain external values, and pass validated values into Domain; Domain must not fetch data or repeat Application orchestration.

```csharp
public static Result<CreditAccount> Open(Guid customerId, decimal limit, DateTime openedAtUtc)
{
    if (limit < 0)
    {
        return Result.Failure<CreditAccount>(CreditAccountErrors.NegativeLimit);
    }

    if (openedAtUtc.Kind != DateTimeKind.Utc)
    {
        return Result.Failure<CreditAccount>(CreditAccountErrors.UtcTimeRequired);
    }

    var account = new CreditAccount(customerId, limit, openedAtUtc);
    account.Raise(new AccountOpenedDomainEvent(Guid.NewGuid(), openedAtUtc, account.Id));
    return account;
}

public Result Debit(decimal amount)
{
    if (amount <= 0 || amount > AvailableCredit)
    {
        return Result.Failure(CreditAccountErrors.InvalidDebit);
    }

    _debits.Add(amount);
    return Result.Success();
}
```

This example omits project-specific constructors and mapping. Use a monetary Value Object when currency, scale, or arithmetic rules are part of the domain; a bare `decimal` is only suitable when those concerns are absent from the contract.

## Handle time explicitly

Domain `DateTime` values represent UTC. Obtain the time outside Domain through the existing clock abstraction, then pass it to the factory or behavior. Do not call `DateTime.Now` or `DateTime.UtcNow` in a Module Domain type. Reject or normalize non-UTC input at the Application boundary according to the contract; use `DateOnly` for calendar dates that are not instants.

```csharp
public static Result<Promotion> Schedule(DateTime startsAtUtc, DateTime endsAtUtc)
{
    if (startsAtUtc.Kind != DateTimeKind.Utc || endsAtUtc.Kind != DateTimeKind.Utc)
    {
        return Result.Failure<Promotion>(PromotionErrors.UtcTimeRequired);
    }

    if (endsAtUtc <= startsAtUtc)
    {
        return Result.Failure<Promotion>(PromotionErrors.InvalidPeriod);
    }

    return new Promotion(startsAtUtc, endsAtUtc);
}
```

## Raise Domain Events from the Root

A Domain Event is an internal fact raised by the owning Aggregate Root only after the corresponding state change succeeds. Keep it immutable, name it in past tense, and include only stable values the same-Module Application handler needs. Raise it inside the factory/behavior method; `AggregateRoot.Raise` is protected and cannot be called by an external handler.

Pass the UTC occurrence time into the Domain behavior and event. `OrderPro.BuildingBlocks.Domain.DomainEvent` has a parameterless constructor that calls `DateTime.UtcNow`; do not use that constructor in Module Domain code under the UTC rule. Use its explicit `(Guid id, DateTime occurredOnUtc)` base constructor instead:

```csharp
public sealed class AccountOpenedDomainEvent(
    Guid id,
    DateTime occurredOnUtc,
    Guid accountId) : DomainEvent(id, occurredOnUtc)
{
    public Guid AccountId { get; init; } = accountId;
}
```

The event type belongs in its own `.cs` file; the factory shown above belongs in the Aggregate Root's separate file. For an update, mutate only after all checks pass, then raise the event before returning success. Do not raise events for rejected transitions.

The Domain Event handler runs in the owning Module's Application. If another Module must react to a committed fact, Application maps it to the publisher-owned Integration Event and uses the module's approved [Outbox publication path](../../rules/08-integration-events.mdc). Never expose a Domain Event as a cross-Module contract or publish an Integration Event directly from an Entity. See `02-modules.mdc` and `08-integration-events.mdc`.

For inbound events, the consumer stays outside Domain and dispatches an Application use case. That use case validates input, loads the owning Root, obtains any required synchronous foreign data through PublicApi, and passes values into Domain behavior. Domain never handles transport or fetches external data.

## Repository ports and dependencies

Define a repository interface beside its Aggregate only when a use case needs to load or persist it; derive the command port from IGenericCommandRepository<TEntity,TId> and use the matching Infrastructure generic implementation discovered by shared registration. Express operations using Domain types and primitives; do not expose `IQueryable`, DbContext, EF, SQL, Dapper, or another Module's types. Implement the port in Infrastructure. Read models use the Application Query/Dapper path, not Domain repositories. UnitOfWork is an Application/Infrastructure concern.

Domain depends only on `OrderPro.BuildingBlocks.Domain`. Keep persistence mappings, clock services, HTTP, messaging, and all other Module dependencies outside Domain.

## Completion and verification

1. Confirm the type matches its responsibility and invariants live on the owning Entity or Aggregate Root.
2. Confirm expected failures use the shared `Result` / `Error` types and do not throw exceptions as control flow.
3. Confirm time is explicitly UTC and Domain does not read the system clock.
4. Confirm Domain Events are raised inside the Root only for successful behavior and stay internal; outbound Integration Events are handled by Application.
5. Select tests from `09-testing.mdc`: focused Domain UnitTests for changed behavior; ArchitectureTests when project references, layer placement, base-class conventions, or Module boundaries change. Run the relevant tests and report their exact scope.
