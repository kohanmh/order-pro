-- Read-only. Run against a quiesced migration candidate. Output contains identifiers, never bodies, keys or fingerprints.
SET NOCOUNT ON;

SELECT N'InboxMessages' AS SourceTable, Id AS RowId, MessageId, COALESCE(EventId, Id) AS EventId,
       HandlerKey, Type AS Contract,
       CASE WHEN Status IS NOT NULL THEN CONCAT(N'Unified:', Status)
            WHEN DeadLetteredAtUtc IS NOT NULL THEN N'LegacyDeadLetter'
            WHEN Error IS NOT NULL THEN N'LegacyFailed'
            WHEN ProcessedOnUtc IS NOT NULL THEN N'LegacyProcessed'
            ELSE N'LegacyPending' END AS Disposition
FROM customers.InboxMessages
UNION ALL
SELECT N'OutboxMessages', Id, CASE WHEN Status IS NOT NULL THEN Id END, COALESCE(EventId, Id), NULL, Type,
       CASE WHEN Status IS NOT NULL THEN CONCAT(N'Unified:', Status)
            WHEN DeadLetteredAtUtc IS NOT NULL THEN N'LegacyDeadLetter'
            WHEN Error IS NOT NULL THEN N'LegacyFailed'
            WHEN ProcessedOnUtc IS NOT NULL THEN N'LegacyProcessed'
            ELSE N'LegacyPendingDomainEvent' END
FROM customers.OutboxMessages
ORDER BY SourceTable, Disposition, RowId;

SELECT N'InboxMessageConsumers' AS SourceTable, c.InboxMessageId AS LegacyEventId, c.Name AS LegacyHandlerName,
       CASE c.Name
           WHEN N'UserRegisteredIntegrationEventHandler' THEN N'customers.user-registered'
           WHEN N'CustomerMobileConfirmedIntegrationEventHandler' THEN N'customers.mobile-confirmed'
       END AS CandidateHandlerKey,
       CASE WHEN m.Id IS NULL THEN N'OrphanHandlerReceipt'
            WHEN c.Name NOT IN (N'UserRegisteredIntegrationEventHandler', N'CustomerMobileConfirmedIntegrationEventHandler')
                 THEN N'UnknownHandler'
            WHEN (c.Name = N'UserRegisteredIntegrationEventHandler' AND m.Type <> N'UserRegisteredIntegrationEvent')
              OR (c.Name = N'CustomerMobileConfirmedIntegrationEventHandler' AND m.Type <> N'CustomerMobileConfirmedIntegrationEvent')
                 THEN N'HandlerContractMismatch'
            WHEN m.ProcessedOnUtc IS NULL OR m.Error IS NOT NULL OR m.DeadLetteredAtUtc IS NOT NULL
                 THEN N'ParentStateRequiresReview'
            ELSE N'ProcessedHandlerReceiptWithoutOriginalTransportId' END AS Disposition
FROM customers.InboxMessageConsumers c
LEFT JOIN customers.InboxMessages m ON m.Id = c.InboxMessageId
UNION ALL
SELECT N'OutboxMessageConsumers', c.OutboxMessageId, c.Name, NULL,
       CASE WHEN m.Id IS NULL THEN N'OrphanHandlerReceipt' ELSE N'HistoricalDomainHandlerReceipt' END
FROM customers.OutboxMessageConsumers c
LEFT JOIN customers.OutboxMessages m ON m.Id = c.OutboxMessageId;

SELECT Id AS MessageId, Contract, Destination,
       CASE WHEN DeliveredAt IS NOT NULL AND FailedAt IS NOT NULL THEN N'ConflictingTerminalTimestamps'
            WHEN DeliveredAt IS NOT NULL THEN N'Delivered'
            WHEN FailedAt IS NOT NULL THEN N'DeadLetter'
            WHEN LeaseUntil > SYSUTCDATETIME() THEN N'Leased'
            WHEN Failure IS NOT NULL OR Attempts > 0 THEN N'RetryOrInterrupted'
            ELSE N'Pending' END AS Disposition,
       Attempts, EnqueuedAt, AvailableAt, DeliveredAt, FailedAt
FROM customers.ModuleOutboxMessages;

