using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Engagement.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class AddDiscountTargetingIndexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountProducts_DiscountId_ProductId' AND object_id = OBJECT_ID(N'[engagement].[DiscountProducts]'))
                CREATE NONCLUSTERED INDEX [IX_DiscountProducts_DiscountId_ProductId] ON [engagement].[DiscountProducts] ([DiscountId], [ProductId]);
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountProducts_ProductId_DiscountId' AND object_id = OBJECT_ID(N'[engagement].[DiscountProducts]'))
                CREATE NONCLUSTERED INDEX [IX_DiscountProducts_ProductId_DiscountId] ON [engagement].[DiscountProducts] ([ProductId], [DiscountId]);
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountVendors_DiscountId_VendorId' AND object_id = OBJECT_ID(N'[engagement].[DiscountVendors]'))
                CREATE NONCLUSTERED INDEX [IX_DiscountVendors_DiscountId_VendorId] ON [engagement].[DiscountVendors] ([DiscountId], [VendorId]);
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountVendors_VendorId_DiscountId' AND object_id = OBJECT_ID(N'[engagement].[DiscountVendors]'))
                CREATE NONCLUSTERED INDEX [IX_DiscountVendors_VendorId_DiscountId] ON [engagement].[DiscountVendors] ([VendorId], [DiscountId]);
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountCatalogCategories_DiscountId_CategoryId' AND object_id = OBJECT_ID(N'[engagement].[DiscountCatalogCategories]'))
                CREATE NONCLUSTERED INDEX [IX_DiscountCatalogCategories_DiscountId_CategoryId] ON [engagement].[DiscountCatalogCategories] ([DiscountId], [CategoryId]);
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountCustomerCategories_DiscountId_CustomerCategoryId' AND object_id = OBJECT_ID(N'[engagement].[DiscountCustomerCategories]'))
                CREATE NONCLUSTERED INDEX [IX_DiscountCustomerCategories_DiscountId_CustomerCategoryId] ON [engagement].[DiscountCustomerCategories] ([DiscountId], [CustomerCategoryId]);
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountStoreCategories_DiscountId_StoreCategoryId' AND object_id = OBJECT_ID(N'[engagement].[DiscountStoreCategories]'))
                CREATE NONCLUSTERED INDEX [IX_DiscountStoreCategories_DiscountId_StoreCategoryId] ON [engagement].[DiscountStoreCategories] ([DiscountId], [StoreCategoryId]);
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DiscountTiers_DiscountId_ThresholdFrom' AND object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
                CREATE NONCLUSTERED INDEX [IX_DiscountTiers_DiscountId_ThresholdFrom] ON [engagement].[DiscountTiers] ([DiscountId], [ThresholdFrom]);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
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
            """);
    }
}
