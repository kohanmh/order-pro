-- Engagement: optional distinct-product bounds on volume tiers.
-- MigrationId: 20261229140000_AddDistinctProductBoundsToDiscountTiers
-- ProductVersion: 10.0.11
--
-- Adds engagement.DiscountTiers.MinDistinctProducts and MaxDistinctProducts (INT NULL).
-- Makes ThresholdFrom nullable so a None calculation basis can omit a purchase bound.
-- Existing tier rows stay in place. New columns remain NULL for those rows.
-- This script does not DELETE or TRUNCATE discount, order, or financial rows.
--
-- SQL Server blocks ALTER COLUMN on ThresholdFrom while
-- IX_DiscountTiers_DiscountId_ThresholdFrom depends on that column.
-- The script drops that index, alters the column, then recreates the same
-- nonclustered index on (DiscountId, ThresholdFrom). No other index is touched.
--
-- Idempotent: skips columns, constraints, and the history row when already applied.
-- If ThresholdFrom is already nullable and the index is missing, the index is restored.
-- Deploy the new Backend before running this script.
-- Run against the target database yourself. This file does not choose the server.
-- Stage and Production are out of scope unless an operator runs it explicitly.
--
-- Down is not in this file. EF Down removes the new columns and makes
-- ThresholdFrom NOT NULL again. A None tier (ThresholdFrom NULL) must be removed
-- or converted before that Down, or its purchase bound is replaced with 1.

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'[engagement].[DiscountTiers]', N'U') IS NULL
BEGIN
    THROW 50011, N'engagement.DiscountTiers was not found.', 1;
END

BEGIN TRANSACTION;

IF EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_DiscountTiers_MinValue'
      AND parent_object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
BEGIN
    ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MinValue];
END

IF EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_DiscountTiers_MaxValue'
      AND parent_object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
BEGIN
    ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MaxValue];
END

IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'[engagement].[DiscountTiers]')
      AND name = N'ThresholdFrom'
      AND is_nullable = 0)
BEGIN
    IF EXISTS (
        SELECT 1
        FROM sys.indexes
        WHERE name = N'IX_DiscountTiers_DiscountId_ThresholdFrom'
          AND object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
    BEGIN
        DROP INDEX [IX_DiscountTiers_DiscountId_ThresholdFrom]
            ON [engagement].[DiscountTiers];
    END

    ALTER TABLE [engagement].[DiscountTiers]
        ALTER COLUMN [ThresholdFrom] decimal(18, 6) NULL;
END

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_DiscountTiers_DiscountId_ThresholdFrom'
      AND object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
BEGIN
    CREATE NONCLUSTERED INDEX [IX_DiscountTiers_DiscountId_ThresholdFrom]
        ON [engagement].[DiscountTiers] ([DiscountId], [ThresholdFrom]);
END

IF COL_LENGTH(N'engagement.DiscountTiers', N'MinDistinctProducts') IS NULL
BEGIN
    ALTER TABLE [engagement].[DiscountTiers]
        ADD [MinDistinctProducts] int NULL;
END

IF COL_LENGTH(N'engagement.DiscountTiers', N'MaxDistinctProducts') IS NULL
BEGIN
    ALTER TABLE [engagement].[DiscountTiers]
        ADD [MaxDistinctProducts] int NULL;
END

COMMIT TRANSACTION;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF COL_LENGTH(N'engagement.DiscountTiers', N'MinDistinctProducts') IS NULL
    OR COL_LENGTH(N'engagement.DiscountTiers', N'MaxDistinctProducts') IS NULL
    OR EXISTS (
        SELECT 1
        FROM sys.columns
        WHERE object_id = OBJECT_ID(N'[engagement].[DiscountTiers]')
          AND name = N'ThresholdFrom'
          AND is_nullable = 0)
BEGIN
    THROW 50012, N'Distinct-product columns or nullable ThresholdFrom are missing; the first batch did not finish.', 1;
END

BEGIN TRANSACTION;

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_DiscountTiers_MinValue'
      AND parent_object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
BEGIN
    ALTER TABLE [engagement].[DiscountTiers]
        ADD CONSTRAINT [CK_DiscountTiers_MinValue]
        CHECK ([ThresholdFrom] IS NULL OR [ThresholdFrom] > 0);
END

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_DiscountTiers_MaxValue'
      AND parent_object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
BEGIN
    ALTER TABLE [engagement].[DiscountTiers]
        ADD CONSTRAINT [CK_DiscountTiers_MaxValue]
        CHECK ([ThresholdTo] IS NULL OR ([ThresholdFrom] IS NOT NULL AND [ThresholdTo] >= [ThresholdFrom]));
END

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_DiscountTiers_MinDistinctProducts'
      AND parent_object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
BEGIN
    ALTER TABLE [engagement].[DiscountTiers]
        ADD CONSTRAINT [CK_DiscountTiers_MinDistinctProducts]
        CHECK ([MinDistinctProducts] IS NULL OR [MinDistinctProducts] >= 1);
END

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_DiscountTiers_MaxDistinctProducts'
      AND parent_object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
BEGIN
    ALTER TABLE [engagement].[DiscountTiers]
        ADD CONSTRAINT [CK_DiscountTiers_MaxDistinctProducts]
        CHECK ([MaxDistinctProducts] IS NULL OR [MaxDistinctProducts] >= 1);
END

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_DiscountTiers_DistinctProductsRange'
      AND parent_object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
BEGIN
    ALTER TABLE [engagement].[DiscountTiers]
        ADD CONSTRAINT [CK_DiscountTiers_DistinctProductsRange]
        CHECK (
            [MinDistinctProducts] IS NULL
            OR [MaxDistinctProducts] IS NULL
            OR [MinDistinctProducts] <= [MaxDistinctProducts]);
END

IF NOT EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_DiscountTiers_BasisBounds'
      AND parent_object_id = OBJECT_ID(N'[engagement].[DiscountTiers]'))
BEGIN
    ALTER TABLE [engagement].[DiscountTiers]
        ADD CONSTRAINT [CK_DiscountTiers_BasisBounds]
        CHECK (
            ([CalculationBasis] = N'None'
                AND [ThresholdFrom] IS NULL
                AND [ThresholdTo] IS NULL
                AND ([MinDistinctProducts] IS NOT NULL OR [MaxDistinctProducts] IS NOT NULL))
            OR ([CalculationBasis] <> N'None'
                AND [ThresholdFrom] IS NOT NULL
                AND [ThresholdFrom] > 0));
END

IF NOT EXISTS (
    SELECT 1
    FROM [engagement].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229140000_AddDistinctProductBoundsToDiscountTiers')
BEGIN
    INSERT INTO [engagement].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261229140000_AddDistinctProductBoundsToDiscountTiers', N'10.0.11');
END

COMMIT TRANSACTION;