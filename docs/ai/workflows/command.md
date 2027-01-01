# Command use-case workflow

**Use when:** A backend request adds or changes an Application Command that changes state.

## 1. Confirm ownership and requested entry

Identify the owning Module, Aggregate, business operation, expected `Result` contract, and requested caller. A Command is the use case; an HTTP endpoint, PublicApi contract/facade, or Integration Event consumer is a separate entry adapter. Add only the entry path requested or required by the acceptance criteria.

Read `00-core.mdc`, `03-domain.mdc`, `04-application.mdc`, `07-database.mdc`, and `11-application-slice-files.mdc`; read `06-api.mdc` for HTTP and `08-integration-events.mdc` for event delivery. Follow [add-command-use-case](../skills/add-command-use-case/SKILL.md) and its operation reference.

## 2. Inspect the nearest correct pattern

Inspect the target Module's Aggregate, repository port and EF implementation, UnitOfWork, validators, entry adapters, errors, and focused tests. Reuse naming and mechanisms that fit the contract; do not copy Customers-specific fields, idempotency, actor, concurrency, or routes without a requirement.

## 3. Implement the Application use case

Create the public sealed Command record, internal sealed handler, and a non-empty validator only when input-shape validation is needed. Put each type in its own file under the concept/use-case slice, with PascalCase names and matching folder/namespace.

For every module, follow the [shared infrastructure rule](../rules/12-customers-reference.mdc) for generic repository inheritance, module UnitOfWork contract, transaction ownership and receipt-backed idempotency. Reuse the owning module marker and discovery; do not add a manual repository registration.

The handler loads and changes the Aggregate through Domain behavior and saves through the owning Module's UnitOfWork. The repository is backed by EF Core in Infrastructure; Application must not inject EF/DbContext or use Dapper/SQL for a Command. Return `Result` / `Result<T>` for expected outcomes and propagate cancellation.

Check uniqueness against a database constraint when concurrent duplicates are possible. Add optimistic concurrency or idempotency only when the operation contract requires it, using the established mechanisms and stable errors.

## 4. Add the requested entry adapter

- **HTTP:** Add a separate Presentation `IEndpoint` that binds a request DTO and sends the Command through `ISender`. Keep auth/permission and HTTP result/OpenAPI mapping in Presentation per `06-api.mdc`.
- **PublicApi:** Add the provider-owned contract and thin facade in the locations specified by `04-application.mdc`; the facade dispatches this existing use case and returns its Result.
- **Integration Event:** Add the consumer outside Application and map the event to this Command. Follow `08-integration-events.mdc` for Inbox, receipt, retry, and duplicate delivery.

Do not nest `ISender.Send` inside a use-case handler or create parallel request abstractions.

## 5. Verify

Select focused Domain/Application tests and any entry-contract/Architecture tests required by `09-testing.mdc`. Do not substitute ArchitectureTests for behavior tests. Report the exact checks run and leave unrelated test suites untouched unless a failure or risk justifies expanding scope.
