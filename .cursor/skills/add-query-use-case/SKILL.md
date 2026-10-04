---
name: add-query-use-case
description: >-
  Adds a read HTTP use case (Query + Dapper handler + IEndpoint) by cloning the Customers
  Module slice pattern into the owning Module. Use when the user asks to get by id, get
  details, list, paginate, search, typeahead, lookup, or add a GET/query endpoint.
---

# Add a query use case

Customers is the **canonical pattern**. Copy the nearest sibling in the **target Module**; do not copy Customer columns into another Module's SQL.

Always-on architecture: `.cursor/rules/00-core.mdc` through `10-dotnet10.mdc`. Shared file layout: [template.md](template.md).

## CQRS (this skill is Queries only)

| | Query |
|---|---|
| Layer | Application `*QueryHandler` |
| Read | `IDbConnectionFactory` + Dapper SQL against this Module's schema |
| Forbidden | EF, `DbContext`, Domain `I*Repository`, Aggregate load, Dapper writes |

Mutations belong in `add-command-use-case`.

## Route the request

| User intent | Reference | Canonical Customers files |
|---|---|---|
| Get one by id / detail | [reference/get-by-id.md](reference/get-by-id.md) | `GetCustomer` |
| List / page / admin grid (`page`, `pageSize`) | [reference/list.md](reference/list.md) | `GetCustomers` |
| Search / typeahead / autocomplete (`q`, cursor) | [reference/search.md](reference/search.md) | `SearchCustomers` |

**List vs search:** admin table with OFFSET/FETCH → `list.md`. Combobox `{id,name}` with `q`/`cursor` → `search.md`. Do not merge them into one endpoint unless the target Module already does.

If the request mutates state (POST create, PUT, DELETE), stop and use skill `add-command-use-case`.

## Non-negotiable

- Query handler: `IDbConnectionFactory` + Dapper. Own schema only (`[customers].…` → `[catalog].…` etc.).
- No EF, no Domain repository, no `SELECT *`, no join to another Module's schema.
- Foreign names: HTTP named client, then compose in memory.
- Query: `public sealed record` ending with `Query`. Handler **internal**.
- Response: `public sealed record` in the slice. Never return Domain Entities.
- Clamp pagination in the handler. Parameterize SQL.
- Do not add `ICacheService` unless that Module already caches this resource.

## After writing

Run the owning Module ArchitectureTests:

```text
dotnet test src/Modules/<Module>/tests/OrderPro.Modules.<Module>.ArchitectureTests/OrderPro.Modules.<Module>.ArchitectureTests.csproj
```
