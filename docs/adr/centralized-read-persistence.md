# ADR: Centralized Query persistence

Status: Accepted for new Queries and implemented in Customers, the only approved migration pilot.

## Decision

Query handlers use concept-based ports in Application. Infrastructure supplies reviewed and parameterized SQL to `IDapperQueryExecutor<TModule>`. Register through `AddModuleReadPersistence` with the owning marker; the shared registration derives the Infrastructure assembly from TModule and verifies module ownership without a separate Assembly argument. Contracts belong to the owning Application assembly. Startup detects registration conflicts.

Customers uses the module-keyed `ConnectionStrings:ReadDatabase` for Queries and Checkout. Module configuration may fall back to the host value of the same key, subject to the isolation and startup checks. `ConnectionStrings:WriteDatabase` is reserved for write persistence. When using the cutover provisioning scripts, use separate principals and grant the Query principal only required read access within the schema. Verify both connection destinations during deployment. Existing modules that have not migrated keep their current connection wiring pending a separately approved migration.

Customers SQL supplies typed `QueryConsistency.Eventual` or `QueryConsistency.Strong`. Eventual can use a replica. Strong requires Primary using the read-only principal and fails when it cannot reach Primary. The shared `IReadTransactionExecutor<TModule>` owns the Checkout lease and runs its fixed reviewed SELECT. Schema checks and `ReadOnlySqlValidator` complement SQL permissions.

The executor owns buffering, connection lifetime, cancellation, timeout, and safe diagnostics. `<Module>:ReadPersistence:CommandTimeoutSeconds` and `SlowQueryMilliseconds` default to 30 and 500. `OrderPro.ReadPersistence` telemetry uses safe metadata and stable Query IDs. Unexpected exceptions retain their identity. Use explicit search normalization only for approved parameters. Preserve exact identity and code parameters.

## Tradeoffs and rollout

Conceptual SQL repositories retain explicit projection, ordering and access scope. Buffering bounds connection lifetimes and consumes memory proportional to the result. A count and page in one batch do not imply a snapshot at default isolation. Keep transactional Command reads and message workers on their owning write paths. This ADR does not authorize another module migration or establish production performance.

See the [Customers agent rule](../ai/rules/12-customers-reference.mdc) and [operational runbook](../../src/Modules/Customers/docs/cutover/customers-production-cutover-runbook.md).
