# ADR: Centralized read persistence

Status: Accepted for new Queries and the Customers pilot.

## Context

Query handlers historically used the host's `IDbConnectionFactory` and wrote Dapper calls beside application validation and response mapping. Each caller owned its connection and command definitions, which made timeouts, instrumentation, and disposal inconsistent. The same factory is also wired into legacy messaging paths, so replacing it with a restricted read principal would affect Inbox and Outbox workers.

## Decision

New and migrated Queries depend on a use-case-oriented read port in the owning Application assembly. Related Queries share the port. The owning Infrastructure Repository supplies reviewed, parameterized SQL to the scoped `IDapperReadExecutor<TModule>`. Register the module marker and scan only the specified Infrastructure assembly during startup. Repository contracts must belong to that module's Application assembly. Registration conflicts fail at startup. Explicit registration is available when scan is disabled.

The executor uses the existing read factory by default. Configure `ConnectionStrings:<Module>ReadDatabase` for a dedicated login. Grant it only required SELECT permissions in the module schema and verify actual grants before considering isolation enforced at the database. The fallback connection can have broader privileges. Neither the generic type, the schema tag, nor the omission of a write API confers SQL permissions. SQL originates in Infrastructure code, never from a request, and sorting uses fixed expressions with parameterized choices. Review SQL schema ownership and reviewed projection columns during migration. Do not rely on a regex for database access control.

`<Module>:ReadPersistence:CommandTimeoutSeconds` defaults to 30. `<Module>:ReadPersistence:SlowQueryMilliseconds` defaults to 500. The executor buffers results and disposes readers and connections, preserving the original exception. A subscriber to the `OrderPro.ReadPersistence` ActivitySource receives stable query identifiers and safe runtime metadata. Unexpected error logging remains at the existing boundary. The executor does not retry.

Use the shared Persian normalization helper only for a parameter matched against a column that already has the corresponding normalized representation. Exact identity fields and the Customers pilot's existing Name/Code predicates keep their original parameter semantics.

## Alternatives and tradeoffs

- Keeping Dapper in handlers with a helper has less initial churn, but leaves SQL and connection handling available in every handler and weakens layer enforcement.
- A generic repository that generates SQL for DTOs hides access scope, joins, projections and ordering. Use explicit SQL in conceptual repositories.
- A SQL parser adds maintenance and cannot establish effective database privileges. Use reviewed static SQL and SQL Server permissions.
- Replacing all legacy callers at once risks changing Command consistency, event delivery, ETL, and replica behavior. Keep write-side reads and workers on their established paths.

## Performance and consistency

The Customers list uses one SQL batch for count and data and keeps the previous ordering and page shape. A single batch is not a shared snapshot under the default isolation level. Buffering bounds connection lifetime to materialization, and it retains memory proportional to the returned page. No benchmark or production latency improvement is established.

## Migration baseline and roadmap

The pilot covers Customers `GetCustomer`, `GetAccessibleCustomers`, `GetCustomers`, and `SearchCustomers`. Tests enforce the boundary on those slices. Other existing Customers Queries, and all existing Queries in other modules, are the temporary direct-Dapper baseline. Do not expand that baseline with new work.

1. Finish Customers by grouping related Store, Geography, Access, and lookup Queries into conceptual read ports. Inventory the multi-mapping and multiple-result shapes before adapting them.
2. Move Catalog GetBrands and SearchBrands first. Migrate GetProducts separately with Store, Vendor, Audience, Pricing, Inventory, and Persian search regression coverage.
3. Migrate Ordering, then Pricing, Inventory, Finance, and remaining modules. Preserve cross-module PublicApi composition and document separate connection consistency for Command-side reads.
4. Tighten each module's architecture test as coverage expands. Move Dapper package ownership to Infrastructure and remove the shared Application Dapper reference after all its direct consumers are gone.
