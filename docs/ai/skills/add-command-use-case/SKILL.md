---
name: add-command-use-case
description: >-
  Adds a state-changing Application Command in the owning Module. Use when asked to add
  a business operation that creates, changes, or removes state. Add an HTTP endpoint,
  PublicApi contract, or Integration Event consumer only when that entry path is requested.
---

# Add a Command use case

Read `00-core.mdc`, `04-application.mdc`, and `11-application-slice-files.mdc` from `docs/ai/rules/`. Also read the Domain and database rules when the change affects invariants or persistence. Follow an applicable Workflow from `docs/ai/workflows/`.

## Scope and entry paths

This Skill creates the Application Command and its owning use case. An entry adapter is a separate concern:

| Requested entry path | Add or change |
|---|---|
| HTTP | A separate Presentation `IEndpoint` file that sends the Command through `ISender`. |
| In-process synchronous call | A PublicApi contract and provider facade only when requested; the facade dispatches the same Command. |
| Incoming Integration Event | A consumer outside Application that maps the event to the Command, only when requested. |

Do not add all entry paths by default. Incoming event consumers follow `08-integration-events.mdc`; PublicApi contracts and facades follow `04-application.mdc` and the PublicApi Workflow.

## Command persistence

The Application handler uses the owning Module's generic Domain command repository contract and UnitOfWork. Follow [the shared baseline](../../rules/12-customers-reference.mdc); let shared discovery register the repository. Existing receipt-backed commands use shared IBusinessIdempotency<TModule> with the module's typed definition. The repository is implemented with EF Core in the Module's Infrastructure. Application must not inject `DbContext`, EF types, `IDbConnectionFactory`, or execute Dapper/SQL for a Command.

Return `Result` or `Result<T>` from the use case. Return expected validation, not-found, conflict, and domain failures through the established `Error` types; do not throw for expected outcomes. Keep invariants in Domain and input-shape validation in the Command validator.

## Routing and file layout

Select the reference for create, update, or delete below, then adapt it to the target Module's nearest correct example. Customers is a navigation example only; do not copy its business fields, cache, actor, concurrency, or idempotency behavior without a requirement.

| Operation | Reference |
|---|---|
| Create | [reference/add.md](reference/add.md) |
| Update | [reference/edit.md](reference/edit.md) |
| Delete/archive | [reference/delete.md](reference/delete.md) |

Follow `11-application-slice-files.mdc`: one public Command record, one internal Handler, and a non-empty internal Validator when needed, each in its own file in the use-case slice. Use PascalCase type/file names, a clear verb-object use-case name (for example `CreateWidgetCommand`), and namespaces matching folders. Do not put multiple types/classes in one source file or add empty validators.

## Persistence correctness

- A repository pre-check for a unique value improves the error message but does not prevent concurrent duplicates. Enforce uniqueness with the owning database constraint/index and map its known violation to a stable `Result` conflict.
- Add optimistic concurrency only when the operation contract requires protection from lost updates. Reuse the Module's established EF/UnitOfWork handling and test the conflict outcome; do not add `RowVersion` just because another Module has it.
- Add idempotency only when the caller can retry an operation with duplicate side effects and an explicit idempotency contract is required. Reuse the same key across retries and follow the Inbox/Outbox/idempotency rules; do not infer a requirement from a neighboring implementation.
- Pass `CancellationToken` through asynchronous repository and unit-of-work calls.

## Verification

Select checks from `09-testing.mdc`: normally focused Domain/Application UnitTests for the behavior, ArchitectureTests when project/layer boundaries change, and Presentation/PublicApi contract tests when the corresponding entry contract changes. Do not run only ArchitectureTests as a substitute for behavior tests. Report the exact checks performed.
