BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    IF OBJECT_ID(N'notification.OutboxMessages', N'U') IS NOT NULL
        THROW 51401, 'Reconcile unexpected legacy Notification outbox schema before cutover.', 1;
    IF EXISTS (SELECT 1 FROM notification.InboxMessages WITH (TABLOCKX, HOLDLOCK)
               WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
        THROW 51402, 'Drain pending legacy Notification inbox messages before cutover.', 1;
    IF EXISTS (SELECT 1 FROM notification.InboxMessages
               WHERE Type=N'OrderPlacedNotificationRequestedIntegrationEvent'
               AND (TRY_CONVERT(uniqueidentifier, JSON_VALUE(CASE WHEN ISJSON(Content)=1 THEN Content ELSE N'{}' END,N'$.Id')) IS NULL
                    OR TRY_CONVERT(uniqueidentifier, JSON_VALUE(CASE WHEN ISJSON(Content)=1 THEN Content ELSE N'{}' END,N'$.Id')) <> Id))
        THROW 51403, 'Reconcile invalid legacy Notification event IDs before cutover.', 1;
    IF SCHEMA_ID(N'notification_messaging_archive') IS NULL
        EXEC(N'CREATE SCHEMA [notification_messaging_archive]');
    SELECT Id, Type INTO notification_messaging_archive.InboxCutoverIds FROM notification.InboxMessages;
    ALTER SCHEMA notification_messaging_archive TRANSFER notification.InboxMessageConsumers;
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[notification].[InboxMessages]') AND [c].[name] = N'OccurredOnUtc');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [notification].[InboxMessages] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [notification].[InboxMessages] ADD DEFAULT (SYSUTCDATETIME()) FOR [OccurredOnUtc];
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    ALTER TABLE [notification].[InboxMessages] ADD [CausationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    ALTER TABLE [notification].[InboxMessages] ADD [ContractVersion] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    ALTER TABLE [notification].[InboxMessages] ADD [CorrelationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    ALTER TABLE [notification].[InboxMessages] ADD [EventId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    ALTER TABLE [notification].[InboxMessages] ADD [HandlerKey] nvarchar(160) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    ALTER TABLE [notification].[InboxMessages] ADD [LeaseId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    ALTER TABLE [notification].[InboxMessages] ADD [LeaseUntilUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    ALTER TABLE [notification].[InboxMessages] ADD [MessageId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    ALTER TABLE [notification].[InboxMessages] ADD [PayloadHash] varchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    ALTER TABLE [notification].[InboxMessages] ADD [SourceModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    ALTER TABLE [notification].[InboxMessages] ADD [Status] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    CREATE TABLE [notification].[IdempotencyRecords] (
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
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    CREATE TABLE [notification].[OutboxMessages] (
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
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    EXEC sys.sp_executesql N'
        UPDATE inbox
        SET MessageId=inbox.Id, EventId=inbox.Id, SourceModule=N''ordering'',
            HandlerKey=N''notification.order-placed'',
            Type=N''urn:message:OrderPro.Modules.Notification.IntegrationEvents:OrderPlacedNotificationRequestedIntegrationEvent'',
            Status=CASE WHEN EXISTS (SELECT 1 FROM notification_messaging_archive.InboxMessageConsumers c
                WHERE c.InboxMessageId=inbox.Id AND c.Name=N''OrderPlacedNotificationRequestedIntegrationEventHandler'') THEN 3
                WHEN inbox.DeadLetteredAtUtc IS NOT NULL OR inbox.Error IS NOT NULL THEN 4 ELSE 3 END
        FROM notification.InboxMessages inbox WHERE inbox.Type=N''OrderPlacedNotificationRequestedIntegrationEvent'';
    ';
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InboxMessages_MessageId_HandlerKey] ON [notification].[InboxMessages] ([MessageId], [HandlerKey]) WHERE [MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [notification].[InboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [AttemptCount], [LeaseUntilUtc]) WHERE [Status] < 3');
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_IdempotencyRecords_ExpiresAtUtc] ON [notification].[IdempotencyRecords] ([ExpiresAtUtc]) WHERE [ExpiresAtUtc] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey] ON [notification].[IdempotencyRecords] ([OperationName], [ScopeKey], [IdempotencyKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [notification].[OutboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [EventKind], [LeaseUntilUtc], [AttemptCount], [ConfirmationAttemptCount]) WHERE [Status] IN (0,1,3,5)');
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    CREATE INDEX [IX_OutboxMessages_ProcessedOnUtc] ON [notification].[OutboxMessages] ([ProcessedOnUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc] ON [notification].[OutboxMessages] ([Status], [NextAttemptAtUtc], [OccurredOnUtc]) WHERE [Status] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [notification].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231145226_UnifyNotificationInfrastructure'
)
BEGIN
    INSERT INTO [notification].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261231145226_UnifyNotificationInfrastructure', N'10.0.11');
END;

COMMIT;
GO
