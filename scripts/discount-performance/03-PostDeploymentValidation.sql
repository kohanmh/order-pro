SET NOCOUNT ON;

DECLARE @Missing int = 0;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountProducts_DiscountId_ProductId' AND object_id = OBJECT_ID(N'[engagement].[DiscountProducts]')) SET @Missing += 1;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountProducts_ProductId_DiscountId' AND object_id = OBJECT_ID(N'[engagement].[DiscountProducts]')) SET @Missing += 1;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountVendors_DiscountId_VendorId' AND object_id = OBJECT_ID(N'[engagement].[DiscountVendors]')) SET @Missing += 1;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountVendors_VendorId_DiscountId' AND object_id = OBJECT_ID(N'[engagement].[DiscountVendors]')) SET @Missing += 1;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountCatalogCategories_DiscountId_CategoryId' AND object_id = OBJECT_ID(N'[engagement].[DiscountCatalogCategories]')) SET @Missing += 1;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountCustomerCategories_DiscountId_CustomerCategoryId' AND object_id = OBJECT_ID(N'[engagement].[DiscountCustomerCategories]')) SET @Missing += 1;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountStoreCategories_DiscountId_StoreCategoryId' AND object_id = OBJECT_ID(N'[engagement].[DiscountStoreCategories]')) SET @Missing += 1;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountTiers_DiscountId_ThresholdFrom' AND object_id = OBJECT_ID(N'[engagement].[DiscountTiers]')) SET @Missing += 1;

SELECT
    OBJECT_NAME(i.object_id) AS TableName,
    i.name AS IndexName,
    i.type_desc
FROM sys.indexes AS i
WHERE i.name IN
(
    N'IX_DiscountProducts_DiscountId_ProductId',
    N'IX_DiscountProducts_ProductId_DiscountId',
    N'IX_DiscountVendors_DiscountId_VendorId',
    N'IX_DiscountVendors_VendorId_DiscountId',
    N'IX_DiscountCatalogCategories_DiscountId_CategoryId',
    N'IX_DiscountCustomerCategories_DiscountId_CustomerCategoryId',
    N'IX_DiscountStoreCategories_DiscountId_StoreCategoryId',
    N'IX_DiscountTiers_DiscountId_ThresholdFrom'
);

-- DiscountCustomers must not receive the forbidden composite indexes.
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
    RAISERROR(N'DiscountCustomers composite indexes must not be created.', 16, 1);
END;

IF @Missing > 0
BEGIN
    RAISERROR(N'One or more targeting indexes are missing.', 16, 1);
END;
