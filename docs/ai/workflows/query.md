# Query use-case workflow

**Use when:** A backend request adds or changes a read-only Application Query.

## 1. Confirm ownership and response contract

Identify the owning Module, caller, required response, filters, ordering, paging behavior, and whether an entry adapter is requested. Read `00-core.mdc`, `02-modules.mdc`, `04-application.mdc`, `07-database.mdc`, and `11-application-slice-files.mdc`; read `06-api.mdc` for HTTP. Follow [add-query-use-case](../skills/add-query-use-case/SKILL.md) and the matching detail/list/search reference.

## 2. Design a read-only slice

Use a public sealed Query record, internal sealed handler, and public response record, each in its own `.cs` file under the owning concept/use-case folder. Use PascalCase verb-object names and matching file/folder/namespace names. Do not add a validator unless Query validation has been deliberately configured and registered; otherwise validate query bounds in the handler.

The handler returns `Result<TResponse>` or `Result<PaginatedResult<TResponse>>`. Return expected input and not-found failures using the established `Result`/`Error` contract; do not throw for expected outcomes.

## 3. Query data with Dapper

Inject an Application read port with a method for the Query shape. Implement it in the module's Infrastructure using `IDapperQueryExecutor<TModule>` and pass the `CancellationToken`. For every module, implement the shared `IQueryRepository` marker and use the typed consistency policy in the [shared infrastructure rule](../rules/12-customers-reference.mdc). Let shared discovery register the repository; do not add manual DI registration. Parameterize values, select only required fields, and query only the owning Module's schema. Keep EF/DbContext, Domain repositories, Aggregates, and Dapper writes out of this path.

For foreign data, call the owner Module's PublicApi in-process and compose in Application. Use HTTP only over a true network/deployment boundary. Never join another Module's schema.

Normalize or reject paging/filter/cursor input consistently. Make empty search, soft-delete/active/visibility predicates, and sort order match the actual schema and business contract. Use deterministic pagination with a unique tie-breaker; guard empty ID lists before `IN @Ids`.

## 4. Add the requested entry adapter

- **HTTP:** Add a separate Presentation `IEndpoint` that maps request DTOs to the Query and sends through `ISender`. Map success to the actual response value and failure to ProblemDetails as defined by `06-api.mdc`; OpenAPI describes the JSON body, not `Result<T>`.
- **PublicApi:** Add a provider-owned contract and thin provider Application facade only when requested. Return the shared Result; do not add an HTTP hop.

## 5. Verify

Use `09-testing.mdc`: focused Query/Application tests for filters, paging, ordering, and Results; ArchitectureTests for changed boundaries; HTTP/PublicApi contract tests when those entry contracts change; SQL Server integration tests when provider-specific SQL behavior matters. Report exact checks performed.
