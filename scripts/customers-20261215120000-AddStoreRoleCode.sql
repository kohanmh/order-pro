-- Customers: Stores.RoleCode for store role assignment during registration
-- MigrationId: 20261215120000_AddStoreRoleCode
-- Idempotent: skips column / history row when already present.

BEGIN TRANSACTION;

IF COL_LENGTH(N'customers.Stores', N'RoleCode') IS NULL
BEGIN
    ALTER TABLE [customers].[Stores]
    ADD [RoleCode] nvarchar(50) NULL;
END

IF NOT EXISTS (
    SELECT 1
    FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215120000_AddStoreRoleCode')
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215120000_AddStoreRoleCode', N'10.0.11');
END

COMMIT TRANSACTION;