SELECT Id AS NativeInboxRowId, MessageId, ConsumerId, LastSequenceNumber, ReceiveCount,
       CASE WHEN Delivered IS NOT NULL AND Consumed IS NULL THEN N'ConflictingCheckpoint'
            WHEN Delivered IS NOT NULL THEN N'Delivered'
            WHEN Consumed IS NOT NULL THEN N'ConsumedWithDeliveryUnresolved'
            ELSE N'ConsumptionUnresolved' END AS Disposition
FROM customers.InboxState;
SELECT OutboxId, LastSequenceNumber, Created, Delivered,
       CASE WHEN Delivered IS NOT NULL THEN N'Delivered' ELSE N'DeliveryUnresolved' END AS Disposition
FROM customers.OutboxState;
SELECT SequenceNumber, MessageId, InboxMessageId, InboxConsumerId, OutboxId, EnqueueTime, SentTime, ExpirationTime,
       N'ReconcileWithCheckpointAndBroker' AS Disposition
FROM customers.OutboxMessage;

-- Match the whitespace characters used by .NET String.Trim for idempotency keys.
DECLARE @whitespace nvarchar(25) = NCHAR(9)+NCHAR(10)+NCHAR(11)+NCHAR(12)+NCHAR(13)+NCHAR(32)+NCHAR(133)+NCHAR(160)+NCHAR(5760)
    +NCHAR(8192)+NCHAR(8193)+NCHAR(8194)+NCHAR(8195)+NCHAR(8196)+NCHAR(8197)+NCHAR(8198)+NCHAR(8199)
    +NCHAR(8200)+NCHAR(8201)+NCHAR(8202)+NCHAR(8232)+NCHAR(8233)+NCHAR(8239)+NCHAR(8287)+NCHAR(12288);
;WITH receipts AS (
    SELECT Id, ResourceId, Fingerprint, CreatedAt, TRIM(@whitespace FROM [Key]) AS NormalizedKey,
           COUNT_BIG(*) OVER (PARTITION BY TRIM(@whitespace FROM [Key])) AS KeyCount
    FROM customers.CustomerMutationReceipts
)
SELECT r.Id AS LegacyReceiptId, r.ResourceId, i.Id AS TargetReceiptId, keyed.Id AS TargetKeyOwnerId,
       CASE WHEN r.NormalizedKey = N'' THEN N'EmptyKey'
            WHEN r.KeyCount > 1 THEN N'AmbiguousNormalizedKey'
            WHEN r.Id = '00000000-0000-0000-0000-000000000000'
              OR r.ResourceId = '00000000-0000-0000-0000-000000000000'
              OR CONVERT(varbinary(128), CONVERT(nvarchar(64), CONVERT(varchar(64), r.Fingerprint)))
                 <> CONVERT(varbinary(128), r.Fingerprint) THEN N'UnrepresentableReceipt'
            WHEN i.Id = r.Id AND i.OperationName = N'customers-mutation' AND i.ScopeKey = N'module'
             AND CONVERT(varbinary(320), i.IdempotencyKey) = CONVERT(varbinary(320), k.NormalizedKey)
             AND CONVERT(varbinary(128), CONVERT(nvarchar(64), i.Fingerprint)) = CONVERT(varbinary(128), r.Fingerprint)
             AND i.ResourceId = r.ResourceId AND i.CreatedAtUtc = r.CreatedAt AND i.CompletedAtUtc = r.CreatedAt
             AND i.ResultVersion = 1 AND i.Result IS NULL AND i.ExpiresAtUtc IS NULL THEN N'Equivalent'
            WHEN i.Id IS NOT NULL THEN N'TargetIdMismatch'
            WHEN keyed.Id IS NOT NULL THEN N'TargetKeyConflict'
            ELSE N'EligibleForBackfill' END AS Disposition
FROM receipts r
CROSS APPLY (SELECT r.NormalizedKey) k
LEFT JOIN customers.IdempotencyRecords i ON i.Id = r.Id
LEFT JOIN customers.IdempotencyRecords keyed ON keyed.OperationName = N'customers-mutation'
    AND keyed.ScopeKey = N'module' AND keyed.IdempotencyKey = r.NormalizedKey
ORDER BY r.Id;
