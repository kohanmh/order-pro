-- Read-only evaluation helpers for [engagement].[DiscountCustomers].
-- Do not create indexes from this script.
-- Do not run against Production.
-- Compare plans on an isolated representative database before any index change.

SET NOCOUNT ON;

SELECT
    @@VERSION AS SqlServerVersion,
    SERVERPROPERTY('Edition') AS Edition,
    SERVERPROPERTY('ProductVersion') AS ProductVersion;

SELECT
    SUM(p.rows) AS DiscountCustomersRows
FROM sys.tables AS t
INNER JOIN sys.schemas AS s ON s.schema_id = t.schema_id
INNER JOIN sys.partitions AS p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
WHERE s.name = N'engagement'
  AND t.name = N'DiscountCustomers';

SELECT
    i.name AS IndexName,
    i.type_desc AS IndexType,
    i.is_unique,
    i.is_primary_key
FROM sys.indexes AS i
WHERE i.object_id = OBJECT_ID(N'[engagement].[DiscountCustomers]')
ORDER BY i.index_id;

-- Current customer-scoped lookup used before candidate narrowing.
-- SELECT DISTINCT DiscountId
-- FROM [engagement].[DiscountCustomers]
-- WHERE CustomerId = @CustomerId;

-- Candidate-scoped replacement used by DiscountSchemeLoader:
-- SELECT DISTINCT dc.DiscountId
-- FROM [engagement].[DiscountCustomers] AS dc
-- WHERE dc.DiscountId IN (@Ids);
--
-- SELECT DISTINCT dc.DiscountId
-- FROM [engagement].[DiscountCustomers] AS dc
-- WHERE dc.CustomerId = @CustomerId
--   AND dc.DiscountId IN (@Ids);
--
-- A discount remains restricted when any DiscountCustomers row exists for
-- that DiscountId. Absence from a customer match must never be treated as public.

-- Optional isolated-lab index evaluation. Do not run on shared Stage/Production
-- without a separate DBA review of row counts, log growth, and import cost.
-- CREATE NONCLUSTERED INDEX IX_DiscountCustomers_CustomerId_DiscountId
-- ON [engagement].[DiscountCustomers] (CustomerId, DiscountId);
--
-- CREATE NONCLUSTERED INDEX IX_DiscountCustomers_DiscountId_CustomerId
-- ON [engagement].[DiscountCustomers] (DiscountId, CustomerId);
