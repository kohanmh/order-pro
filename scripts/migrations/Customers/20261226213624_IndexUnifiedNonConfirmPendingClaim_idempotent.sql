BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226213624_IndexUnifiedNonConfirmPendingClaim'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_NonConfirmPendingClaim] ON [customers].[OutboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([EventKind], [AttemptCount], [LeaseUntilUtc]) WHERE [Status] = 0 AND [ConfirmationMode] = 0 AND [EventKind] IN (1,2)');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226213624_IndexUnifiedNonConfirmPendingClaim'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261226213624_IndexUnifiedNonConfirmPendingClaim', N'10.0.11');
END;

COMMIT;
GO

