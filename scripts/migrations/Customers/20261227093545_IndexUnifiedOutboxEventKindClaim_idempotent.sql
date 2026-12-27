BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227093545_IndexUnifiedOutboxEventKindClaim'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_EventKindActiveClaim] ON [customers].[OutboxMessages] ([EventKind], [NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [LeaseUntilUtc], [AttemptCount], [ConfirmationAttemptCount]) WHERE [Status] IN (0,1,3,5) AND [EventKind] IN (1,2)');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227093545_IndexUnifiedOutboxEventKindClaim'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261227093545_IndexUnifiedOutboxEventKindClaim', N'10.0.11');
END;

COMMIT;
GO

