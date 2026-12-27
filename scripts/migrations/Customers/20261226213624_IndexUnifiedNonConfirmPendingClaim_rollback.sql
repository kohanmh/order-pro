BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226213624_IndexUnifiedNonConfirmPendingClaim'
)
BEGIN
    DROP INDEX [IX_OutboxMessages_NonConfirmPendingClaim] ON [customers].[OutboxMessages];
END;

IF EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226213624_IndexUnifiedNonConfirmPendingClaim'
)
BEGIN
    DELETE FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226213624_IndexUnifiedNonConfirmPendingClaim';
END;

COMMIT;
GO

