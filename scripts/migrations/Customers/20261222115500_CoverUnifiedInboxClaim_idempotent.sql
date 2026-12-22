BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222115500_CoverUnifiedInboxClaim'
)
BEGIN
    DROP INDEX [IX_InboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc] ON [customers].[InboxMessages];
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222115500_CoverUnifiedInboxClaim'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [customers].[InboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [AttemptCount], [LeaseUntilUtc]) WHERE [Status] < 3');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222115500_CoverUnifiedInboxClaim'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261222115500_CoverUnifiedInboxClaim', N'10.0.11');
END;

COMMIT;
GO
