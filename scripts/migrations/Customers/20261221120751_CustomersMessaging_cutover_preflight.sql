-- Read-only. Run on the reviewed Customers candidate before archival. No payloads or fingerprints are emitted.
SET NOCOUNT ON;

DECLARE @now datetime2(7) = SYSUTCDATETIME();
DECLARE @legacyCount int = (SELECT COUNT(*) FROM sys.tables
    WHERE schema_id = SCHEMA_ID(N'customers') AND name IN
        (N'InboxMessageConsumers', N'OutboxMessageConsumers', N'ModuleOutboxMessages', N'InboxState',
         N'OutboxState', N'OutboxMessage', N'CustomerMutationReceipts'));
DECLARE @archiveCount int = (SELECT COUNT(*) FROM sys.tables
    WHERE schema_id = SCHEMA_ID(N'customers_messaging_archive') AND name IN
        (N'InboxMessageConsumers', N'OutboxMessageConsumers', N'ModuleOutboxMessages', N'InboxState',
         N'OutboxState', N'OutboxMessage', N'CustomerMutationReceipts'));

SELECT DB_NAME() AS CandidateDatabase, @now AS SqlUtc, @legacyCount AS ActiveCompatibilityTables, @archiveCount AS ArchivedTables,
       CASE WHEN @legacyCount = 7 AND @archiveCount = 0 THEN N'BeforeArchive'
            WHEN @legacyCount = 0 AND @archiveCount = 7 THEN N'AfterArchive'
            ELSE N'InconsistentCompatibilityCatalog' END AS Phase;

IF OBJECT_ID(N'customers.IdempotencyRecords', N'U') IS NULL
    THROW 51010, 'The candidate does not have all unified messaging staging migrations.', 1;

SELECT N'InboxMessages' AS SourceTable, Id, MessageId, EventId, HandlerKey, Status, AttemptCount, LeaseUntilUtc,
       CASE WHEN LeaseUntilUtc > @now THEN N'ActiveLease'
            WHEN Status = 4 OR DeadLetteredAtUtc IS NOT NULL THEN N'DeadLetter'
            WHEN Error IS NOT NULL OR Status = 2 THEN N'FailedOrRetry'
            ELSE N'PendingOrInterrupted' END AS Finding
FROM customers.InboxMessages
WHERE Status IN (0,1,2,4) OR LeaseUntilUtc > @now
   OR (Status IS NULL AND (ProcessedOnUtc IS NULL OR Error IS NOT NULL OR DeadLetteredAtUtc IS NOT NULL));

SELECT N'OutboxMessages' AS SourceTable, Id, EventId, EventKind, TargetModule, Status, AttemptCount,
       ConfirmationAttemptCount, LeaseUntilUtc,
       CASE WHEN LeaseUntilUtc > @now THEN N'ActiveLease'
            WHEN Status = 6 OR DeadLetteredAtUtc IS NOT NULL THEN N'DeadLetter'
            WHEN Status = 3 THEN N'AwaitingConfirmation'
            WHEN Error IS NOT NULL OR Status = 5 THEN N'FailedOrRetry'
            ELSE N'PendingOrInterrupted' END AS Finding
FROM customers.OutboxMessages
WHERE Status IN (0,1,3,5,6) OR LeaseUntilUtc > @now
   OR (Status IS NULL AND (ProcessedOnUtc IS NULL OR Error IS NOT NULL OR DeadLetteredAtUtc IS NOT NULL));

SELECT N'InboxMessages' AS SourceTable, Id, N'InconsistentUnifiedInbox' AS Finding
FROM customers.InboxMessages
WHERE Status IS NOT NULL AND (
    Status NOT BETWEEN 0 AND 4 OR MessageId IS NULL OR EventId IS NULL OR HandlerKey IS NULL
    OR (Status = 1 AND (LeaseId IS NULL OR LeaseUntilUtc IS NULL))
    OR (Status <> 1 AND (LeaseId IS NOT NULL OR LeaseUntilUtc IS NOT NULL))
    OR (Status = 3 AND ProcessedOnUtc IS NULL)
    OR (Status = 4 AND DeadLetteredAtUtc IS NULL))
UNION ALL
SELECT N'OutboxMessages', Id, N'InconsistentUnifiedOutbox'
FROM customers.OutboxMessages
WHERE Status IS NOT NULL AND (
    Status NOT BETWEEN 0 AND 6 OR EventId IS NULL OR EventKind IS NULL
    OR (Status = 1 AND (LeaseId IS NULL OR LeaseUntilUtc IS NULL))
    OR (Status <> 1 AND (LeaseId IS NOT NULL OR LeaseUntilUtc IS NOT NULL))
    OR (Status = 3 AND (ISNULL(ConfirmationMode,0) <> 1 OR TargetModule IS NULL OR NextAttemptAtUtc IS NULL))
    OR (Status = 4 AND ConfirmedAtUtc IS NULL)
    OR (Status = 6 AND DeadLetteredAtUtc IS NULL));

