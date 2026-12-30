-- Expand schema. Safe to re-run. Does not drop legacy columns.
SET NOCOUNT ON;

IF COL_LENGTH(N'engagement.DiscountTiers', N'MinQuantity') IS NULL
    ALTER TABLE engagement.DiscountTiers ADD MinQuantity int NULL;
IF COL_LENGTH(N'engagement.DiscountTiers', N'MaxQuantity') IS NULL
    ALTER TABLE engagement.DiscountTiers ADD MaxQuantity int NULL;
IF COL_LENGTH(N'engagement.DiscountTiers', N'MinCartons') IS NULL
    ALTER TABLE engagement.DiscountTiers ADD MinCartons decimal(18, 6) NULL;
IF COL_LENGTH(N'engagement.DiscountTiers', N'MaxCartons') IS NULL
    ALTER TABLE engagement.DiscountTiers ADD MaxCartons decimal(18, 6) NULL;
IF COL_LENGTH(N'engagement.DiscountTiers', N'MinAmount') IS NULL
    ALTER TABLE engagement.DiscountTiers ADD MinAmount bigint NULL;
IF COL_LENGTH(N'engagement.DiscountTiers', N'MaxAmount') IS NULL
    ALTER TABLE engagement.DiscountTiers ADD MaxAmount bigint NULL;
IF COL_LENGTH(N'engagement.DiscountTiers', N'RewardScope') IS NULL
    ALTER TABLE engagement.DiscountTiers ADD RewardScope tinyint NOT NULL CONSTRAINT DF_DiscountTiers_RewardScope DEFAULT (0);

IF COL_LENGTH(N'engagement.DiscountTierProducts', N'MinQuantity') IS NULL
    ALTER TABLE engagement.DiscountTierProducts ADD MinQuantity int NULL;
IF COL_LENGTH(N'engagement.DiscountTierProducts', N'MaxQuantity') IS NULL
    ALTER TABLE engagement.DiscountTierProducts ADD MaxQuantity int NULL;
IF COL_LENGTH(N'engagement.DiscountTierProducts', N'IsRequired') IS NULL
    ALTER TABLE engagement.DiscountTierProducts ADD IsRequired bit NOT NULL CONSTRAINT DF_DiscountTierProducts_IsRequired DEFAULT (0);

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_BasisBounds')
    ALTER TABLE engagement.DiscountTiers DROP CONSTRAINT CK_DiscountTiers_BasisBounds;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MinQuantity')
    ALTER TABLE engagement.DiscountTiers ADD CONSTRAINT CK_DiscountTiers_MinQuantity
        CHECK (MinQuantity IS NULL OR MinQuantity > 0);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MaxQuantity')
    ALTER TABLE engagement.DiscountTiers ADD CONSTRAINT CK_DiscountTiers_MaxQuantity
        CHECK (MaxQuantity IS NULL OR MaxQuantity > 0);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_QuantityRange')
    ALTER TABLE engagement.DiscountTiers ADD CONSTRAINT CK_DiscountTiers_QuantityRange
        CHECK (MinQuantity IS NULL OR MaxQuantity IS NULL OR MinQuantity <= MaxQuantity);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MinCartons')
    ALTER TABLE engagement.DiscountTiers ADD CONSTRAINT CK_DiscountTiers_MinCartons
        CHECK (MinCartons IS NULL OR MinCartons > 0);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MaxCartons')
    ALTER TABLE engagement.DiscountTiers ADD CONSTRAINT CK_DiscountTiers_MaxCartons
        CHECK (MaxCartons IS NULL OR MaxCartons > 0);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_CartonsRange')
    ALTER TABLE engagement.DiscountTiers ADD CONSTRAINT CK_DiscountTiers_CartonsRange
        CHECK (MinCartons IS NULL OR MaxCartons IS NULL OR MinCartons <= MaxCartons);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MinAmount')
    ALTER TABLE engagement.DiscountTiers ADD CONSTRAINT CK_DiscountTiers_MinAmount
        CHECK (MinAmount IS NULL OR MinAmount > 0);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MaxAmount')
    ALTER TABLE engagement.DiscountTiers ADD CONSTRAINT CK_DiscountTiers_MaxAmount
        CHECK (MaxAmount IS NULL OR MaxAmount > 0);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_AmountRange')
    ALTER TABLE engagement.DiscountTiers ADD CONSTRAINT CK_DiscountTiers_AmountRange
        CHECK (MinAmount IS NULL OR MaxAmount IS NULL OR MinAmount <= MaxAmount);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_RewardScope')
    ALTER TABLE engagement.DiscountTiers ADD CONSTRAINT CK_DiscountTiers_RewardScope
        CHECK (RewardScope IN (0, 1));

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTierProducts_MinQuantity')
    ALTER TABLE engagement.DiscountTierProducts ADD CONSTRAINT CK_DiscountTierProducts_MinQuantity
        CHECK (MinQuantity IS NULL OR MinQuantity > 0);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTierProducts_MaxQuantity')
    ALTER TABLE engagement.DiscountTierProducts ADD CONSTRAINT CK_DiscountTierProducts_MaxQuantity
        CHECK (MaxQuantity IS NULL OR MaxQuantity > 0);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTierProducts_QuantityRange')
    ALTER TABLE engagement.DiscountTierProducts ADD CONSTRAINT CK_DiscountTierProducts_QuantityRange
        CHECK (MinQuantity IS NULL OR MaxQuantity IS NULL OR MinQuantity <= MaxQuantity);
