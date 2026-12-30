-- Preflight for stepped-discount unification. Read-only.
SET NOCOUNT ON;

SELECT N'DiscountTiers missing new columns' AS CheckName,
       CASE WHEN COL_LENGTH(N'engagement.DiscountTiers', N'MinQuantity') IS NULL THEN 1 ELSE 0 END AS MissingMinQuantity;

SELECT d.Id, d.Code, d.Category, d.IsActive
FROM engagement.Discounts AS d
WHERE d.Category = N'Combo';

SELECT t.DiscountId, t.Id AS TierId, t.TierOrder, t.CalculationBasis, t.ThresholdFrom, t.ThresholdTo
FROM engagement.DiscountTiers AS t
WHERE t.CalculationBasis IS NULL
   OR t.CalculationBasis NOT IN (N'Unit', N'Piece', N'Carton', N'Amount', N'Rial', N'None');

SELECT t.DiscountId, t.TierOrder, COUNT(*) AS DuplicateOrders
FROM engagement.DiscountTiers AS t
GROUP BY t.DiscountId, t.TierOrder
HAVING COUNT(*) > 1;

SELECT p.DiscountTierId, p.ProductId, COUNT(*) AS DuplicateProducts
FROM engagement.DiscountTierProducts AS p
GROUP BY p.DiscountTierId, p.ProductId
HAVING COUNT(*) > 1;

SELECT t.Id, t.DiscountId, t.MinDistinctProducts, t.MaxDistinctProducts
FROM engagement.DiscountTiers AS t
WHERE (t.MinDistinctProducts IS NOT NULL AND t.MinDistinctProducts <= 0)
   OR (t.MaxDistinctProducts IS NOT NULL AND t.MaxDistinctProducts <= 0)
   OR (t.MinDistinctProducts IS NOT NULL AND t.MaxDistinctProducts IS NOT NULL AND t.MinDistinctProducts > t.MaxDistinctProducts);
