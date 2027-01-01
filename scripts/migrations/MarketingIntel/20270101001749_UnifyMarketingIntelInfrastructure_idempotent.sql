BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [marketingintel].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101001749_UnifyMarketingIntelInfrastructure'
)
BEGIN
    CREATE TABLE [marketingintel].[IdempotencyRecords] (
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
    SELECT * FROM [marketingintel].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101001749_UnifyMarketingIntelInfrastructure'
)
BEGIN
    CREATE TABLE [marketingintel].[InboxMessages] (
        [Id] uniqueidentifier NOT NULL,
        [Type] nvarchar(max) NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [OccurredOnUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [ProcessedOnUtc] datetime2 NULL,
        [Error] nvarchar(max) NULL,
        [AttemptCount] int NOT NULL DEFAULT 0,
        [LastAttemptAtUtc] datetime2 NULL,
        [NextAttemptAtUtc] datetime2 NULL,
        [DeadLetteredAtUtc] datetime2 NULL,
        [MessageId] uniqueidentifier NULL,
        [EventId] uniqueidentifier NULL,
        [HandlerKey] nvarchar(160) NULL,
        [ContractVersion] int NOT NULL DEFAULT 1,
        [PayloadHash] varchar(64) NULL,
        [SourceModule] nvarchar(64) NULL,
        [CorrelationId] uniqueidentifier NULL,
        [CausationId] uniqueidentifier NULL,
        [Status] tinyint NULL,
        [LeaseId] uniqueidentifier NULL,
        [LeaseUntilUtc] datetime2 NULL,
        CONSTRAINT [PK_InboxMessages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [marketingintel].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101001749_UnifyMarketingIntelInfrastructure'
)
BEGIN
    CREATE TABLE [marketingintel].[OutboxMessages] (
        [Id] uniqueidentifier NOT NULL,
        [Type] nvarchar(500) NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [OccurredOnUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [ProcessedOnUtc] datetime2 NULL,
        [Error] nvarchar(max) NULL,
        [AttemptCount] int NOT NULL DEFAULT 0,
        [LastAttemptAtUtc] datetime2 NULL,
        [NextAttemptAtUtc] datetime2 NULL,
        [DeadLetteredAtUtc] datetime2 NULL,
        [EventId] uniqueidentifier NULL,
        [EventKind] tinyint NULL,
        [ContractVersion] int NOT NULL DEFAULT 1,
        [Headers] nvarchar(max) NULL,
        [SourceModule] nvarchar(64) NULL,
        [TargetModule] nvarchar(64) NULL,
        [Destination] nvarchar(1024) NULL,
        [RoutingKey] nvarchar(255) NULL,
        [CorrelationId] uniqueidentifier NULL,
        [CausationId] uniqueidentifier NULL,
        [ConfirmationMode] int NOT NULL DEFAULT 0,
        [ConfirmationTimeout] int NOT NULL DEFAULT 0,
        [Status] tinyint NULL,
        [ConfirmationAttemptCount] int NOT NULL DEFAULT 0,
        [PublishedAtUtc] datetime2 NULL,
        [ConfirmedAtUtc] datetime2 NULL,
        [LeaseId] uniqueidentifier NULL,
        [LeaseUntilUtc] datetime2 NULL,
        CONSTRAINT [PK_OutboxMessages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [marketingintel].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101001749_UnifyMarketingIntelInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_IdempotencyRecords_ExpiresAtUtc] ON [marketingintel].[IdempotencyRecords] ([ExpiresAtUtc]) WHERE [ExpiresAtUtc] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [marketingintel].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101001749_UnifyMarketingIntelInfrastructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey] ON [marketingintel].[IdempotencyRecords] ([OperationName], [ScopeKey], [IdempotencyKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [marketingintel].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101001749_UnifyMarketingIntelInfrastructure'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InboxMessages_MessageId_HandlerKey] ON [marketingintel].[InboxMessages] ([MessageId], [HandlerKey]) WHERE [MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [marketingintel].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101001749_UnifyMarketingIntelInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [marketingintel].[InboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [AttemptCount], [LeaseUntilUtc]) WHERE [Status] < 3');
END;

IF NOT EXISTS (
    SELECT * FROM [marketingintel].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101001749_UnifyMarketingIntelInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [marketingintel].[OutboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [EventKind], [LeaseUntilUtc], [AttemptCount], [ConfirmationAttemptCount]) WHERE [Status] IN (0,1,3,5)');
END;

IF NOT EXISTS (
    SELECT * FROM [marketingintel].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101001749_UnifyMarketingIntelInfrastructure'
)
BEGIN
    CREATE INDEX [IX_OutboxMessages_ProcessedOnUtc] ON [marketingintel].[OutboxMessages] ([ProcessedOnUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [marketingintel].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101001749_UnifyMarketingIntelInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc] ON [marketingintel].[OutboxMessages] ([Status], [NextAttemptAtUtc], [OccurredOnUtc]) WHERE [Status] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [marketingintel].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20270101001749_UnifyMarketingIntelInfrastructure'
)
BEGIN
    INSERT INTO [marketingintel].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20270101001749_UnifyMarketingIntelInfrastructure', N'10.0.11');
END;

COMMIT;
GO
