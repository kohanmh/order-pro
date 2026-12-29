-- Wipe every row in the engagement discount tables.
-- This replaces the DELETE statements that were removed from
-- 20261227073940_MoveVolumeRulesToIndependentTiers.
--
-- SQL Server refuses TRUNCATE while any FOREIGN KEY still references the table,
-- even when the referencing table is already empty. This script drops those
-- constraints, truncates, then recreates the same constraints.
--
-- TRUNCATE clears the whole table. It is not limited to Category = Volume.
-- OrderItemDiscounts and DiscountUsages also hold promotion-linked rows;
-- those rows are removed with the rest of each table.
--
-- Catalog products, customers, stores, orders, promotions, and ordering tables
-- are not truncated. FK_DiscountUsages_Promotions_PromotionId stays in place.
--
-- Run only on an isolated database. Do not run on shared Stage or Production
-- without separate permission.

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

DECLARE @HasDiscountCustomersFk bit =
    CASE WHEN OBJECT_ID(N'[engagement].[FK_DiscountCustomers_Discounts_DiscountId]', N'F') IS NOT NULL THEN 1 ELSE 0 END;

IF OBJECT_ID(N'[engagement].[FK_OrderItemDiscounts_DiscountUsages_DiscountUsageId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[OrderItemDiscounts] DROP CONSTRAINT [FK_OrderItemDiscounts_DiscountUsages_DiscountUsageId];

IF OBJECT_ID(N'[engagement].[FK_OrderItemDiscounts_Discounts_DiscountId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[OrderItemDiscounts] DROP CONSTRAINT [FK_OrderItemDiscounts_Discounts_DiscountId];

IF OBJECT_ID(N'[engagement].[FK_DiscountUsages_Discounts_DiscountId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[DiscountUsages] DROP CONSTRAINT [FK_DiscountUsages_Discounts_DiscountId];

IF OBJECT_ID(N'[engagement].[FK_DiscountReservationEntries_DiscountReservations_ReservationId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[DiscountReservationEntries] DROP CONSTRAINT [FK_DiscountReservationEntries_DiscountReservations_ReservationId];

IF OBJECT_ID(N'[engagement].[FK_DiscountReservationEntries_Discounts_DiscountId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[DiscountReservationEntries] DROP CONSTRAINT [FK_DiscountReservationEntries_Discounts_DiscountId];

IF OBJECT_ID(N'[engagement].[FK_DiscountTierGiftOptionItems_DiscountTierGiftOptions_OptionId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[DiscountTierGiftOptionItems] DROP CONSTRAINT [FK_DiscountTierGiftOptionItems_DiscountTierGiftOptions_OptionId];

IF OBJECT_ID(N'[engagement].[FK_DiscountTierGiftOptions_DiscountTiers_TierId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[DiscountTierGiftOptions] DROP CONSTRAINT [FK_DiscountTierGiftOptions_DiscountTiers_TierId];

IF OBJECT_ID(N'[engagement].[FK_DiscountTierProducts_DiscountTiers_DiscountTierId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[DiscountTierProducts] DROP CONSTRAINT [FK_DiscountTierProducts_DiscountTiers_DiscountTierId];

IF OBJECT_ID(N'[engagement].[FK_DiscountTiers_Discounts_DiscountId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [FK_DiscountTiers_Discounts_DiscountId];

IF OBJECT_ID(N'[engagement].[FK_DiscountProducts_Discounts_DiscountId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[DiscountProducts] DROP CONSTRAINT [FK_DiscountProducts_Discounts_DiscountId];

IF OBJECT_ID(N'[engagement].[FK_DiscountCatalogCategories_Discounts_DiscountId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[DiscountCatalogCategories] DROP CONSTRAINT [FK_DiscountCatalogCategories_Discounts_DiscountId];

IF OBJECT_ID(N'[engagement].[FK_DiscountCustomers_Discounts_DiscountId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[DiscountCustomers] DROP CONSTRAINT [FK_DiscountCustomers_Discounts_DiscountId];

IF OBJECT_ID(N'[engagement].[FK_DiscountCustomerCategories_Discounts_DiscountId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[DiscountCustomerCategories] DROP CONSTRAINT [FK_DiscountCustomerCategories_Discounts_DiscountId];

IF OBJECT_ID(N'[engagement].[FK_DiscountStoreCategories_Discounts_DiscountId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[DiscountStoreCategories] DROP CONSTRAINT [FK_DiscountStoreCategories_Discounts_DiscountId];

IF OBJECT_ID(N'[engagement].[FK_DiscountVendors_Discounts_DiscountId]', N'F') IS NOT NULL
    ALTER TABLE [engagement].[DiscountVendors] DROP CONSTRAINT [FK_DiscountVendors_Discounts_DiscountId];

IF OBJECT_ID(N'[engagement].[OrderItemDiscounts]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[OrderItemDiscounts];

IF OBJECT_ID(N'[engagement].[DiscountUsages]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[DiscountUsages];

IF OBJECT_ID(N'[engagement].[DiscountReservationEntries]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[DiscountReservationEntries];

IF OBJECT_ID(N'[engagement].[DiscountReservations]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[DiscountReservations];

IF OBJECT_ID(N'[engagement].[DiscountTierGiftOptionItems]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[DiscountTierGiftOptionItems];

IF OBJECT_ID(N'[engagement].[DiscountTierGiftOptions]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[DiscountTierGiftOptions];

IF OBJECT_ID(N'[engagement].[DiscountTierProducts]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[DiscountTierProducts];

IF OBJECT_ID(N'[engagement].[DiscountTiers]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[DiscountTiers];

IF OBJECT_ID(N'[engagement].[DiscountProducts]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[DiscountProducts];

IF OBJECT_ID(N'[engagement].[DiscountCatalogCategories]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[DiscountCatalogCategories];

IF OBJECT_ID(N'[engagement].[DiscountCustomers]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[DiscountCustomers];

IF OBJECT_ID(N'[engagement].[DiscountCustomerCategories]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[DiscountCustomerCategories];

IF OBJECT_ID(N'[engagement].[DiscountStoreCategories]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[DiscountStoreCategories];

IF OBJECT_ID(N'[engagement].[DiscountVendors]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[DiscountVendors];

IF OBJECT_ID(N'[engagement].[Discounts]', N'U') IS NOT NULL
    TRUNCATE TABLE [engagement].[Discounts];

IF OBJECT_ID(N'[engagement].[OrderItemDiscounts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[DiscountUsages]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_OrderItemDiscounts_DiscountUsages_DiscountUsageId]', N'F') IS NULL
    ALTER TABLE [engagement].[OrderItemDiscounts] WITH CHECK
        ADD CONSTRAINT [FK_OrderItemDiscounts_DiscountUsages_DiscountUsageId]
        FOREIGN KEY ([DiscountUsageId]) REFERENCES [engagement].[DiscountUsages] ([Id]);

IF OBJECT_ID(N'[engagement].[OrderItemDiscounts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[Discounts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_OrderItemDiscounts_Discounts_DiscountId]', N'F') IS NULL
    ALTER TABLE [engagement].[OrderItemDiscounts] WITH CHECK
        ADD CONSTRAINT [FK_OrderItemDiscounts_Discounts_DiscountId]
        FOREIGN KEY ([DiscountId]) REFERENCES [engagement].[Discounts] ([Id]);

IF OBJECT_ID(N'[engagement].[DiscountUsages]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[Discounts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_DiscountUsages_Discounts_DiscountId]', N'F') IS NULL
    ALTER TABLE [engagement].[DiscountUsages] WITH CHECK
        ADD CONSTRAINT [FK_DiscountUsages_Discounts_DiscountId]
        FOREIGN KEY ([DiscountId]) REFERENCES [engagement].[Discounts] ([Id]);

IF OBJECT_ID(N'[engagement].[DiscountReservationEntries]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[DiscountReservations]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_DiscountReservationEntries_DiscountReservations_ReservationId]', N'F') IS NULL
    ALTER TABLE [engagement].[DiscountReservationEntries] WITH CHECK
        ADD CONSTRAINT [FK_DiscountReservationEntries_DiscountReservations_ReservationId]
        FOREIGN KEY ([ReservationId]) REFERENCES [engagement].[DiscountReservations] ([Id]);

IF OBJECT_ID(N'[engagement].[DiscountReservationEntries]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[Discounts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_DiscountReservationEntries_Discounts_DiscountId]', N'F') IS NULL
    ALTER TABLE [engagement].[DiscountReservationEntries] WITH CHECK
        ADD CONSTRAINT [FK_DiscountReservationEntries_Discounts_DiscountId]
        FOREIGN KEY ([DiscountId]) REFERENCES [engagement].[Discounts] ([Id]);

IF OBJECT_ID(N'[engagement].[DiscountTierGiftOptionItems]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[DiscountTierGiftOptions]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_DiscountTierGiftOptionItems_DiscountTierGiftOptions_OptionId]', N'F') IS NULL
    ALTER TABLE [engagement].[DiscountTierGiftOptionItems] WITH CHECK
        ADD CONSTRAINT [FK_DiscountTierGiftOptionItems_DiscountTierGiftOptions_OptionId]
        FOREIGN KEY ([OptionId]) REFERENCES [engagement].[DiscountTierGiftOptions] ([Id]) ON DELETE CASCADE;

IF OBJECT_ID(N'[engagement].[DiscountTierGiftOptions]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[DiscountTiers]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_DiscountTierGiftOptions_DiscountTiers_TierId]', N'F') IS NULL
    ALTER TABLE [engagement].[DiscountTierGiftOptions] WITH CHECK
        ADD CONSTRAINT [FK_DiscountTierGiftOptions_DiscountTiers_TierId]
        FOREIGN KEY ([TierId]) REFERENCES [engagement].[DiscountTiers] ([Id]) ON DELETE CASCADE;

IF OBJECT_ID(N'[engagement].[DiscountTierProducts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[DiscountTiers]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_DiscountTierProducts_DiscountTiers_DiscountTierId]', N'F') IS NULL
    ALTER TABLE [engagement].[DiscountTierProducts] WITH CHECK
        ADD CONSTRAINT [FK_DiscountTierProducts_DiscountTiers_DiscountTierId]
        FOREIGN KEY ([DiscountTierId]) REFERENCES [engagement].[DiscountTiers] ([Id]) ON DELETE CASCADE;

IF OBJECT_ID(N'[engagement].[DiscountTiers]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[Discounts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_DiscountTiers_Discounts_DiscountId]', N'F') IS NULL
    ALTER TABLE [engagement].[DiscountTiers] WITH CHECK
        ADD CONSTRAINT [FK_DiscountTiers_Discounts_DiscountId]
        FOREIGN KEY ([DiscountId]) REFERENCES [engagement].[Discounts] ([Id]) ON DELETE CASCADE;

IF OBJECT_ID(N'[engagement].[DiscountProducts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[Discounts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_DiscountProducts_Discounts_DiscountId]', N'F') IS NULL
    ALTER TABLE [engagement].[DiscountProducts] WITH CHECK
        ADD CONSTRAINT [FK_DiscountProducts_Discounts_DiscountId]
        FOREIGN KEY ([DiscountId]) REFERENCES [engagement].[Discounts] ([Id]) ON DELETE CASCADE;

IF OBJECT_ID(N'[engagement].[DiscountCatalogCategories]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[Discounts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_DiscountCatalogCategories_Discounts_DiscountId]', N'F') IS NULL
    ALTER TABLE [engagement].[DiscountCatalogCategories] WITH CHECK
        ADD CONSTRAINT [FK_DiscountCatalogCategories_Discounts_DiscountId]
        FOREIGN KEY ([DiscountId]) REFERENCES [engagement].[Discounts] ([Id]) ON DELETE CASCADE;

-- Recreate DiscountCustomers FK only when it existed before the truncate.
IF @HasDiscountCustomersFk = 1
   AND OBJECT_ID(N'[engagement].[DiscountCustomers]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[Discounts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_DiscountCustomers_Discounts_DiscountId]', N'F') IS NULL
    ALTER TABLE [engagement].[DiscountCustomers] WITH CHECK
        ADD CONSTRAINT [FK_DiscountCustomers_Discounts_DiscountId]
        FOREIGN KEY ([DiscountId]) REFERENCES [engagement].[Discounts] ([Id]) ON DELETE CASCADE;

IF OBJECT_ID(N'[engagement].[DiscountCustomerCategories]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[Discounts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_DiscountCustomerCategories_Discounts_DiscountId]', N'F') IS NULL
    ALTER TABLE [engagement].[DiscountCustomerCategories] WITH CHECK
        ADD CONSTRAINT [FK_DiscountCustomerCategories_Discounts_DiscountId]
        FOREIGN KEY ([DiscountId]) REFERENCES [engagement].[Discounts] ([Id]) ON DELETE CASCADE;

IF OBJECT_ID(N'[engagement].[DiscountStoreCategories]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[Discounts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_DiscountStoreCategories_Discounts_DiscountId]', N'F') IS NULL
    ALTER TABLE [engagement].[DiscountStoreCategories] WITH CHECK
        ADD CONSTRAINT [FK_DiscountStoreCategories_Discounts_DiscountId]
        FOREIGN KEY ([DiscountId]) REFERENCES [engagement].[Discounts] ([Id]) ON DELETE CASCADE;

IF OBJECT_ID(N'[engagement].[DiscountVendors]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[Discounts]', N'U') IS NOT NULL
   AND OBJECT_ID(N'[engagement].[FK_DiscountVendors_Discounts_DiscountId]', N'F') IS NULL
    ALTER TABLE [engagement].[DiscountVendors] WITH CHECK
        ADD CONSTRAINT [FK_DiscountVendors_Discounts_DiscountId]
        FOREIGN KEY ([DiscountId]) REFERENCES [engagement].[Discounts] ([Id]) ON DELETE CASCADE;

COMMIT TRANSACTION;