-- Rollback expand columns only. Does not restore dropped contract columns.
SET NOCOUNT ON;

IF COL_LENGTH(N'engagement.DiscountTierProducts', N'IsRequired') IS NOT NULL
    ALTER TABLE engagement.DiscountTierProducts DROP COLUMN IsRequired;
IF COL_LENGTH(N'engagement.DiscountTierProducts', N'MaxQuantity') IS NOT NULL
    ALTER TABLE engagement.DiscountTierProducts DROP COLUMN MaxQuantity;
IF COL_LENGTH(N'engagement.DiscountTierProducts', N'MinQuantity') IS NOT NULL
    ALTER TABLE engagement.DiscountTierProducts DROP COLUMN MinQuantity;
IF COL_LENGTH(N'engagement.DiscountTiers', N'RewardScope') IS NOT NULL
    ALTER TABLE engagement.DiscountTiers DROP COLUMN RewardScope;
IF COL_LENGTH(N'engagement.DiscountTiers', N'MaxAmount') IS NOT NULL
    ALTER TABLE engagement.DiscountTiers DROP COLUMN MaxAmount;
IF COL_LENGTH(N'engagement.DiscountTiers', N'MinAmount') IS NOT NULL
    ALTER TABLE engagement.DiscountTiers DROP COLUMN MinAmount;
IF COL_LENGTH(N'engagement.DiscountTiers', N'MaxCartons') IS NOT NULL
    ALTER TABLE engagement.DiscountTiers DROP COLUMN MaxCartons;
IF COL_LENGTH(N'engagement.DiscountTiers', N'MinCartons') IS NOT NULL
    ALTER TABLE engagement.DiscountTiers DROP COLUMN MinCartons;
IF COL_LENGTH(N'engagement.DiscountTiers', N'MaxQuantity') IS NOT NULL
    ALTER TABLE engagement.DiscountTiers DROP COLUMN MaxQuantity;
IF COL_LENGTH(N'engagement.DiscountTiers', N'MinQuantity') IS NOT NULL
    ALTER TABLE engagement.DiscountTiers DROP COLUMN MinQuantity;
