-- Read-only checks before discount targeting index deployment.
-- Do not run index builds from application startup.
-- Do NOT create any index on [engagement].[DiscountCustomers].

SET NOCOUNT ON;

SELECT
    @@VERSION AS SqlServerVersion,
    SERVERPROPERTY('Edition') AS Edition,
    SERVERPROPERTY('ProductVersion') AS ProductVersion,
    SERVERPROPERTY('EngineEdition') AS EngineEdition;

SELECT
    s.name AS SchemaName,
    t.name AS TableName,
    SUM(p.rows) AS [RowCount]
FROM sys.tables AS t
INNER JOIN sys.schemas AS s ON s.schema_id = t.schema_id
INNER JOIN sys.partitions AS p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
WHERE s.name = N'engagement'
  AND t.name IN
  (
      N'Discounts',
      N'DiscountProducts',
      N'DiscountCatalogCategories',
      N'DiscountCustomerCategories',
      N'DiscountStoreCategories',
      N'DiscountVendors',
      N'DiscountTiers',
      N'DiscountCustomers'
  )
GROUP BY s.name, t.name
ORDER BY t.name;

SELECT
    OBJECT_SCHEMA_NAME(i.object_id) AS SchemaName,
    OBJECT_NAME(i.object_id) AS TableName,
    i.name AS IndexName,
    i.type_desc AS IndexType,
    i.is_unique,
    i.is_primary_key
FROM sys.indexes AS i
WHERE OBJECT_SCHEMA_NAME(i.object_id) = N'engagement'
  AND OBJECT_NAME(i.object_id) IN
  (
      N'DiscountProducts',
      N'DiscountCatalogCategories',
      N'DiscountCustomerCategories',
      N'DiscountStoreCategories',
      N'DiscountVendors',
      N'DiscountTiers',
      N'DiscountCustomers'
  )
ORDER BY TableName, IndexName;

-- Guard: DiscountCustomers indexes must remain unchanged by this deployment.
IF EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'[engagement].[DiscountCustomers]')
      AND name IN
      (
          N'IX_DiscountCustomers_DiscountId_CustomerId',
          N'IX_DiscountCustomers_CustomerId_DiscountId'
      )
)
BEGIN
    RAISERROR(N'Unexpected DiscountCustomers performance index is already present. Stop and review.', 16, 1);
END;
