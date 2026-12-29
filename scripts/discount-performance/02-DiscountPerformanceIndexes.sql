-- Creates targeting indexes only. Never creates indexes on DiscountCustomers.
-- Idempotent: skips indexes that already exist.
-- Do not run automatically on API startup.
-- Shared Stage/Production requires explicit approval.

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountProducts_DiscountId_ProductId' AND object_id = OBJECT_ID(N'[engagement].[DiscountProducts]'))
    CREATE NONCLUSTERED INDEX [IX_DiscountProducts_DiscountId_ProductId]
        ON [engagement].[DiscountProducts] ([DiscountId], [ProductId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountProducts_ProductId_DiscountId' AND object_id = OBJECT_ID(N'[engagement].[DiscountProducts]'))
    CREATE NONCLUSTERED INDEX [IX_DiscountProducts_ProductId_DiscountId]
        ON [engagement].[DiscountProducts] ([ProductId], [DiscountId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountVendors_DiscountId_VendorId' AND object_id = OBJECT_ID(N'[engagement].[DiscountVendors]'))
    CREATE NONCLUSTERED INDEX [IX_DiscountVendors_DiscountId_VendorId]
        ON [engagement].[DiscountVendors] ([DiscountId], [VendorId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountVendors_VendorId_DiscountId' AND object_id = OBJECT_ID(N'[engagement].[DiscountVendors]'))
    CREATE NONCLUSTERED INDEX [IX_DiscountVendors_VendorId_DiscountId]
        ON [engagement].[DiscountVendors] ([VendorId], [DiscountId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountCatalogCategories_DiscountId_CategoryId' AND object_id = OBJECT_ID(N'[engagement].[DiscountCatalogCategories]'))
    CREATE NONCLUSTERED INDEX [IX_DiscountCatalogCategories_DiscountId_CategoryId]
        ON [engagement].[DiscountCatalogCategories] ([DiscountId], [CategoryId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountCustomerCategories_DiscountId_CustomerCategoryId' AND object_id = OBJECT_ID(N'[engagement].[DiscountCustomerCategories]'))
    CREATE NONCLUSTERED INDEX [IX_DiscountCustomerCategories_DiscountId_CustomerCategoryId]
        ON [engagement].[DiscountCustomerCategories] ([DiscountId], [CustomerCategoryId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountStoreCategories_DiscountId_StoreCategoryId' AND object_id = OBJECT_ID(N'[engagement].[DiscountStoreCategories]'))
    CREATE NONCLUSTERED INDEX [IX_DiscountStoreCategories_DiscountId_StoreCategoryId]
        ON [engagement].[DiscountStoreCategories] ([DiscountId], [StoreCategoryId]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountTiers_DiscountId_ThresholdFrom' AND object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
    CREATE NONCLUSTERED INDEX [IX_DiscountTiers_DiscountId_ThresholdFrom]
        ON [engagement].[DiscountTiers] ([DiscountId], [ThresholdFrom]);
