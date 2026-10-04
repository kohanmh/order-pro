---
name: add-command-use-case
description: >-
  Adds a mutating HTTP use case (create/update/delete Command + IEndpoint) by cloning the
  Customers Module slice pattern into the owning Module. Use when the user asks to add,
  create, POST, update, PUT, PATCH, delete, remove, archive, activate, or deactivate a
  resource, or to add a new command endpoint.
---

# Add a command use case

Customers is the **canonical pattern**. Copy the nearest sibling in the **target Module**; do not paste Customer fields into Catalog/Pricing/etc.

Always-on architecture: `.cursor/rules/00-core.mdc` through `10-dotnet10.mdc`. Shared file layout: [template.md](template.md).

## CQRS (this skill is Commands only)

| | Command |
|---|---|
| Layer | Application `*CommandHandler` |
| Persist | Domain `I*Repository` + `IUnitOfWork` (EF lives in Infrastructure) |
| Forbidden | `DbContext`, Dapper, SQL, query repositories |

Reads belong in `add-query-use-case`.

## Route the request

| User intent | Reference | Canonical Customers files |
|---|---|---|
| Create / add / POST new resource | [reference/add.md](reference/add.md) | `CreateCustomer` |
| Update / edit / PUT / PATCH | [reference/edit.md](reference/edit.md) | `UpdateCustomer` |
| Delete / remove by id | [reference/delete.md](reference/delete.md) | `DeleteCustomer` |

If the request is a read (GET, list, search, by-ids), stop and use skill `add-query-use-case`.

If several mutations are requested, apply one reference per operation (separate IEndpoint files).

## Non-negotiable

- Owning Module owns the Aggregate. No other Module's Domain, DbContext, or schema.
- Presentation: `internal sealed class` `IEndpoint` → `ISender`. No SQL.
- Command: `public sealed record` ending with `Command`. Handler and validator **internal**.
- Handler: repository + Entity methods + `IUnitOfWork`. Never `DbContext`.
- Do not register routes in `Program.cs`. Discovery is `AddEndpoints(Presentation.AssemblyReference.Assembly)`.
- Include idempotency, `ActorUserId`, `RowVersion`, or `SaveAsync` **only** if that Module already uses them for similar mutations.

## After writing

Run the owning Module ArchitectureTests:

```text
dotnet test src/Modules/<Module>/tests/OrderPro.Modules.<Module>.ArchitectureTests/OrderPro.Modules.<Module>.ArchitectureTests.csproj
```
