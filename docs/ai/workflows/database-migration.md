# Database migration workflow

Use this workflow whenever a Module's EF model or persisted schema changes. The owning Module controls its schema, DbContext, migration history, snapshot, and SQL artifact.

## 1. Identify and scaffold the owning Module migration

Confirm the Module, Infrastructure project, DbContext type, schema, and current latest migration. Do not combine migrations from different Modules.

From the repository root, scaffold the migration in the owning Infrastructure project and use the API as the startup project:

```powershell
dotnet ef migrations add <MigrationName> `
  --project src/Modules/<Module>/src/OrderPro.Modules.<Module>.Infrastructure/OrderPro.Modules.<Module>.Infrastructure.csproj `
  --startup-project src/API/OrderPro.Api/OrderPro.Api.csproj `
  --context <Module>DbContext `
  --output-dir Database/Migrations
```

EF tooling must create the migration, its designer metadata, and update that DbContext's `*DbContextModelSnapshot.cs`. Review all three together. Check that the migration changes only the intended Module schema and matches the current model. If the snapshot did not update as expected, investigate model discovery/configuration before proceeding; do not silently hand-edit it.

## 2. Generate one immutable SQL artifact per migration

Generate an idempotent script for the migration range and save it under the repository's deployment-script tree at `scripts/migrations/<Module>/`. This keeps migration artifacts beside the existing root `scripts/` convention while separating them from operator/seed scripts. Name each file with the migration ID and `.sql` extension, for example `scripts/migrations/Customers/20261216094500_AddBranchCoverage_idempotent.sql`.

```powershell
$migrationScriptPath = 'scripts/migrations/<Module>/<MigrationId>_idempotent.sql'
$migrationScriptDirectory = Split-Path -Parent $migrationScriptPath
New-Item -ItemType Directory -Path $migrationScriptDirectory -Force | Out-Null
if (Test-Path -LiteralPath $migrationScriptPath) {
    throw "Migration script already exists; inspect it and do not overwrite: $migrationScriptPath"
}

dotnet ef migrations script <PreviousMigration> <MigrationId> `
  --idempotent `
  --project src/Modules/<Module>/src/OrderPro.Modules.<Module>.Infrastructure/OrderPro.Modules.<Module>.Infrastructure.csproj `
  --startup-project src/API/OrderPro.Api/OrderPro.Api.csproj `
  --context <Module>DbContext `
  --output $migrationScriptPath
if ($LASTEXITCODE -ne 0) { throw 'EF SQL script generation failed.' }
```

Use `0` as the starting migration only when producing a full-stream bootstrap script. Keep the output unique and immutable; never overwrite a reviewed artifact. If the migration changes, create and review a new migration and a correspondingly versioned script.

## 3. Check database history before applying

SQL scripts are deployment artifacts; SQL Server records applied EF migration IDs in the owning schema's `__EFMigrationsHistory` table. Before execution, verify the target server/database and inspect that table for the exact MigrationId. For a first migration, the history table may not exist yet; confirm the target is empty/expected and inspect the generated bootstrap script.

```sql
SELECT [MigrationId], [ProductVersion]
FROM [<module-schema>].[__EFMigrationsHistory]
WHERE [MigrationId] = N'<MigrationId>';
```

If the ID is already recorded, do not apply that migration again; compare the deployed database state and script artifact. If absent, review the idempotent script and apply it through the authorized deployment process. Idempotent SQL is a safety guard, not a substitute for checking the intended target and migration history. Never run a script against an unverified or production database as part of local development.

## 4. Review and verify

Review the `.sql` file for the correct schema, only the intended migration ID/range, safe defaults/backfills, indexes, constraints, destructive operations, and correct `__EFMigrationsHistory` handling. Confirm the script is non-empty and valid SQL. Verify upgrade from the expected prior migration and bootstrap on an empty disposable database when the change affects initialization or migration behavior. Confirm the applied migration appears in the owning schema's history table.

Preserve the `.cs` migration, designer metadata, snapshot, and `.sql` artifact together in the change. Do not commit credentials, server names that are secrets, or sanitized connection material into the script or reports.

## 5. Confirm how the migration is applied and keep the module matrix complete

In `Development` and `Local`, the API host discovers all concrete, non-keyed DI-registered contexts derived from BuildingBlocks `ModuleDbContext` and applies pending migrations sequentially in module registration order, in separate scopes. Each context retains its own WriteDatabase options, schema and migration history. Register a new module's context through its normal Bootstrapper/Infrastructure composition; no separate startup migration list is needed. Contexts outside this hierarchy (including the historical `OrderSagaDbContext`) are not migrated automatically. Stage requires reviewed SQL applied separately with the dedicated migration principal. The currently supported shared environments are Development and Stage; no Production deployment is claimed. For databases that require messaging reconciliation and archival, follow the [cutover runbook](../../../src/Modules/Customers/docs/cutover/customers-production-cutover-runbook.md). Verify startup and deployment explicitly.

For every new Module, update this human-readable matrix and the actual migration execution mechanism used by that Module. If migration automation is required, add/update a central manifest and explicit CI/deployment step that discovers and applies the artifacts; do not describe this table alone as an execution manifest. Verify the target, approval, and migration history before applying any script.

| Module | DbContext | Schema |
|---|---|---|
| Assistant | `AssistantDbContext` | `assistant` |
| Catalog | `CatalogDbContext` | `catalog` |
| Customers | `CustomersDbContext` | `customers` |
| DataImport | `DataImportDbContext` | `dataimport` |
| Engagement | `EngagementDbContext` | `engagement` |
| FieldSales | `FieldSalesDbContext` | `fieldsales` |
| Finance | `FinanceDbContext` | `finance` |
| Identity | `IdentityDbContext` | `identity` |
| Inventory | `InventoryDbContext` | `inventory` |
| MarketingIntel | `MarketingIntelDbContext` | `marketingintel` |
| Notification | `NotificationDbContext` | `notification` |
| Ordering | `OrderingDbContext` | `ordering` |
| Pricing | `PricingDbContext` | `pricing` |
| SalesAi | `SalesAiDbContext` | `salesai` |
