-- Operational review only. Never run at application startup or as an automatic migration step.
-- Stop compatibility writers, drain/reconcile broker and database backlogs, disable ReadLegacyReceipts on all replicas.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF ISNULL(TRY_CONVERT(int, SESSION_CONTEXT(N'ApproveCustomersMessagingArchive')), 0) <> 1
    THROW 51000, 'Explicit session approval is required for Customers messaging archival.', 1;

-- Match the whitespace characters used by .NET String.Trim for idempotency keys.
DECLARE @whitespace nvarchar(25) = NCHAR(9)+NCHAR(10)+NCHAR(11)+NCHAR(12)+NCHAR(13)+NCHAR(32)+NCHAR(133)+NCHAR(160)+NCHAR(5760)
    +NCHAR(8192)+NCHAR(8193)+NCHAR(8194)+NCHAR(8195)+NCHAR(8196)+NCHAR(8197)+NCHAR(8198)+NCHAR(8199)
    +NCHAR(8200)+NCHAR(8201)+NCHAR(8202)+NCHAR(8232)+NCHAR(8233)+NCHAR(8239)+NCHAR(8287)+NCHAR(12288);
BEGIN TRANSACTION;
DECLARE @activeCompatibilityTables int, @archivedCompatibilityTables int;
SELECT @activeCompatibilityTables = COUNT(CASE WHEN schema_id = SCHEMA_ID(N'customers') THEN 1 END),
       @archivedCompatibilityTables = COUNT(CASE WHEN schema_id = SCHEMA_ID(N'customers_messaging_archive') THEN 1 END)
FROM sys.tables
WHERE name IN (N'InboxMessageConsumers', N'OutboxMessageConsumers', N'ModuleOutboxMessages',
               N'OutboxMessage', N'InboxState', N'OutboxState', N'CustomerMutationReceipts');

IF @activeCompatibilityTables = 0 AND @archivedCompatibilityTables = 7
BEGIN
    COMMIT;
    RETURN;
END;
IF @activeCompatibilityTables <> 7 OR @archivedCompatibilityTables <> 0
    THROW 51005, 'Expected all seven compatibility tables in the same migration phase.', 1;
IF NOT EXISTS (SELECT 1 FROM customers.__EFMigrationsHistory WHERE MigrationId = N'20261221120751_IndexUnifiedOutboxClaim')
    THROW 51001, 'Apply and verify all Customers unified messaging migrations first.', 1;

IF EXISTS (SELECT 1 FROM customers.ModuleOutboxMessages WITH (HOLDLOCK)
           WHERE (DeliveredAt IS NULL AND FailedAt IS NULL) OR (DeliveredAt IS NOT NULL AND FailedAt IS NOT NULL))
    OR EXISTS (SELECT 1 FROM customers.InboxMessages WITH (HOLDLOCK)
               WHERE Status IS NULL AND ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
    OR EXISTS (SELECT 1 FROM customers.InboxState WITH (HOLDLOCK) WHERE Consumed IS NULL OR Delivered IS NULL)
    OR EXISTS (SELECT 1 FROM customers.OutboxState WITH (HOLDLOCK) WHERE Delivered IS NULL)
    OR EXISTS (SELECT 1 FROM customers.OutboxMessage WITH (HOLDLOCK))
    OR EXISTS (
        SELECT 1 FROM (
            SELECT Id, [Key], Fingerprint, ResourceId, CreatedAt,
                   COUNT_BIG(*) OVER (PARTITION BY TRIM(@whitespace FROM [Key])) AS KeyCount
            FROM customers.CustomerMutationReceipts WITH (HOLDLOCK)
        ) r
        CROSS APPLY (VALUES (TRIM(@whitespace FROM r.[Key]))) k(NormalizedKey)
        WHERE r.KeyCount > 1 OR k.NormalizedKey = N''
           OR r.Id = '00000000-0000-0000-0000-000000000000'
           OR r.ResourceId = '00000000-0000-0000-0000-000000000000'
           OR NOT EXISTS (
               SELECT 1 FROM customers.IdempotencyRecords i WITH (HOLDLOCK) WHERE i.Id = r.Id AND i.OperationName = N'customers-mutation' AND i.ScopeKey = N'module'
             AND CONVERT(varbinary(320), i.IdempotencyKey) = CONVERT(varbinary(320), k.NormalizedKey)
             AND CONVERT(varbinary(128), CONVERT(nvarchar(64), i.Fingerprint)) = CONVERT(varbinary(128), r.Fingerprint)
             AND i.ResourceId = r.ResourceId AND i.CreatedAtUtc = r.CreatedAt AND i.CompletedAtUtc = r.CreatedAt
             AND i.ResultVersion = 1 AND i.Result IS NULL AND i.ExpiresAtUtc IS NULL
           )
    )
    THROW 51002, 'Reconcile unresolved compatibility messages and receipts before archival.', 1;

-- Old Domain Events stay in place, with their original state. They must never be picked up by unified workers.
IF EXISTS (SELECT 1 FROM customers.OutboxMessages WITH (HOLDLOCK)
           WHERE Status IS NULL AND ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
    AND ISNULL(TRY_CONVERT(int, SESSION_CONTEXT(N'ApproveCustomersDormantDomainHistory')), 0) <> 1
    THROW 51004, 'Review dormant Customers Domain Events before accepting them as inert history.', 1;

IF SCHEMA_ID(N'customers_messaging_archive') IS NULL
    EXEC(N'CREATE SCHEMA [customers_messaging_archive]');
ALTER SCHEMA customers_messaging_archive TRANSFER customers.InboxMessageConsumers;
ALTER SCHEMA customers_messaging_archive TRANSFER customers.OutboxMessageConsumers;
ALTER SCHEMA customers_messaging_archive TRANSFER customers.ModuleOutboxMessages;
ALTER SCHEMA customers_messaging_archive TRANSFER customers.OutboxMessage;
ALTER SCHEMA customers_messaging_archive TRANSFER customers.InboxState;
ALTER SCHEMA customers_messaging_archive TRANSFER customers.OutboxState;
ALTER SCHEMA customers_messaging_archive TRANSFER customers.CustomerMutationReceipts;
COMMIT;