IF @legacyCount = 7 AND @archiveCount = 0
BEGIN
    SELECT Id, Contract, Attempts, LeaseUntil, DeliveredAt, FailedAt,
           CASE WHEN LeaseUntil > @now THEN N'ActiveLease'
                WHEN DeliveredAt IS NOT NULL AND FailedAt IS NOT NULL THEN N'InconsistentTerminalState'
                WHEN FailedAt IS NOT NULL THEN N'DeadLetter'
                WHEN Failure IS NOT NULL OR Attempts > 0 THEN N'FailedOrInterrupted'
                ELSE N'Pending' END AS Finding
    FROM customers.ModuleOutboxMessages
    WHERE DeliveredAt IS NULL OR FailedAt IS NOT NULL OR LeaseUntil > @now;

    SELECT c.InboxMessageId AS EventId, c.Name AS LegacyHandler,
           CASE WHEN m.Id IS NULL THEN N'OrphanReceipt'
                WHEN c.Name = N'UserRegisteredIntegrationEventHandler' AND m.Type = N'UserRegisteredIntegrationEvent'
                    THEN N'MissingHistoricalTransportId'
                WHEN c.Name = N'CustomerMobileConfirmedIntegrationEventHandler' AND m.Type = N'CustomerMobileConfirmedIntegrationEvent'
                    THEN N'MissingHistoricalTransportId'
                ELSE N'UnmappedHandlerOrContract' END AS Finding
    FROM customers.InboxMessageConsumers c
    LEFT JOIN customers.InboxMessages m ON m.Id=c.InboxMessageId;
    SELECT OutboxMessageId AS EventId, Name AS LegacyHandler, N'ReviewHistoricalDomainHandler' AS Finding
    FROM customers.OutboxMessageConsumers;

    SELECT Id AS NativeRowId, MessageId, ConsumerId, LastSequenceNumber, Consumed, Delivered
    FROM customers.InboxState WHERE Consumed IS NULL OR Delivered IS NULL;
    SELECT OutboxId, LastSequenceNumber, Created, Delivered
    FROM customers.OutboxState WHERE Delivered IS NULL;
    SELECT SequenceNumber, MessageId, OutboxId, InboxMessageId, InboxConsumerId
    FROM customers.OutboxMessage;

    -- The same whitespace set and key grouping as the guarded backfill.
    DECLARE @whitespace nvarchar(25) = NCHAR(9)+NCHAR(10)+NCHAR(11)+NCHAR(12)+NCHAR(13)+NCHAR(32)+NCHAR(133)+NCHAR(160)+NCHAR(5760)
        +NCHAR(8192)+NCHAR(8193)+NCHAR(8194)+NCHAR(8195)+NCHAR(8196)+NCHAR(8197)+NCHAR(8198)+NCHAR(8199)
        +NCHAR(8200)+NCHAR(8201)+NCHAR(8202)+NCHAR(8232)+NCHAR(8233)+NCHAR(8239)+NCHAR(8287)+NCHAR(12288);
    ;WITH receipts AS (
        SELECT Id, ResourceId, Fingerprint, CreatedAt, TRIM(@whitespace FROM [Key]) AS NormalizedKey,
               COUNT_BIG(*) OVER(PARTITION BY TRIM(@whitespace FROM [Key])) AS KeyCount
        FROM customers.CustomerMutationReceipts
    )
    SELECT r.Id AS LegacyReceiptId, r.ResourceId, i.Id AS TargetId,
           CASE WHEN r.NormalizedKey = N'' OR r.KeyCount > 1 THEN N'AmbiguousNormalizedKey'
                WHEN i.Id IS NULL THEN N'MissingTargetReceipt' ELSE N'NonEquivalentReceipt' END AS Finding
    FROM receipts r
    LEFT JOIN customers.IdempotencyRecords i ON i.Id=r.Id
    WHERE r.NormalizedKey = N'' OR r.KeyCount > 1 OR i.Id IS NULL
       OR r.Id = '00000000-0000-0000-0000-000000000000'
       OR r.ResourceId = '00000000-0000-0000-0000-000000000000'
       OR i.ResourceId IS NULL OR i.ResourceId <> r.ResourceId OR i.OperationName <> N'customers-mutation' OR i.ScopeKey <> N'module'
       OR CONVERT(varbinary(320), i.IdempotencyKey) <> CONVERT(varbinary(320), r.NormalizedKey)
       OR CONVERT(varbinary(128), CONVERT(nvarchar(64), i.Fingerprint)) <> CONVERT(varbinary(128), r.Fingerprint)
       OR i.CreatedAtUtc <> r.CreatedAt OR i.CompletedAtUtc IS NULL OR i.CompletedAtUtc <> r.CreatedAt
       OR i.ResultVersion <> 1 OR i.Result IS NOT NULL OR i.ExpiresAtUtc IS NOT NULL;
END;
