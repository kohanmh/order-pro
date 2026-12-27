-- Controlled cleanup of experimental volume discounts only.
-- Default mode is preview: no rows are deleted.
--
-- Usage:
--   Preview (default):  @Preview = 1, @Confirm = 0
--   Delete:             @Preview = 0, @Confirm = 1, @AllowEnvironment = N'TEST'
--
-- Never run this script on Stage or Production.
-- Catalog products, customers, stores, and unrelated order history stay untouched.
-- Financial usage/reservation rows block deletion until a separate policy exists.

SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Preview bit = 1;
DECLARE @Confirm bit = 0;
DECLARE @AllowEnvironment nvarchar(20) = N'TEST';

IF @AllowEnvironment NOT IN (N'TEST', N'LOCAL')
BEGIN
    THROW 50001, N'This cleanup may run only on an isolated TEST or LOCAL database.', 1;
END;

IF OBJECT_ID(N'tempdb..#VolumeDiscounts') IS NOT NULL
    DROP TABLE #VolumeDiscounts;

SELECT d.Id
INTO #VolumeDiscounts
FROM [engagement].[Discounts] AS d
WHERE d.Category = N'Volume';

DECLARE @DiscountCount int = (SELECT COUNT(*) FROM #VolumeDiscounts);
DECLARE @TierCount int = (
    SELECT COUNT(*)
    FROM [engagement].[DiscountTiers] AS t
    INNER JOIN #VolumeDiscounts AS v ON v.Id = t.DiscountId);
DECLARE @TierProductCount int = (
    SELECT COUNT(*)
    FROM [engagement].[DiscountTierProducts] AS p
    INNER JOIN [engagement].[DiscountTiers] AS t ON t.Id = p.DiscountTierId
    INNER JOIN #VolumeDiscounts AS v ON v.Id = t.DiscountId);
DECLARE @GiftOptionCount int = (
    SELECT COUNT(*)
    FROM [engagement].[DiscountTierGiftOptions] AS o
    INNER JOIN [engagement].[DiscountTiers] AS t ON t.Id = o.TierId
    INNER JOIN #VolumeDiscounts AS v ON v.Id = t.DiscountId);
DECLARE @GiftItemCount int = (
    SELECT COUNT(*)
    FROM [engagement].[DiscountTierGiftOptionItems] AS i
    INNER JOIN [engagement].[DiscountTierGiftOptions] AS o ON o.Id = i.OptionId
    INNER JOIN [engagement].[DiscountTiers] AS t ON t.Id = o.TierId
    INNER JOIN #VolumeDiscounts AS v ON v.Id = t.DiscountId);
DECLARE @UsageCount int = (
    SELECT COUNT(*)
    FROM [engagement].[DiscountUsages] AS u
    INNER JOIN #VolumeDiscounts AS v ON v.Id = u.DiscountId);
DECLARE @ReservationCount int = (
    SELECT COUNT(*)
    FROM [engagement].[DiscountReservationEntries] AS e
    INNER JOIN #VolumeDiscounts AS v ON v.Id = e.DiscountId);
DECLARE @OrderItemDiscountCount int = (
    SELECT COUNT(*)
    FROM [engagement].[OrderItemDiscounts] AS o
    INNER JOIN #VolumeDiscounts AS v ON v.Id = o.DiscountId);

SELECT
    @DiscountCount AS VolumeDiscountCount,
    @TierCount AS TierCount,
    @TierProductCount AS TierProductCount,
    @GiftOptionCount AS GiftOptionCount,
    @GiftItemCount AS GiftItemCount,
    @UsageCount AS UsageCount,
    @ReservationCount AS ReservationEntryCount,
    @OrderItemDiscountCount AS OrderItemDiscountCount,
    @Preview AS Preview,
    @Confirm AS Confirm;

IF @UsageCount > 0 OR @ReservationCount > 0 OR @OrderItemDiscountCount > 0
BEGIN
    THROW 50002, N'Volume discounts still have usage, reservation, or order-item rows. Deletion is blocked.', 1;
END;

IF @Preview = 1 OR @Confirm <> 1
BEGIN
    PRINT N'Preview only. No volume discount rows were deleted.';
    RETURN;
END;

BEGIN TRANSACTION;

DELETE i
FROM [engagement].[DiscountTierGiftOptionItems] AS i
INNER JOIN [engagement].[DiscountTierGiftOptions] AS o ON o.Id = i.OptionId
INNER JOIN [engagement].[DiscountTiers] AS t ON t.Id = o.TierId
INNER JOIN #VolumeDiscounts AS v ON v.Id = t.DiscountId;

DELETE o
FROM [engagement].[DiscountTierGiftOptions] AS o
INNER JOIN [engagement].[DiscountTiers] AS t ON t.Id = o.TierId
INNER JOIN #VolumeDiscounts AS v ON v.Id = t.DiscountId;

DELETE p
FROM [engagement].[DiscountTierProducts] AS p
INNER JOIN [engagement].[DiscountTiers] AS t ON t.Id = p.DiscountTierId
INNER JOIN #VolumeDiscounts AS v ON v.Id = t.DiscountId;

DELETE t
FROM [engagement].[DiscountTiers] AS t
INNER JOIN #VolumeDiscounts AS v ON v.Id = t.DiscountId;

DELETE p
FROM [engagement].[DiscountProducts] AS p
INNER JOIN #VolumeDiscounts AS v ON v.Id = p.DiscountId;

DELETE c
FROM [engagement].[DiscountCatalogCategories] AS c
INNER JOIN #VolumeDiscounts AS v ON v.Id = c.DiscountId;

DELETE c
FROM [engagement].[DiscountCustomers] AS c
INNER JOIN #VolumeDiscounts AS v ON v.Id = c.DiscountId;

DELETE c
FROM [engagement].[DiscountCustomerCategories] AS c
INNER JOIN #VolumeDiscounts AS v ON v.Id = c.DiscountId;

DELETE c
FROM [engagement].[DiscountStoreCategories] AS c
INNER JOIN #VolumeDiscounts AS v ON v.Id = c.DiscountId;

DELETE c
FROM [engagement].[DiscountVendors] AS c
INNER JOIN #VolumeDiscounts AS v ON v.Id = c.DiscountId;

DELETE d
FROM [engagement].[Discounts] AS d
INNER JOIN #VolumeDiscounts AS v ON v.Id = d.Id;

COMMIT TRANSACTION;
