SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET QUOTED_IDENTIFIER ON;
GO
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    IF EXISTS (
        SELECT IdempotencyKey FROM customers.CustomerCreditLedgers
        WHERE IdempotencyKey <> N''
        GROUP BY IdempotencyKey HAVING COUNT(*) > 1
    )
        THROW 51000, 'Existing nonempty Customers ledger keys require reconciliation before creating the unique index.', 1;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[customers].[OutboxMessages]') AND [c].[name] = N'OccurredOnUtc');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [customers].[OutboxMessages] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [customers].[OutboxMessages] ADD DEFAULT (SYSUTCDATETIME()) FOR [OccurredOnUtc];
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [CausationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [ConfirmationAttemptCount] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [ConfirmationMode] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [ConfirmationTimeout] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [ConfirmedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [ContractVersion] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [CorrelationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [Destination] nvarchar(1024) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [EventId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [EventKind] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [Headers] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [LeaseId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [LeaseUntilUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [PublishedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [RoutingKey] nvarchar(255) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [SourceModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [Status] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [TargetModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[customers].[InboxMessages]') AND [c].[name] = N'OccurredOnUtc');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [customers].[InboxMessages] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [customers].[InboxMessages] ADD DEFAULT (SYSUTCDATETIME()) FOR [OccurredOnUtc];
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [CausationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [ContractVersion] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [CorrelationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [EventId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [HandlerKey] nvarchar(160) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [LeaseId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [LeaseUntilUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [MessageId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [PayloadHash] varchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [SourceModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [Status] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    CREATE TABLE [customers].[IdempotencyRecords] (
        [Id] uniqueidentifier NOT NULL,
        [OperationName] nvarchar(100) NOT NULL,
        [ScopeKey] nvarchar(160) NOT NULL,
        [IdempotencyKey] nvarchar(160) NOT NULL,
        [Fingerprint] varchar(64) NOT NULL,
        [ResourceId] uniqueidentifier NULL,
        [Result] nvarchar(2000) NULL,
        [ResultVersion] int NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CompletedAtUtc] datetime2 NULL,
        [ExpiresAtUtc] datetime2 NULL,
        CONSTRAINT [PK_IdempotencyRecords] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc] ON [customers].[OutboxMessages] ([Status], [NextAttemptAtUtc], [OccurredOnUtc]) WHERE [Status] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InboxMessages_MessageId_HandlerKey] ON [customers].[InboxMessages] ([MessageId], [HandlerKey]) WHERE [MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_InboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc] ON [customers].[InboxMessages] ([Status], [NextAttemptAtUtc], [OccurredOnUtc]) WHERE [Status] < 3');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CustomerCreditLedgers_IdempotencyKey] ON [customers].[CustomerCreditLedgers] ([IdempotencyKey]) WHERE [IdempotencyKey] <> N''''');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_IdempotencyRecords_ExpiresAtUtc] ON [customers].[IdempotencyRecords] ([ExpiresAtUtc]) WHERE [ExpiresAtUtc] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    CREATE UNIQUE INDEX [IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey] ON [customers].[IdempotencyRecords] ([OperationName], [ScopeKey], [IdempotencyKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    INSERT INTO customers.IdempotencyRecords
        (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResourceId, ResultVersion, CreatedAtUtc, CompletedAtUtc)
    SELECT r.Id, N'customers-mutation', N'module', TRIM(r.[Key]), r.Fingerprint, r.ResourceId, 1, r.CreatedAt, r.CreatedAt
    FROM customers.CustomerMutationReceipts r
    JOIN (
        SELECT TRIM([Key]) AS NormalizedKey FROM customers.CustomerMutationReceipts
        WHERE TRIM([Key]) <> N'' GROUP BY TRIM([Key]) HAVING COUNT(*) = 1
    ) candidates ON candidates.NormalizedKey = TRIM(r.[Key]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261221092500_StageUnifiedCustomersMessaging', N'10.0.11');
END;

COMMIT;
GO
