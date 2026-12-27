-- Engagement: independent volume tiers.
-- MigrationId: 20261227073940_MoveVolumeRulesToIndependentTiers
-- ProductVersion: 10.0.11
--
-- Adds CalculationBasis, TierOrder, DiscountTierGiftOptions.Title,
-- and engagement.DiscountTierProducts.
-- Existing discount rows are kept. This script does not DELETE or TRUNCATE.
-- Header products are not copied onto DiscountTierProducts.
--
-- Idempotent: skips objects and the history row when they already exist.
-- GO separates batches so SQL Server can see newly added columns.
-- Run against the target database yourself. This file does not choose the server.

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF COL_LENGTH(N'engagement.DiscountTiers', N'CalculationBasis') IS NULL
BEGIN
    ALTER TABLE [engagement].[DiscountTiers]
        ADD [CalculationBasis] nvarchar(10) NOT NULL
            CONSTRAINT [DF_DiscountTiers_CalculationBasis] DEFAULT N'';
END

IF COL_LENGTH(N'engagement.DiscountTiers', N'TierOrder') IS NULL
BEGIN
    ALTER TABLE [engagement].[DiscountTiers]
        ADD [TierOrder] int NOT NULL
            CONSTRAINT [DF_DiscountTiers_TierOrder] DEFAULT 0;
END

IF COL_LENGTH(N'engagement.DiscountTierGiftOptions', N'Title') IS NULL
BEGIN
    ALTER TABLE [engagement].[DiscountTierGiftOptions]
        ADD [Title] nvarchar(200) NOT NULL
            CONSTRAINT [DF_DiscountTierGiftOptions_Title] DEFAULT N'';
END

IF OBJECT_ID(N'[engagement].[DiscountTierProducts]', N'U') IS NULL
BEGIN
    CREATE TABLE [engagement].[DiscountTierProducts]
    (
        [Id] uniqueidentifier NOT NULL,
        [DiscountTierId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_DiscountTierProducts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DiscountTierProducts_DiscountTiers_DiscountTierId]
            FOREIGN KEY ([DiscountTierId])
            REFERENCES [engagement].[DiscountTiers] ([Id])
            ON DELETE CASCADE
    );
END
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

UPDATE t
SET [TierOrder] = numbered.[TierOrder]
FROM [engagement].[DiscountTiers] AS t
INNER JOIN (
    SELECT
        [Id],
        ROW_NUMBER() OVER (PARTITION BY [DiscountId] ORDER BY [ThresholdFrom], [Id]) AS [TierOrder]
    FROM [engagement].[DiscountTiers]
    WHERE [TierOrder] <= 0
) AS numbered ON numbered.[Id] = t.[Id]
WHERE t.[TierOrder] <= 0;

UPDATE [engagement].[DiscountTiers]
SET [CalculationBasis] = N'Unit'
WHERE [CalculationBasis] IS NULL OR LTRIM(RTRIM([CalculationBasis])) = N'';

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'[engagement].[DiscountTiers]')
      AND name = N'IX_DiscountTiers_DiscountId_TierOrder')
BEGIN
    CREATE UNIQUE INDEX [IX_DiscountTiers_DiscountId_TierOrder]
        ON [engagement].[DiscountTiers] ([DiscountId], [TierOrder]);
END

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'[engagement].[DiscountTierProducts]')
      AND name = N'IX_DiscountTierProducts_DiscountTierId_ProductId')
BEGIN
    CREATE UNIQUE INDEX [IX_DiscountTierProducts_DiscountTierId_ProductId]
        ON [engagement].[DiscountTierProducts] ([DiscountTierId], [ProductId]);
END

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'[engagement].[DiscountTierProducts]')
      AND name = N'IX_DiscountTierProducts_ProductId_DiscountTierId')
BEGIN
    CREATE INDEX [IX_DiscountTierProducts_ProductId_DiscountTierId]
        ON [engagement].[DiscountTierProducts] ([ProductId], [DiscountTierId]);
END

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_DiscountTiers_TierOrder'
      AND parent_object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
BEGIN
    ALTER TABLE [engagement].[DiscountTiers]
        ADD CONSTRAINT [CK_DiscountTiers_TierOrder] CHECK ([TierOrder] > 0);
END

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_DiscountTiers_MinValue'
      AND parent_object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
BEGIN
    ALTER TABLE [engagement].[DiscountTiers]
        ADD CONSTRAINT [CK_DiscountTiers_MinValue] CHECK ([ThresholdFrom] > 0);
END

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_DiscountTiers_MaxValue'
      AND parent_object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
BEGIN
    ALTER TABLE [engagement].[DiscountTiers]
        ADD CONSTRAINT [CK_DiscountTiers_MaxValue]
        CHECK ([ThresholdTo] IS NULL OR [ThresholdTo] >= [ThresholdFrom]);
END

IF NOT EXISTS (
    SELECT 1
    FROM [engagement].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227073940_MoveVolumeRulesToIndependentTiers')
BEGIN
    INSERT INTO [engagement].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261227073940_MoveVolumeRulesToIndependentTiers', N'10.0.11');
END

COMMIT TRANSACTION;
GO