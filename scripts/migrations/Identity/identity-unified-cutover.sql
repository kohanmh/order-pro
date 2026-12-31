BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    IF EXISTS (SELECT 1 FROM [identity].[OutboxMessages] WITH (TABLOCKX, HOLDLOCK)
               WHERE ProcessedOnUtc IS NULL OR DeadLetteredAtUtc IS NOT NULL)
        THROW 51501, 'Drain and reconcile all legacy Identity outbox work before cutover.', 1;
    IF EXISTS (SELECT 1 FROM [identity].[InboxMessages] WITH (TABLOCKX, HOLDLOCK)
               WHERE ProcessedOnUtc IS NULL OR DeadLetteredAtUtc IS NOT NULL)
        THROW 51502, 'Drain and reconcile all legacy Identity inbox work before cutover.', 1;
    IF SCHEMA_ID(N'identity_messaging_archive') IS NULL
        EXEC(N'CREATE SCHEMA [identity_messaging_archive]');
    SELECT Id INTO [identity_messaging_archive].[OutboxCutoverIds] FROM [identity].[OutboxMessages];
    SELECT Id INTO [identity_messaging_archive].[InboxCutoverIds] FROM [identity].[InboxMessages];
    ALTER SCHEMA [identity_messaging_archive] TRANSFER [identity].[OutboxMessageConsumers];
    ALTER SCHEMA [identity_messaging_archive] TRANSFER [identity].[InboxMessageConsumers];
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'OccurredOnUtc');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [identity].[OutboxMessages] ADD DEFAULT (SYSUTCDATETIME()) FOR [OccurredOnUtc];
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [CausationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [ConfirmationAttemptCount] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [ConfirmationMode] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [ConfirmationTimeout] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [ConfirmedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [ContractVersion] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [CorrelationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [Destination] nvarchar(1024) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [EventId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [EventKind] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [Headers] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [LeaseId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [LeaseUntilUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [PublishedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [RoutingKey] nvarchar(255) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [SourceModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [Status] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[OutboxMessages] ADD [TargetModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[InboxMessages]') AND [c].[name] = N'OccurredOnUtc');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [identity].[InboxMessages] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [identity].[InboxMessages] ADD DEFAULT (SYSUTCDATETIME()) FOR [OccurredOnUtc];
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[InboxMessages] ADD [CausationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[InboxMessages] ADD [ContractVersion] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[InboxMessages] ADD [CorrelationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[InboxMessages] ADD [EventId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[InboxMessages] ADD [HandlerKey] nvarchar(160) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[InboxMessages] ADD [LeaseId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[InboxMessages] ADD [LeaseUntilUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[InboxMessages] ADD [MessageId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[InboxMessages] ADD [PayloadHash] varchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[InboxMessages] ADD [SourceModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    ALTER TABLE [identity].[InboxMessages] ADD [Status] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    CREATE TABLE [identity].[IdempotencyRecords] (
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
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    UPDATE [identity].[OutboxMessages]
    SET EventId=Id, EventKind=0, SourceModule=N'identity', Status=2;
    UPDATE [identity].[InboxMessages]
    SET EventId=Id, MessageId=Id, SourceModule=N'legacy', HandlerKey=N'identity.legacy', Status=3;
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [identity].[OutboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [EventKind], [LeaseUntilUtc], [AttemptCount], [ConfirmationAttemptCount]) WHERE [Status] IN (0,1,3,5)');
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc] ON [identity].[OutboxMessages] ([Status], [NextAttemptAtUtc], [OccurredOnUtc]) WHERE [Status] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InboxMessages_MessageId_HandlerKey] ON [identity].[InboxMessages] ([MessageId], [HandlerKey]) WHERE [MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [identity].[InboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [AttemptCount], [LeaseUntilUtc]) WHERE [Status] < 3');
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_IdempotencyRecords_ExpiresAtUtc] ON [identity].[IdempotencyRecords] ([ExpiresAtUtc]) WHERE [ExpiresAtUtc] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey] ON [identity].[IdempotencyRecords] ([OperationName], [ScopeKey], [IdempotencyKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    INSERT INTO [identity].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261231163642_UnifyIdentityInfrastructure', N'10.0.11');
END;

COMMIT;
GO
