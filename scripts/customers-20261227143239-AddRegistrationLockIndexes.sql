-- Customers: non-unique registration lock indexes.
-- MigrationId: 20261227143239_AddRegistrationLockIndexes
-- ProductVersion: 10.0.11
--
-- IX_Customers_NationalCode is not unique.
-- IX_CustomerMemberships_UserId_CustomerId is not unique.
-- Idempotent: skips an index and the history row when they already exist.
-- Run against the target database yourself. This file does not choose the server.

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_Customers_NationalCode'
      AND object_id = OBJECT_ID(N'[customers].[Customers]')
)
BEGIN
    CREATE INDEX [IX_Customers_NationalCode] ON [customers].[Customers] ([NationalCode]);
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_CustomerMemberships_UserId_CustomerId'
      AND object_id = OBJECT_ID(N'[customers].[CustomerMemberships]')
)
BEGIN
    CREATE INDEX [IX_CustomerMemberships_UserId_CustomerId] ON [customers].[CustomerMemberships] ([UserId], [CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227143239_AddRegistrationLockIndexes'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261227143239_AddRegistrationLockIndexes', N'10.0.11');
END;

COMMIT;
GO

