BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227093545_IndexUnifiedOutboxEventKindClaim'
)
BEGIN
    DROP INDEX [IX_OutboxMessages_EventKindActiveClaim] ON [customers].[OutboxMessages];
END;

IF EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227093545_IndexUnifiedOutboxEventKindClaim'
)
BEGIN
    DELETE FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227093545_IndexUnifiedOutboxEventKindClaim';
END;

COMMIT;
GO

