-- Contract step. Run only after consumers no longer read legacy columns.
SET NOCOUNT ON;

IF COL_LENGTH(N'engagement.DiscountTiers', N'CalculationBasis') IS NOT NULL
    ALTER TABLE engagement.DiscountTiers DROP COLUMN CalculationBasis;
IF COL_LENGTH(N'engagement.DiscountTiers', N'ThresholdFrom') IS NOT NULL
    ALTER TABLE engagement.DiscountTiers DROP COLUMN ThresholdFrom;
IF COL_LENGTH(N'engagement.DiscountTiers', N'ThresholdTo') IS NOT NULL
    ALTER TABLE engagement.DiscountTiers DROP COLUMN ThresholdTo;
IF COL_LENGTH(N'engagement.Discounts', N'ComboRulesJson') IS NOT NULL
    ALTER TABLE engagement.Discounts DROP COLUMN ComboRulesJson;
