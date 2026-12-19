-- Drops only the targeting indexes introduced by this change.
-- Does not touch DiscountCustomers, clustered columnstore, or original DiscountId indexes.

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountProducts_DiscountId_ProductId' AND object_id = OBJECT_ID(N'[engagement].[DiscountProducts]'))
    DROP INDEX [IX_DiscountProducts_DiscountId_ProductId] ON [engagement].[DiscountProducts];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountProducts_ProductId_DiscountId' AND object_id = OBJECT_ID(N'[engagement].[DiscountProducts]'))
    DROP INDEX [IX_DiscountProducts_ProductId_DiscountId] ON [engagement].[DiscountProducts];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountVendors_DiscountId_VendorId' AND object_id = OBJECT_ID(N'[engagement].[DiscountVendors]'))
    DROP INDEX [IX_DiscountVendors_DiscountId_VendorId] ON [engagement].[DiscountVendors];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountVendors_VendorId_DiscountId' AND object_id = OBJECT_ID(N'[engagement].[DiscountVendors]'))
    DROP INDEX [IX_DiscountVendors_VendorId_DiscountId] ON [engagement].[DiscountVendors];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountCatalogCategories_DiscountId_CategoryId' AND object_id = OBJECT_ID(N'[engagement].[DiscountCatalogCategories]'))
    DROP INDEX [IX_DiscountCatalogCategories_DiscountId_CategoryId] ON [engagement].[DiscountCatalogCategories];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountCustomerCategories_DiscountId_CustomerCategoryId' AND object_id = OBJECT_ID(N'[engagement].[DiscountCustomerCategories]'))
    DROP INDEX [IX_DiscountCustomerCategories_DiscountId_CustomerCategoryId] ON [engagement].[DiscountCustomerCategories];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountStoreCategories_DiscountId_StoreCategoryId' AND object_id = OBJECT_ID(N'[engagement].[DiscountStoreCategories]'))
    DROP INDEX [IX_DiscountStoreCategories_DiscountId_StoreCategoryId] ON [engagement].[DiscountStoreCategories];
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountTiers_DiscountId_ThresholdFrom' AND object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
    DROP INDEX [IX_DiscountTiers_DiscountId_ThresholdFrom] ON [engagement].[DiscountTiers];
