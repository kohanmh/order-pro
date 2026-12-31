BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    IF EXISTS (SELECT 1 FROM finance.OutboxMessages WITH (TABLOCKX, HOLDLOCK)
               WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
        THROW 51301, 'Drain or reconcile pending Finance outbox messages before cutover.', 1;
    IF EXISTS (SELECT 1 FROM finance.InboxMessages WITH (TABLOCKX, HOLDLOCK)
               WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
        THROW 51302, 'Drain or reconcile pending Finance inbox messages before cutover.', 1;
    IF EXISTS (SELECT Operation, IdempotencyKey FROM finance.FinanceMutationReceipts WITH (TABLOCKX, HOLDLOCK)
               GROUP BY Operation, IdempotencyKey HAVING COUNT_BIG(*) > 1)
        THROW 51303, 'Reconcile ambiguous Finance receipt identities before cutover.', 1;
    IF EXISTS (SELECT 1 FROM finance.FinanceMutationReceipts
               WHERE Operation NOT IN (N'void_invoice', N'void_credit_note', N'issue_credit_note')
                 OR LEN(LTRIM(RTRIM(IdempotencyKey)))=0
                 OR DATALENGTH(IdempotencyKey)<>DATALENGTH(LTRIM(RTRIM(IdempotencyKey)))
                 OR LEN(Fingerprint)<>64 OR Fingerprint COLLATE Latin1_General_100_BIN2 LIKE N'%[^0-9a-f]%'
                 OR ResourceId='00000000-0000-0000-0000-000000000000')
        THROW 51304, 'Reconcile unsupported Finance receipt evidence before cutover.', 1;
    IF SCHEMA_ID(N'finance_messaging_archive') IS NULL
        EXEC(N'CREATE SCHEMA [finance_messaging_archive]');
    SELECT Id, Type INTO finance_messaging_archive.InboxCutoverIds FROM finance.InboxMessages;
    SELECT Id INTO finance_messaging_archive.OutboxCutoverIds FROM finance.OutboxMessages;
    ALTER SCHEMA finance_messaging_archive TRANSFER finance.OutboxMessageConsumers;
    ALTER SCHEMA finance_messaging_archive TRANSFER finance.InboxMessageConsumers;
    ALTER SCHEMA finance_messaging_archive TRANSFER finance.FinanceMutationReceipts;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[finance].[OutboxMessages]') AND [c].[name] = N'OccurredOnUtc');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [finance].[OutboxMessages] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [finance].[OutboxMessages] ADD DEFAULT (SYSUTCDATETIME()) FOR [OccurredOnUtc];
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [CausationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [ConfirmationAttemptCount] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [ConfirmationMode] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [ConfirmationTimeout] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [ConfirmedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [ContractVersion] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [CorrelationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [Destination] nvarchar(1024) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [EventId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [EventKind] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [Headers] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [LeaseId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [LeaseUntilUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [PublishedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [RoutingKey] nvarchar(255) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [SourceModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [Status] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[OutboxMessages] ADD [TargetModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[finance].[InboxMessages]') AND [c].[name] = N'OccurredOnUtc');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [finance].[InboxMessages] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [finance].[InboxMessages] ADD DEFAULT (SYSUTCDATETIME()) FOR [OccurredOnUtc];
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[InboxMessages] ADD [CausationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[InboxMessages] ADD [ContractVersion] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[InboxMessages] ADD [CorrelationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[InboxMessages] ADD [EventId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[InboxMessages] ADD [HandlerKey] nvarchar(160) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[InboxMessages] ADD [LeaseId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[InboxMessages] ADD [LeaseUntilUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[InboxMessages] ADD [MessageId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[InboxMessages] ADD [PayloadHash] varchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[InboxMessages] ADD [SourceModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    ALTER TABLE [finance].[InboxMessages] ADD [Status] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    CREATE TABLE [finance].[IdempotencyRecords] (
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
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    EXEC sys.sp_executesql N'
        INSERT INTO finance.IdempotencyRecords
            (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResourceId, Result, ResultVersion, CreatedAtUtc, CompletedAtUtc, ExpiresAtUtc)
        SELECT Id, Operation, N''global'', IdempotencyKey, Fingerprint, ResourceId, NULL, 1, CreatedAtUtc, CreatedAtUtc, NULL
        FROM finance_messaging_archive.FinanceMutationReceipts;

        IF EXISTS (SELECT 1 FROM finance.InboxMessages
                   WHERE Type=N''InvoiceIssuanceRequestedIntegrationEvent''
                     AND ISNULL(TRY_CONVERT(uniqueidentifier,
                       JSON_VALUE(CASE WHEN ISJSON(Content)=1 THEN Content ELSE N''{}'' END, N''$.Id'')),
                       CONVERT(uniqueidentifier, N''00000000-0000-0000-0000-000000000000'')) <> Id)
            THROW 51305, ''Reconcile legacy Finance invoice inbox EventId values before cutover.'', 1;

        UPDATE inbox
        SET MessageId=inbox.Id, EventId=inbox.Id, SourceModule=N''ordering'',
            HandlerKey=N''finance.invoice-issuance-requested'',
            Type=N''urn:message:OrderPro.Modules.Finance.IntegrationEvents:InvoiceIssuanceRequestedIntegrationEvent'',
            Status=CASE WHEN EXISTS (SELECT 1 FROM finance_messaging_archive.InboxMessageConsumers c
                WHERE c.InboxMessageId=inbox.Id AND c.Name=N''InvoiceIssuanceRequestedIntegrationEventHandler'') THEN 3
              WHEN inbox.DeadLetteredAtUtc IS NOT NULL OR inbox.Error IS NOT NULL THEN 4 ELSE 3 END
        FROM finance.InboxMessages inbox WHERE inbox.Type=N''InvoiceIssuanceRequestedIntegrationEvent'';
    ';
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [finance].[OutboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [EventKind], [LeaseUntilUtc], [AttemptCount], [ConfirmationAttemptCount]) WHERE [Status] IN (0,1,3,5)');
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc] ON [finance].[OutboxMessages] ([Status], [NextAttemptAtUtc], [OccurredOnUtc]) WHERE [Status] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InboxMessages_MessageId_HandlerKey] ON [finance].[InboxMessages] ([MessageId], [HandlerKey]) WHERE [MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [finance].[InboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [AttemptCount], [LeaseUntilUtc]) WHERE [Status] < 3');
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_IdempotencyRecords_ExpiresAtUtc] ON [finance].[IdempotencyRecords] ([ExpiresAtUtc]) WHERE [ExpiresAtUtc] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    CREATE UNIQUE INDEX [IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey] ON [finance].[IdempotencyRecords] ([OperationName], [ScopeKey], [IdempotencyKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [finance].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231052000_UnifyFinanceInfrastructure'
)
BEGIN
    INSERT INTO [finance].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261231052000_UnifyFinanceInfrastructure', N'10.0.11');
END;

COMMIT;
GO
