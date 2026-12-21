-- Operator step after stopping legacy writes. Safe to repeat. No message is staged or replayed.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF ISNULL(TRY_CONVERT(int, SESSION_CONTEXT(N'ApproveCustomersReceiptBackfill')), 0) <> 1
    THROW 51003, 'Explicit session approval is required for Customers receipt backfill.', 1;
IF NOT EXISTS (SELECT 1 FROM customers.__EFMigrationsHistory WHERE MigrationId = N'20261221092500_StageUnifiedCustomersMessaging')
    THROW 51001, 'Apply and verify the Customers staging migration first.', 1;

-- Match the whitespace characters used by .NET String.Trim for idempotency keys.
DECLARE @whitespace nvarchar(25) = NCHAR(9)+NCHAR(10)+NCHAR(11)+NCHAR(12)+NCHAR(13)+NCHAR(32)+NCHAR(133)+NCHAR(160)+NCHAR(5760)
    +NCHAR(8192)+NCHAR(8193)+NCHAR(8194)+NCHAR(8195)+NCHAR(8196)+NCHAR(8197)+NCHAR(8198)+NCHAR(8199)
    +NCHAR(8200)+NCHAR(8201)+NCHAR(8202)+NCHAR(8232)+NCHAR(8233)+NCHAR(8239)+NCHAR(8287)+NCHAR(12288);
BEGIN TRANSACTION;
;WITH receipts AS (
    SELECT Id, ResourceId, Fingerprint, CreatedAt, TRIM(@whitespace FROM [Key]) AS NormalizedKey,
           COUNT_BIG(*) OVER (PARTITION BY TRIM(@whitespace FROM [Key])) AS KeyCount
    FROM customers.CustomerMutationReceipts WITH (HOLDLOCK)
)
INSERT INTO customers.IdempotencyRecords
    (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResourceId, ResultVersion, CreatedAtUtc, CompletedAtUtc)
OUTPUT inserted.Id AS ReconciledReceiptId, inserted.ResourceId
SELECT r.Id, N'customers-mutation', N'module', r.NormalizedKey, r.Fingerprint, r.ResourceId, 1, r.CreatedAt, r.CreatedAt
FROM receipts r
WHERE r.NormalizedKey <> N'' AND r.KeyCount = 1
    AND r.Id <> '00000000-0000-0000-0000-000000000000'
    AND r.ResourceId <> '00000000-0000-0000-0000-000000000000'
    AND CONVERT(varbinary(128), CONVERT(nvarchar(64), CONVERT(varchar(64), r.Fingerprint))) = CONVERT(varbinary(128), r.Fingerprint)
    AND NOT EXISTS (SELECT 1 FROM customers.IdempotencyRecords i WITH (UPDLOCK, HOLDLOCK) WHERE i.Id = r.Id)
    AND NOT EXISTS (SELECT 1 FROM customers.IdempotencyRecords i WITH (UPDLOCK, HOLDLOCK)
                    WHERE i.OperationName = N'customers-mutation' AND i.ScopeKey = N'module' AND i.IdempotencyKey = r.NormalizedKey);
COMMIT;
