BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    IF EXISTS (SELECT 1 FROM catalog.OutboxMessages WITH (TABLOCKX, HOLDLOCK)
               WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
        THROW 51201, 'Drain or reconcile pending legacy Catalog outbox messages before cutover.', 1;

    IF EXISTS (SELECT 1 FROM catalog.InboxMessages WITH (TABLOCKX, HOLDLOCK)
               WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL
                 AND Type NOT IN (N'VendorProductCreatedIntegrationEvent', N'VendorProductUpdatedIntegrationEvent',
                                  N'VendorProductArchivedIntegrationEvent'))
        THROW 51202, 'Reconcile unrouted legacy Catalog inbox messages before cutover.', 1;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[catalog].[OutboxMessages]') AND [c].[name] = N'OccurredOnUtc');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [catalog].[OutboxMessages] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [catalog].[OutboxMessages] ADD DEFAULT (SYSUTCDATETIME()) FOR [OccurredOnUtc];
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [CausationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [ConfirmationAttemptCount] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [ConfirmationMode] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [ConfirmationTimeout] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [ConfirmedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [ContractVersion] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [CorrelationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [Destination] nvarchar(1024) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [EventId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [EventKind] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [Headers] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [LeaseId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [LeaseUntilUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [PublishedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [RoutingKey] nvarchar(255) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [SourceModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [Status] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[OutboxMessages] ADD [TargetModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[catalog].[InboxMessages]') AND [c].[name] = N'OccurredOnUtc');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [catalog].[InboxMessages] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [catalog].[InboxMessages] ADD DEFAULT (SYSUTCDATETIME()) FOR [OccurredOnUtc];
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[InboxMessages] ADD [CausationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[InboxMessages] ADD [ContractVersion] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[InboxMessages] ADD [CorrelationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[InboxMessages] ADD [EventId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[InboxMessages] ADD [HandlerKey] nvarchar(160) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[InboxMessages] ADD [LeaseId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[InboxMessages] ADD [LeaseUntilUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[InboxMessages] ADD [MessageId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[InboxMessages] ADD [PayloadHash] varchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[InboxMessages] ADD [SourceModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    ALTER TABLE [catalog].[InboxMessages] ADD [Status] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    EXEC sys.sp_executesql N'
        IF EXISTS (
            SELECT 1 FROM catalog.InboxMessages inbox
            CROSS APPLY (VALUES (TRY_CONVERT(uniqueidentifier,
                JSON_VALUE(CASE WHEN ISJSON(inbox.Content) = 1 THEN inbox.Content ELSE N''{}'' END, ''$.Id''))))
                payload(EventId)
            WHERE inbox.Type IN (N''VendorProductCreatedIntegrationEvent'', N''VendorProductUpdatedIntegrationEvent'',
                                 N''VendorProductArchivedIntegrationEvent'')
              AND (payload.EventId IS NULL OR payload.EventId <> inbox.Id)
        )
            THROW 51203, ''Reconcile invalid legacy Catalog inbox payloads before cutover.'', 1;

        UPDATE inbox
        SET MessageId = inbox.Id,
            EventId = inbox.Id,
            HandlerKey = route.HandlerKey,
            SourceModule = N''pricing'',
            Type = N''urn:message:OrderPro.Modules.Pricing.IntegrationEvents:'' + route.EventType,
            Status = CASE WHEN receipt.InboxMessageId IS NOT NULL THEN 3
                          WHEN inbox.DeadLetteredAtUtc IS NOT NULL THEN 4
                          WHEN inbox.ProcessedOnUtc IS NOT NULL AND inbox.Error IS NOT NULL THEN 4
                          WHEN inbox.ProcessedOnUtc IS NOT NULL THEN 3
                          WHEN inbox.NextAttemptAtUtc IS NOT NULL THEN 2
                          ELSE 0 END,
            ProcessedOnUtc = CASE WHEN receipt.InboxMessageId IS NOT NULL
                                 THEN COALESCE(inbox.ProcessedOnUtc, inbox.OccurredOnUtc)
                                 ELSE inbox.ProcessedOnUtc END,
            DeadLetteredAtUtc = CASE WHEN receipt.InboxMessageId IS NULL AND inbox.Error IS NOT NULL
                                   THEN COALESCE(inbox.DeadLetteredAtUtc, inbox.ProcessedOnUtc)
                                   ELSE inbox.DeadLetteredAtUtc END
        FROM catalog.InboxMessages inbox
        JOIN (VALUES
            (N''VendorProductCreatedIntegrationEvent'', N''catalog.vendor-product-created''),
            (N''VendorProductUpdatedIntegrationEvent'', N''catalog.vendor-product-updated''),
            (N''VendorProductArchivedIntegrationEvent'', N''catalog.vendor-product-archived'')
        ) route(EventType, HandlerKey) ON route.EventType = inbox.Type
        LEFT JOIN catalog.InboxMessageConsumers receipt
            ON receipt.InboxMessageId = inbox.Id AND receipt.Name = route.EventType + N''Handler'';
        ';

    IF SCHEMA_ID(N'catalog_messaging_archive') IS NULL
        EXEC(N'CREATE SCHEMA [catalog_messaging_archive]');
    ALTER SCHEMA catalog_messaging_archive TRANSFER catalog.InboxMessageConsumers;
    ALTER SCHEMA catalog_messaging_archive TRANSFER catalog.OutboxMessageConsumers;
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    CREATE TABLE [catalog].[IdempotencyRecords] (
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
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [catalog].[OutboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [EventKind], [LeaseUntilUtc], [AttemptCount], [ConfirmationAttemptCount]) WHERE [Status] IN (0,1,3,5)');
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc] ON [catalog].[OutboxMessages] ([Status], [NextAttemptAtUtc], [OccurredOnUtc]) WHERE [Status] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InboxMessages_MessageId_HandlerKey] ON [catalog].[InboxMessages] ([MessageId], [HandlerKey]) WHERE [MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [catalog].[InboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [AttemptCount], [LeaseUntilUtc]) WHERE [Status] < 3');
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_IdempotencyRecords_ExpiresAtUtc] ON [catalog].[IdempotencyRecords] ([ExpiresAtUtc]) WHERE [ExpiresAtUtc] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    CREATE UNIQUE INDEX [IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey] ON [catalog].[IdempotencyRecords] ([OperationName], [ScopeKey], [IdempotencyKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [catalog].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229122739_UnifyCatalogMessaging'
)
BEGIN
    INSERT INTO [catalog].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261229122739_UnifyCatalogMessaging', N'10.0.11');
END;

COMMIT;
GO
