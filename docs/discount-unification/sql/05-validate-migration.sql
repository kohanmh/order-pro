SET NOCOUNT ON;

SELECT N'Volume tiers without products' AS Issue, t.Id, t.DiscountId
FROM engagement.DiscountTiers AS t
INNER JOIN engagement.Discounts AS d ON d.Id = t.DiscountId
WHERE d.Category = N'Volume'
  AND NOT EXISTS (
        SELECT 1 FROM engagement.DiscountTierProducts AS p WHERE p.DiscountTierId = t.Id);

SELECT N'Active combo remaining' AS Issue, d.Id, d.Code
FROM engagement.Discounts AS d
WHERE d.Category = N'Combo' AND d.IsActive = 1;

SELECT N'Quantity range invalid' AS Issue, t.Id
FROM engagement.DiscountTiers AS t
WHERE t.MinQuantity IS NOT NULL AND t.MaxQuantity IS NOT NULL AND t.MinQuantity > t.MaxQuantity;
