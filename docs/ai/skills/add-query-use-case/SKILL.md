---
name: add-query-use-case
description: >-
  Adds a read-only Application Query in the owning Module using Dapper against that
  Module's schema. Add an HTTP endpoint or PublicApi contract only when requested.
---

# Add a Query use case

Read `00-core.mdc`, `04-application.mdc`, `07-database.mdc`, and `11-application-slice-files.mdc` from `docs/ai/rules/`. Read `02-modules.mdc` when a query needs data from another Module and follow an applicable Workflow.

## Scope and entry paths

This Skill creates the read-only Application Query and its handler. Entry adapters are separate:

| Requested entry path | Add or change |
|---|---|
| HTTP | A separate Presentation `IEndpoint` file that sends the Query through `ISender`. |
| In-process synchronous call | A PublicApi contract and provider facade only when requested; the facade dispatches this Query and returns its Result. |

An incoming Integration Event normally triggers a Command, not a read Query. Do not add a consumer or endpoint unless the requested flow requires it.

## Query data access and result contract

Inject a use-case-oriented Application read repository implementing IQueryRepository. Shared read persistence discovers its implementation automatically; no individual registrations. Implement the contract in the owning Module's Infrastructure with `IDapperQueryExecutor<TModule>`. Apply the [shared infrastructure rule](../../rules/12-customers-reference.mdc) for its explicit consistency policy. Keep SQL and connection handling out of Application and access only the owning schema. Do not use EF, `DbContext`, Domain repositories, Aggregates, or Dapper writes for a Query.

When a read model needs foreign data, call that Module's PublicApi in-process and compose the result in Application. Use HTTP only across an actual network/deployment boundary; never join another Module's schema.

The handler returns `Result<TResponse>` or `Result<PaginatedResult<TResponse>>`. Return expected failures through the established `Error`/`Result` pattern. Put query-input errors in the established Application/use-case error contract; use a Domain error only for a genuine domain condition. HTTP endpoints map `Result<T>` to the value or ProblemDetails as defined by `06-api.mdc`; Swagger describes the actual response type, never `Result<T>`.

Pass `CancellationToken` through the repository to the executor. Give each statement or batch a stable module-prefixed query ID.

## Route the query shape

Use the reference that matches the actual caller and response contract. Customers examples are navigation examples, not schemas to copy.

| Read shape | Reference |
|---|---|
| One resource/detail | [reference/get-by-id.md](reference/get-by-id.md) |
| Paged list/grid | [reference/list.md](reference/list.md) |
| Typeahead/autocomplete | [reference/search.md](reference/search.md) |

## Naming and files

Follow `11-application-slice-files.mdc`. Use PascalCase, a clear verb-object name (for example `GetWidgetQuery` or `SearchWidgetsQuery`), and a matching use-case folder/namespace. Keep the public Query record, internal Handler, and public response record in separate `.cs` files; one type per file. Add an endpoint in its own Presentation file only when HTTP is requested. Do not add empty validators or place multiple classes/types in a source file.

Query validators are not run by the current command-only FluentValidation pipeline. Guard paging, filter, and cursor inputs in the handler unless Query validation has been deliberately implemented and registered.

## Query behavior

- Clamp page/limit values in the handler and parameterize SQL.
- Select only needed columns; never use `SELECT *`.
- Use actual table/domain semantics for active, deleted, and visibility filters. Do not add a generic `IsDeleted` or `active` predicate unless that column/meaning exists.
- Define empty-search behavior, ordering, and pagination semantics explicitly.
- For cursor paging, use a stable ordering with a unique tie-breaker; validate cursor shape and return a stable use-case error for invalid input.
- Do not add caching unless the request requires it and its invalidation/consistency behavior is defined.

## Verification

Select checks from `09-testing.mdc`: focused Query/Application UnitTests for filters, paging, ordering, and Result outcomes; ArchitectureTests when project/layer boundaries change; HTTP or PublicApi ContractTests when those contracts change. Use SQL Server integration tests when behavior depends on real SQL Server semantics. Report the exact checks performed.
