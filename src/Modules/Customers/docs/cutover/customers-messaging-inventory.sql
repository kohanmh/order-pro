-- Read-only inventory. Set both expected values from the authorized target record.
SET NOCOUNT ON;

DECLARE @ExpectedServer sysname = NULL;
DECLARE @ExpectedDatabase sysname = NULL;
DECLARE @ActualServer sysname = CONVERT(sysname, SERVERPROPERTY(N'ServerName'));
DECLARE @ActualDatabase sysname = DB_NAME();

IF @ExpectedServer IS NULL OR @ExpectedDatabase IS NULL
   OR @ActualServer IS NULL OR @ActualServer COLLATE Latin1_General_100_BIN2 <> @ExpectedServer COLLATE Latin1_General_100_BIN2
   OR @ActualDatabase COLLATE Latin1_General_100_BIN2 <> @ExpectedDatabase COLLATE Latin1_General_100_BIN2
   OR @ActualDatabase IN (N'master', N'model', N'tempdb', N'msdb')
    THROW 51011, 'BLOCKER: The connected server or database does not match the approved Customers target.', 1;

IF SCHEMA_ID(N'customers') IS NULL OR OBJECT_ID(N'customers.__EFMigrationsHistory', N'U') IS NULL
    THROW 51012, 'BLOCKER: The Customers schema or its EF migration history is missing or not visible.', 1;

SELECT @ActualServer AS SqlInstance, @ActualDatabase AS DatabaseName, N'customers' AS ModuleSchema,
       CONVERT(nvarchar(128), SERVERPROPERTY(N'ProductVersion')) AS ProductVersion, SYSUTCDATETIME() AS ObservedUtc;

SELECT MigrationId, ProductVersion FROM customers.__EFMigrationsHistory ORDER BY MigrationId;

;WITH expected AS (
    SELECT * FROM (VALUES
        (N'InboxMessages', 1), (N'OutboxMessages', 1), (N'IdempotencyRecords', 1),
        (N'InboxMessageConsumers', 0), (N'OutboxMessageConsumers', 0), (N'ModuleOutboxMessages', 0),
        (N'InboxState', 0), (N'OutboxState', 0), (N'OutboxMessage', 0), (N'CustomerMutationReceipts', 0)
    ) AS entry(TableName, IsUnified)
), catalog AS (
    SELECT e.TableName, e.IsUnified, active.object_id AS ActiveId, archive.object_id AS ArchiveId
    FROM expected e
    LEFT JOIN sys.tables active ON active.schema_id=SCHEMA_ID(N'customers') AND active.name=e.TableName
    LEFT JOIN sys.tables archive ON archive.schema_id=SCHEMA_ID(N'customers_messaging_archive') AND archive.name=e.TableName
)
SELECT c.TableName, c.IsUnified,
       CONVERT(bit, CASE WHEN c.ActiveId IS NULL THEN 0 ELSE 1 END) AS HasActiveMapping,
       CONVERT(bit, CASE WHEN c.ArchiveId IS NULL THEN 0 ELSE 1 END) AS Archived,
       activeRows.EstimatedRows AS EstimatedActiveRows, archiveRows.EstimatedRows AS EstimatedArchivedRows,
       CASE WHEN c.ActiveId IS NOT NULL AND c.ArchiveId IS NOT NULL THEN N'BLOCKER'
            WHEN c.IsUnified=1 AND c.ActiveId IS NULL AND c.TableName<>N'IdempotencyRecords' THEN N'BLOCKER'
            WHEN c.IsUnified=1 AND c.ArchiveId IS NOT NULL THEN N'BLOCKER'
            WHEN c.ActiveId IS NULL AND c.ArchiveId IS NULL THEN N'REQUIRES RECONCILIATION'
            ELSE N'SAFE' END AS CatalogFinding
FROM catalog c
OUTER APPLY (SELECT SUM(p.rows) AS EstimatedRows FROM sys.partitions p WHERE p.object_id=c.ActiveId AND p.index_id IN (0,1)) activeRows
OUTER APPLY (SELECT SUM(p.rows) AS EstimatedRows FROM sys.partitions p WHERE p.object_id=c.ArchiveId AND p.index_id IN (0,1)) archiveRows
ORDER BY c.IsUnified DESC, c.TableName;

-- SAFE applies only to table placement. Run the detailed preflight and verify broker/replica state before Go.
