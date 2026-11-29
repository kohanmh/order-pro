# FieldSales database upgrade — 2026-11-29

## Source finding

At backend commit `b7a6ee4c`, FieldSales had only `20261129045619_Create Database`. It was created by renaming `20261121033930_Create Database` in commit `104fc356`, while changing the model: the newer file removed the four legacy Inbox/Outbox tables and the outbox index. It still contained `CreateTable` operations for every remaining FieldSales table. An existing database whose `[fieldsales].[__EFMigrationsHistory]` contains only the old ID would therefore see the newer initial migration as pending and attempt to create existing tables.

The original migration files have been restored from the parent of `104fc356`, including their designer model. The `20261129045619_Create Database` ID is retained as a metadata-only migration: its target model no longer maps the four legacy messaging tables, but `Up` and `Down` leave the physical tables and their data intact. The current `FieldSalesDbContextModelSnapshot` matches that target model. This preserves the old database path and keeps fresh installs able to create the original schema. EF migration history is in `[fieldsales].[__EFMigrationsHistory]`, configured by `FieldSalesModule`.

## Preflight, before any Stage or Production deployment

Run read-only checks against the intended database and retain the output:

```sql
SELECT MigrationId, ProductVersion
FROM [fieldsales].[__EFMigrationsHistory]
ORDER BY MigrationId;

SELECT t.name AS TableName, SUM(p.rows) AS RowCount
FROM sys.tables AS t
JOIN sys.schemas AS s ON s.schema_id = t.schema_id
JOIN sys.partitions AS p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
WHERE s.name = N'fieldsales'
GROUP BY t.name
ORDER BY t.name;
```

Also take a verified database backup and record row counts and representative row keys for FieldSales business tables and the four legacy messaging tables. Do not write migration history directly on a live environment as a substitute for a schema comparison.

| History state | Action |
| --- | --- |
| Neither FieldSales ID | Fresh install: apply the complete chain after confirming the FieldSales schema is absent. |
| Old ID only | Supported upgrade: apply the pending metadata-only migration. Existing tables and data remain in place. |
| Both IDs | No pending FieldSales migration; verify schema and data before proceeding. |
| New ID only | Stop. The old ID is pending but its initial migration would recreate existing tables. Compare that environment's physical schema and data with the original and current models, then create an environment-specific reconciliation plan. No automatic history rewrite is included. |

Generate an idempotent script from the repository root, review its SQL and the preflight output, then execute it against the approved database before deploying the corresponding application image:

```powershell
dotnet ef migrations script --idempotent --context FieldSalesDbContext --project src/Modules/FieldSales/src/OrderPro.Modules.FieldSales.Infrastructure/OrderPro.Modules.FieldSales.Infrastructure.csproj --startup-project src/API/OrderPro.Api/OrderPro.Api.csproj --output fieldsales-upgrade.sql
sqlcmd -b -S <approved-server> -d <approved-database> -E -i fieldsales-upgrade.sql
```

Use the approved authentication method if integrated authentication is unavailable. The generated SQL is an output artifact for review and should not be committed. Verify history and sample rows after execution, then run the same approved script again to confirm idempotence. Restore from the verified backup if post-checks fail. Do not use EF `Down` as a data recovery mechanism.

## Inbox/Outbox migration inventory

All of these migrations are present in source at `b7a6ee4c`; their application to Stage or Production has not been verified against database history.

| Module | Migration ID | Up operations |
| --- | --- | --- |
| Pricing | `20261129051814_AddRetryAndDeadLetterFieldsToInboxOutbox` | Four added columns; drops two Inbox tables |
| Ordering | `20261129052209_AddRetryAndDeadLetterFieldsToOutbox` | Four added columns; drops two Inbox tables |
| Notification | `20261129052903_AddRetryAndDeadLetterFieldsToInbox` | Four added columns; drops two Outbox tables |
| Inventory | `20261129053359_AddRetryAndDeadLetterFieldsToOutboxInbox` | Eight added columns |
| Identity | `20261129053552_AddRetryAndDeadLetterFieldsToOutboxInbox` | Eight added columns |
| Finance | `20261129053759_AddRetryAndDeadLetterFieldsToOutboxInbox` | Eight added columns |
| Engagement | `20261129054025_AddRetryAndDeadLetterFieldsToOutboxInbox` | Eight added columns |
| Customers | `20261129054314_AddRetryAndDeadLetterFieldsToOutboxInbox` | Eight added columns |
| Catalog | `20261129055414_AddRetryAndDeadLetterFieldsToOutboxInbox` | Eight added columns |

Each module configures its own schema-qualified `__EFMigrationsHistory` table. `Program.cs` calls `ApplyMigrations()` only in Development and Local; `ApplyMigrations()` covers Customers, Identity and Assistant only. The inspected deployment pipeline and Stage compose file do not apply migrations. Therefore Stage and Production need a separate, reviewed migration step **before** the new application image starts. Generate and inspect an idempotent script for each DbContext with the same `dotnet ef migrations script --idempotent --context <ContextName> --project <module-infrastructure.csproj> --startup-project src/API/OrderPro.Api/OrderPro.Api.csproj` pattern. Run only the scripts whose history and schema have passed preflight.

The Pricing, Ordering and Notification migrations drop messaging tables. Check their row counts and whether pending messages still need processing before approving those scripts. If data must be retained, prepare a separate data-preserving migration plan; do not deploy the new application against an incompatible schema or run the destructive script blindly. For migrations that only add columns, inspect defaults, locking impact and current history, then apply before application deployment. Pause message consumers during schema changes where required by the operational runbook.

## Verification performed

- `MigrationScriptRegressionTests`: two tests passed. The old ID and current ID are discoverable, and the generated old-to-current script contains no `CREATE TABLE`, `DROP TABLE` or `ALTER TABLE`.
- `FieldSalesLocalDbMigrationTests`: one opt-in test passed against SQL Server LocalDB. It migrated a fresh database twice. It built a legacy database by applying the original migration, inserted a SalesLine sample, backed it up, restored an isolated copy, migrated that copy twice, and compared the sample row and actual EF history before and after. It then restored the backup over the copy and verified that the original row and history returned. Temporary databases and backup were removed by the test.
- This is a representative old-schema test database, not a copy of Stage or Production. Neither environment's history, data or backup was accessed or changed. A Stage/Production rollout remains gated on read-only history/schema evidence and a verified backup.

To rerun the LocalDB test on Windows:

```powershell
$env:ORDERPRO_RUN_LOCALDB_MIGRATION_TEST = '1'
dotnet test src/Modules/FieldSales/tests/OrderPro.Modules.FieldSales.IntegrationTests/OrderPro.Modules.FieldSales.IntegrationTests.csproj --filter FullyQualifiedName~FieldSalesLocalDbMigrationTests
```
