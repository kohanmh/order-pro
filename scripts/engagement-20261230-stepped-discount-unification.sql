-- Engagement: stepped discount unification, expand and combo conversion.
-- MigrationIds:
--   20261230120000_ExpandSteppedDiscountSchema
--   20261230130000_MigrateComboDiscountsToVolume
-- ProductVersion: 10.0.11
--
-- Source of truth: the two EF migrations above.
-- This file does not drop CalculationBasis, ThresholdFrom, ThresholdTo, or ComboRulesJson.
-- The contract migration that removes those columns has not been created yet.
--
-- Order is mandatory:
--   1. 20261229140000_AddDistinctProductBoundsToDiscountTiers must already be applied.
--   2. Expand columns, copy valid legacy volume bounds, then add check constraints.
--   3. Convert remaining Combo schemes to one Volume tier.
--
-- Re-run safety:
--   Each migration runs only when its history row is missing.
--   Expand resets existing DiscountTierProducts bounds. It must not run again after
--   combo conversion has written per-product MinQuantity, MaxQuantity, and IsRequired.
--
-- This script does not DELETE or TRUNCATE orders, reservations, or financial rows.
-- Invalid combo schemes are deactivated and logged. They are not guessed into a valid scheme.
-- Run against the target database yourself. This file does not choose the server.
-- Stage and Production are out of scope unless an operator runs it explicitly.
-- Do not run this file on a database that already applied the EF migrations unless
-- you only need the read-only validation queries at the end. History rows make the
-- write steps skip.

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'[engagement].[Discounts]', N'U') IS NULL
    THROW 50101, N'engagement.Discounts was not found.', 1;
IF OBJECT_ID(N'[engagement].[DiscountTiers]', N'U') IS NULL
    THROW 50102, N'engagement.DiscountTiers was not found.', 1;
IF OBJECT_ID(N'[engagement].[DiscountTierProducts]', N'U') IS NULL
    THROW 50103, N'engagement.DiscountTierProducts was not found.', 1;
IF OBJECT_ID(N'[engagement].[__EFMigrationsHistory]', N'U') IS NULL
    THROW 50104, N'engagement.__EFMigrationsHistory was not found.', 1;

IF NOT EXISTS (
    SELECT 1
    FROM [engagement].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229140000_AddDistinctProductBoundsToDiscountTiers')
    THROW 50105, N'Apply 20261229140000_AddDistinctProductBoundsToDiscountTiers before this script.', 1;

DECLARE @ExpandApplied bit =
    CASE WHEN EXISTS (
        SELECT 1
        FROM [engagement].[__EFMigrationsHistory]
        WHERE [MigrationId] = N'20261230120000_ExpandSteppedDiscountSchema')
        THEN 1 ELSE 0 END;
DECLARE @ComboApplied bit =
    CASE WHEN EXISTS (
        SELECT 1
        FROM [engagement].[__EFMigrationsHistory]
        WHERE [MigrationId] = N'20261230130000_MigrateComboDiscountsToVolume')
        THEN 1 ELSE 0 END;

IF @ComboApplied = 1 AND @ExpandApplied = 0
    THROW 50106, N'Combo migration history exists without the expand migration. Stop and inspect the database.', 1;

-- Preflight. These result sets are for the operator. Any blocking row stops the script.
SELECT N'Duplicate tier order' AS Issue, [DiscountId], [TierOrder], COUNT(*) AS DuplicateCount
FROM [engagement].[DiscountTiers]
GROUP BY [DiscountId], [TierOrder]
HAVING COUNT(*) > 1;

SELECT N'Duplicate tier product' AS Issue, [DiscountTierId], [ProductId], COUNT(*) AS DuplicateCount
FROM [engagement].[DiscountTierProducts]
GROUP BY [DiscountTierId], [ProductId]
HAVING COUNT(*) > 1;

SELECT N'Invalid distinct-product bounds' AS Issue, [Id], [DiscountId], [MinDistinctProducts], [MaxDistinctProducts]
FROM [engagement].[DiscountTiers]
WHERE ([MinDistinctProducts] IS NOT NULL AND [MinDistinctProducts] <= 0)
   OR ([MaxDistinctProducts] IS NOT NULL AND [MaxDistinctProducts] <= 0)
   OR ([MinDistinctProducts] IS NOT NULL AND [MaxDistinctProducts] IS NOT NULL AND [MinDistinctProducts] > [MaxDistinctProducts]);

SELECT N'Legacy bound cannot move into the new checks' AS Issue,
       [Id], [DiscountId], [CalculationBasis], [ThresholdFrom], [ThresholdTo]
FROM [engagement].[DiscountTiers]
WHERE [CalculationBasis] IN (N'Unit', N'Piece', N'Carton', N'Amount', N'Rial')
  AND (
        ([ThresholdFrom] IS NOT NULL AND [ThresholdFrom] <> 0 AND [ThresholdFrom] < 0)
        OR ([ThresholdTo] IS NOT NULL AND [ThresholdTo] <> 0 AND [ThresholdTo] < 0)
        OR ([ThresholdFrom] IS NOT NULL AND [ThresholdFrom] <> 0
            AND [ThresholdTo] IS NOT NULL AND [ThresholdTo] <> 0
            AND [ThresholdFrom] > [ThresholdTo])
        OR ([CalculationBasis] IN (N'Unit', N'Piece', N'Amount', N'Rial')
            AND (
                ([ThresholdFrom] IS NOT NULL AND [ThresholdFrom] <> 0 AND [ThresholdFrom] <> CONVERT(int, [ThresholdFrom]))
                OR ([ThresholdTo] IS NOT NULL AND [ThresholdTo] <> 0 AND [ThresholdTo] <> CONVERT(int, [ThresholdTo]))
            ))
      );

IF EXISTS (
    SELECT 1
    FROM [engagement].[DiscountTiers]
    GROUP BY [DiscountId], [TierOrder]
    HAVING COUNT(*) > 1)
    THROW 50111, N'Duplicate DiscountId + TierOrder rows exist. Fix them before adding constraints.', 1;

IF EXISTS (
    SELECT 1
    FROM [engagement].[DiscountTierProducts]
    GROUP BY [DiscountTierId], [ProductId]
    HAVING COUNT(*) > 1)
    THROW 50112, N'Duplicate DiscountTierId + ProductId rows exist. Fix them before adding constraints.', 1;

IF EXISTS (
    SELECT 1
    FROM [engagement].[DiscountTiers]
    WHERE ([MinDistinctProducts] IS NOT NULL AND [MinDistinctProducts] <= 0)
       OR ([MaxDistinctProducts] IS NOT NULL AND [MaxDistinctProducts] <= 0)
       OR ([MinDistinctProducts] IS NOT NULL AND [MaxDistinctProducts] IS NOT NULL AND [MinDistinctProducts] > [MaxDistinctProducts]))
    THROW 50113, N'Invalid MinDistinctProducts/MaxDistinctProducts rows exist.', 1;

IF @ExpandApplied = 0 AND EXISTS (
    SELECT 1
    FROM [engagement].[DiscountTiers]
    WHERE [CalculationBasis] IN (N'Unit', N'Piece', N'Carton', N'Amount', N'Rial')
      AND (
            ([ThresholdFrom] IS NOT NULL AND [ThresholdFrom] <> 0 AND [ThresholdFrom] < 0)
            OR ([ThresholdTo] IS NOT NULL AND [ThresholdTo] <> 0 AND [ThresholdTo] < 0)
            OR ([ThresholdFrom] IS NOT NULL AND [ThresholdFrom] <> 0
                AND [ThresholdTo] IS NOT NULL AND [ThresholdTo] <> 0
                AND [ThresholdFrom] > [ThresholdTo])
            OR ([CalculationBasis] IN (N'Unit', N'Piece', N'Amount', N'Rial')
                AND (
                    ([ThresholdFrom] IS NOT NULL AND [ThresholdFrom] <> 0 AND [ThresholdFrom] <> CONVERT(int, [ThresholdFrom]))
                    OR ([ThresholdTo] IS NOT NULL AND [ThresholdTo] <> 0 AND [ThresholdTo] <> CONVERT(int, [ThresholdTo]))
                ))
          ))
    THROW 50114, N'Legacy volume bounds cannot be copied into the new positive range checks.', 1;

BEGIN TRANSACTION;

IF @ExpandApplied = 0
BEGIN
    IF COL_LENGTH(N'engagement.DiscountTiers', N'MinQuantity') IS NULL
        ALTER TABLE [engagement].[DiscountTiers] ADD [MinQuantity] int NULL;
    IF COL_LENGTH(N'engagement.DiscountTiers', N'MaxQuantity') IS NULL
        ALTER TABLE [engagement].[DiscountTiers] ADD [MaxQuantity] int NULL;
    IF COL_LENGTH(N'engagement.DiscountTiers', N'MinCartons') IS NULL
        ALTER TABLE [engagement].[DiscountTiers] ADD [MinCartons] decimal(18, 6) NULL;
    IF COL_LENGTH(N'engagement.DiscountTiers', N'MaxCartons') IS NULL
        ALTER TABLE [engagement].[DiscountTiers] ADD [MaxCartons] decimal(18, 6) NULL;
    IF COL_LENGTH(N'engagement.DiscountTiers', N'MinAmount') IS NULL
        ALTER TABLE [engagement].[DiscountTiers] ADD [MinAmount] bigint NULL;
    IF COL_LENGTH(N'engagement.DiscountTiers', N'MaxAmount') IS NULL
        ALTER TABLE [engagement].[DiscountTiers] ADD [MaxAmount] bigint NULL;
    IF COL_LENGTH(N'engagement.DiscountTiers', N'RewardScope') IS NULL
        ALTER TABLE [engagement].[DiscountTiers] ADD [RewardScope] tinyint NOT NULL CONSTRAINT [DF_DiscountTiers_RewardScope] DEFAULT (0);

    IF COL_LENGTH(N'engagement.DiscountTierProducts', N'MinQuantity') IS NULL
        ALTER TABLE [engagement].[DiscountTierProducts] ADD [MinQuantity] int NULL;
    IF COL_LENGTH(N'engagement.DiscountTierProducts', N'MaxQuantity') IS NULL
        ALTER TABLE [engagement].[DiscountTierProducts] ADD [MaxQuantity] int NULL;
    IF COL_LENGTH(N'engagement.DiscountTierProducts', N'IsRequired') IS NULL
        ALTER TABLE [engagement].[DiscountTierProducts] ADD [IsRequired] bit NOT NULL CONSTRAINT [DF_DiscountTierProducts_IsRequired] DEFAULT (0);

    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_BasisBounds')
        ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_BasisBounds];

    UPDATE [engagement].[DiscountTiers]
    SET
        [MinQuantity] = CASE
            WHEN [CalculationBasis] IN (N'Unit', N'Piece') AND [ThresholdFrom] IS NOT NULL AND [ThresholdFrom] <> 0
                THEN CONVERT(int, [ThresholdFrom])
            ELSE [MinQuantity]
        END,
        [MaxQuantity] = CASE
            WHEN [CalculationBasis] IN (N'Unit', N'Piece') AND [ThresholdTo] IS NOT NULL AND [ThresholdTo] <> 0
                THEN CONVERT(int, [ThresholdTo])
            ELSE [MaxQuantity]
        END,
        [MinCartons] = CASE
            WHEN [CalculationBasis] = N'Carton' AND [ThresholdFrom] IS NOT NULL AND [ThresholdFrom] <> 0
                THEN [ThresholdFrom]
            ELSE [MinCartons]
        END,
        [MaxCartons] = CASE
            WHEN [CalculationBasis] = N'Carton' AND [ThresholdTo] IS NOT NULL AND [ThresholdTo] <> 0
                THEN [ThresholdTo]
            ELSE [MaxCartons]
        END,
        [MinAmount] = CASE
            WHEN [CalculationBasis] IN (N'Amount', N'Rial') AND [ThresholdFrom] IS NOT NULL AND [ThresholdFrom] <> 0
                THEN CONVERT(bigint, [ThresholdFrom])
            ELSE [MinAmount]
        END,
        [MaxAmount] = CASE
            WHEN [CalculationBasis] IN (N'Amount', N'Rial') AND [ThresholdTo] IS NOT NULL AND [ThresholdTo] <> 0
                THEN CONVERT(bigint, [ThresholdTo])
            ELSE [MaxAmount]
        END
    WHERE [CalculationBasis] IS NOT NULL;

    UPDATE [engagement].[DiscountTierProducts]
    SET [MinQuantity] = NULL,
        [MaxQuantity] = NULL,
        [IsRequired] = 0;

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MinQuantity')
        ALTER TABLE [engagement].[DiscountTiers] ADD CONSTRAINT [CK_DiscountTiers_MinQuantity]
            CHECK ([MinQuantity] IS NULL OR [MinQuantity] > 0);
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MaxQuantity')
        ALTER TABLE [engagement].[DiscountTiers] ADD CONSTRAINT [CK_DiscountTiers_MaxQuantity]
            CHECK ([MaxQuantity] IS NULL OR [MaxQuantity] > 0);
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_QuantityRange')
        ALTER TABLE [engagement].[DiscountTiers] ADD CONSTRAINT [CK_DiscountTiers_QuantityRange]
            CHECK ([MinQuantity] IS NULL OR [MaxQuantity] IS NULL OR [MinQuantity] <= [MaxQuantity]);

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MinCartons')
        ALTER TABLE [engagement].[DiscountTiers] ADD CONSTRAINT [CK_DiscountTiers_MinCartons]
            CHECK ([MinCartons] IS NULL OR [MinCartons] > 0);
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MaxCartons')
        ALTER TABLE [engagement].[DiscountTiers] ADD CONSTRAINT [CK_DiscountTiers_MaxCartons]
            CHECK ([MaxCartons] IS NULL OR [MaxCartons] > 0);
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_CartonsRange')
        ALTER TABLE [engagement].[DiscountTiers] ADD CONSTRAINT [CK_DiscountTiers_CartonsRange]
            CHECK ([MinCartons] IS NULL OR [MaxCartons] IS NULL OR [MinCartons] <= [MaxCartons]);

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MinAmount')
        ALTER TABLE [engagement].[DiscountTiers] ADD CONSTRAINT [CK_DiscountTiers_MinAmount]
            CHECK ([MinAmount] IS NULL OR [MinAmount] > 0);
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MaxAmount')
        ALTER TABLE [engagement].[DiscountTiers] ADD CONSTRAINT [CK_DiscountTiers_MaxAmount]
            CHECK ([MaxAmount] IS NULL OR [MaxAmount] > 0);
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_AmountRange')
        ALTER TABLE [engagement].[DiscountTiers] ADD CONSTRAINT [CK_DiscountTiers_AmountRange]
            CHECK ([MinAmount] IS NULL OR [MaxAmount] IS NULL OR [MinAmount] <= [MaxAmount]);

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_RewardScope')
        ALTER TABLE [engagement].[DiscountTiers] ADD CONSTRAINT [CK_DiscountTiers_RewardScope]
            CHECK ([RewardScope] IN (0, 1));

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTierProducts_MinQuantity')
        ALTER TABLE [engagement].[DiscountTierProducts] ADD CONSTRAINT [CK_DiscountTierProducts_MinQuantity]
            CHECK ([MinQuantity] IS NULL OR [MinQuantity] > 0);
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTierProducts_MaxQuantity')
        ALTER TABLE [engagement].[DiscountTierProducts] ADD CONSTRAINT [CK_DiscountTierProducts_MaxQuantity]
            CHECK ([MaxQuantity] IS NULL OR [MaxQuantity] > 0);
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTierProducts_QuantityRange')
        ALTER TABLE [engagement].[DiscountTierProducts] ADD CONSTRAINT [CK_DiscountTierProducts_QuantityRange]
            CHECK ([MinQuantity] IS NULL OR [MaxQuantity] IS NULL OR [MinQuantity] <= [MaxQuantity]);

    INSERT INTO [engagement].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261230120000_ExpandSteppedDiscountSchema', N'10.0.11');
END

IF @ComboApplied = 0
BEGIN
    IF COL_LENGTH(N'engagement.DiscountTiers', N'RewardScope') IS NULL
        THROW 50121, N'Expand columns are missing. Combo conversion cannot run.', 1;

    IF OBJECT_ID(N'engagement.DiscountComboMigrationLog', N'U') IS NULL
    BEGIN
        CREATE TABLE [engagement].[DiscountComboMigrationLog]
        (
            [DiscountId] uniqueidentifier NOT NULL PRIMARY KEY,
            [Code] nvarchar(50) NOT NULL,
            [Reason] nvarchar(400) NOT NULL,
            [SnapshotJson] nvarchar(max) NULL,
            [LoggedAtUtc] datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
        );
    END

    DECLARE @DiscountId uniqueidentifier;
    DECLARE @Code nvarchar(50);
    DECLARE @ComboRulesJson nvarchar(max);
    DECLARE @ValueKind nvarchar(20);
    DECLARE @Value decimal(18, 2);
    DECLARE @TierId uniqueidentifier;

    DECLARE combo_cursor CURSOR LOCAL FAST_FORWARD FOR
        SELECT d.[Id], d.[Code], d.[ComboRulesJson], d.[ValueKind], d.[Value]
        FROM [engagement].[Discounts] AS d
        WHERE d.[Category] = N'Combo';

    OPEN combo_cursor;
    FETCH NEXT FROM combo_cursor INTO @DiscountId, @Code, @ComboRulesJson, @ValueKind, @Value;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        IF EXISTS (
            SELECT 1
            FROM [engagement].[DiscountCatalogCategories]
            WHERE [DiscountId] = @DiscountId)
        BEGIN
            IF NOT EXISTS (
                SELECT 1
                FROM [engagement].[DiscountComboMigrationLog]
                WHERE [DiscountId] = @DiscountId)
            BEGIN
                INSERT INTO [engagement].[DiscountComboMigrationLog] ([DiscountId], [Code], [Reason], [SnapshotJson])
                VALUES (@DiscountId, @Code, N'طرح ترکیبی دارای شرط دسته‌بندی است و تبدیل دقیق ممکن نیست.', @ComboRulesJson);
            END

            UPDATE [engagement].[Discounts] SET [IsActive] = 0 WHERE [Id] = @DiscountId;
            FETCH NEXT FROM combo_cursor INTO @DiscountId, @Code, @ComboRulesJson, @ValueKind, @Value;
            CONTINUE;
        END

        IF EXISTS (
            SELECT 1
            FROM [engagement].[DiscountTiers]
            WHERE [DiscountId] = @DiscountId)
        BEGIN
            FETCH NEXT FROM combo_cursor INTO @DiscountId, @Code, @ComboRulesJson, @ValueKind, @Value;
            CONTINUE;
        END

        SET @TierId = NEWID();
        INSERT INTO [engagement].[DiscountTiers]
            ([Id], [DiscountId], [TierOrder], [RewardKind], [PercentValue], [FixedAmount], [RewardScope],
             [MinDistinctProducts], [MaxDistinctProducts], [CalculationBasis])
        VALUES
            (@TierId, @DiscountId, 1,
             CASE
                WHEN JSON_VALUE(@ComboRulesJson, '$.RewardKind') = N'GiftChoice' THEN N'GiftChoice'
                WHEN JSON_VALUE(@ComboRulesJson, '$.RewardKind') = N'FixedAmount' THEN N'FixedAmount'
                WHEN @ValueKind = N'Percent' THEN N'Percent'
                ELSE N'FixedAmount'
             END,
             CASE WHEN JSON_VALUE(@ComboRulesJson, '$.RewardKind') = N'GiftChoice' THEN NULL
                  WHEN @ValueKind = N'Percent' OR JSON_VALUE(@ComboRulesJson, '$.RewardKind') = N'Percent' THEN @Value
                  ELSE NULL END,
             CASE WHEN JSON_VALUE(@ComboRulesJson, '$.RewardKind') = N'GiftChoice' THEN NULL
                  WHEN @ValueKind = N'Fixed' OR JSON_VALUE(@ComboRulesJson, '$.RewardKind') = N'FixedAmount' THEN @Value
                  ELSE NULL END,
             CASE WHEN TRY_CONVERT(int, JSON_VALUE(@ComboRulesJson, '$.RewardScope')) = 1 THEN 1 ELSE 0 END,
             TRY_CONVERT(int, JSON_VALUE(@ComboRulesJson, '$.MinimumDistinctProducts')),
             TRY_CONVERT(int, JSON_VALUE(@ComboRulesJson, '$.MaximumDistinctProducts')),
             N'None');

        IF @ComboRulesJson IS NOT NULL
        BEGIN
            INSERT INTO [engagement].[DiscountTierProducts] ([Id], [DiscountTierId], [ProductId], [MinQuantity], [MaxQuantity], [IsRequired])
            SELECT NEWID(),
                   @TierId,
                   TRY_CONVERT(uniqueidentifier, JSON_VALUE(product.value, '$.ProductId')),
                   CASE
                        WHEN TRY_CONVERT(int, JSON_VALUE(product.value, '$.Comparison')) IN (1, 2)
                            THEN TRY_CONVERT(int, JSON_VALUE(product.value, '$.Quantity'))
                        ELSE NULL
                   END,
                   CASE
                        WHEN TRY_CONVERT(int, JSON_VALUE(product.value, '$.Comparison')) = 1
                            THEN TRY_CONVERT(int, JSON_VALUE(product.value, '$.Quantity'))
                        ELSE NULL
                   END,
                   CASE WHEN JSON_VALUE(product.value, '$.IsRequired') IN (N'true', N'True', N'1') THEN 1 ELSE 0 END
            FROM OPENJSON(@ComboRulesJson, '$.Products') AS product
            WHERE TRY_CONVERT(uniqueidentifier, JSON_VALUE(product.value, '$.ProductId')) IS NOT NULL;
        END
        ELSE
        BEGIN
            INSERT INTO [engagement].[DiscountTierProducts] ([Id], [DiscountTierId], [ProductId], [MinQuantity], [MaxQuantity], [IsRequired])
            SELECT NEWID(),
                   @TierId,
                   p.[ProductId],
                   CASE WHEN p.[Quantity] > 0 THEN p.[Quantity] ELSE NULL END,
                   CASE WHEN p.[Quantity] > 0 THEN p.[Quantity] ELSE NULL END,
                   1
            FROM [engagement].[DiscountProducts] AS p
            WHERE p.[DiscountId] = @DiscountId;
        END

        IF NOT EXISTS (SELECT 1 FROM [engagement].[DiscountTierProducts] WHERE [DiscountTierId] = @TierId)
        BEGIN
            IF NOT EXISTS (
                SELECT 1
                FROM [engagement].[DiscountComboMigrationLog]
                WHERE [DiscountId] = @DiscountId)
            BEGIN
                INSERT INTO [engagement].[DiscountComboMigrationLog] ([DiscountId], [Code], [Reason], [SnapshotJson])
                VALUES (@DiscountId, @Code, N'طرح ترکیبی فاقد فهرست صریح کالا است.', @ComboRulesJson);
            END

            DELETE FROM [engagement].[DiscountTiers] WHERE [Id] = @TierId;
            UPDATE [engagement].[Discounts] SET [IsActive] = 0 WHERE [Id] = @DiscountId;
        END
        ELSE
        BEGIN
            IF @ComboRulesJson IS NOT NULL
               AND OBJECT_ID(N'engagement.DiscountTierGiftOptions', N'U') IS NOT NULL
            BEGIN
                INSERT INTO [engagement].[DiscountTierGiftOptions] ([Id], [TierId], [SortOrder], [Title])
                SELECT COALESCE(TRY_CONVERT(uniqueidentifier, JSON_VALUE(optionRow.value, '$.OptionId')), NEWID()),
                       @TierId,
                       TRY_CONVERT(int, optionRow.[key]),
                       N'جایزه'
                FROM OPENJSON(@ComboRulesJson, '$.GiftOptions') AS optionRow
                WHERE JSON_QUERY(optionRow.value, '$.Items') IS NOT NULL;

                INSERT INTO [engagement].[DiscountTierGiftOptionItems] ([Id], [OptionId], [ProductId], [Quantity], [Unit])
                SELECT NEWID(),
                       COALESCE(TRY_CONVERT(uniqueidentifier, JSON_VALUE(optionRow.value, '$.OptionId')), giftOption.[Id]),
                       TRY_CONVERT(uniqueidentifier, JSON_VALUE(itemRow.value, '$.ProductId')),
                       TRY_CONVERT(int, JSON_VALUE(itemRow.value, '$.Quantity')),
                       COALESCE(JSON_VALUE(itemRow.value, '$.Unit'), N'عدد')
                FROM OPENJSON(@ComboRulesJson, '$.GiftOptions') AS optionRow
                INNER JOIN [engagement].[DiscountTierGiftOptions] AS giftOption
                    ON giftOption.[TierId] = @TierId
                   AND giftOption.[SortOrder] = TRY_CONVERT(int, optionRow.[key])
                CROSS APPLY OPENJSON(optionRow.value, '$.Items') AS itemRow
                WHERE TRY_CONVERT(uniqueidentifier, JSON_VALUE(itemRow.value, '$.ProductId')) IS NOT NULL
                  AND TRY_CONVERT(int, JSON_VALUE(itemRow.value, '$.Quantity')) > 0;
            END

            UPDATE [engagement].[Discounts]
            SET [Category] = N'Volume',
                [ComboRulesJson] = NULL
            WHERE [Id] = @DiscountId;
        END

        FETCH NEXT FROM combo_cursor INTO @DiscountId, @Code, @ComboRulesJson, @ValueKind, @Value;
    END

    CLOSE combo_cursor;
    DEALLOCATE combo_cursor;

    INSERT INTO [engagement].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261230130000_MigrateComboDiscountsToVolume', N'10.0.11');
END

COMMIT TRANSACTION;

-- Read-only validation after the write steps.
SELECT N'New DiscountTiers columns' AS CheckName,
       COL_LENGTH(N'engagement.DiscountTiers', N'MinQuantity') AS MinQuantity,
       COL_LENGTH(N'engagement.DiscountTiers', N'MaxQuantity') AS MaxQuantity,
       COL_LENGTH(N'engagement.DiscountTiers', N'MinCartons') AS MinCartons,
       COL_LENGTH(N'engagement.DiscountTiers', N'MaxCartons') AS MaxCartons,
       COL_LENGTH(N'engagement.DiscountTiers', N'MinAmount') AS MinAmount,
       COL_LENGTH(N'engagement.DiscountTiers', N'MaxAmount') AS MaxAmount,
       COL_LENGTH(N'engagement.DiscountTiers', N'RewardScope') AS RewardScope,
       COL_LENGTH(N'engagement.DiscountTiers', N'CalculationBasis') AS LegacyCalculationBasis,
       COL_LENGTH(N'engagement.DiscountTiers', N'ThresholdFrom') AS LegacyThresholdFrom,
       COL_LENGTH(N'engagement.DiscountTiers', N'ThresholdTo') AS LegacyThresholdTo;

SELECT N'New DiscountTierProducts columns' AS CheckName,
       COL_LENGTH(N'engagement.DiscountTierProducts', N'MinQuantity') AS MinQuantity,
       COL_LENGTH(N'engagement.DiscountTierProducts', N'MaxQuantity') AS MaxQuantity,
       COL_LENGTH(N'engagement.DiscountTierProducts', N'IsRequired') AS IsRequired;

SELECT [MigrationId], [ProductVersion]
FROM [engagement].[__EFMigrationsHistory]
WHERE [MigrationId] IN (
    N'20261230120000_ExpandSteppedDiscountSchema',
    N'20261230130000_MigrateComboDiscountsToVolume')
ORDER BY [MigrationId];

SELECT N'Remaining Combo schemes' AS CheckName, [Id], [Code], [IsActive]
FROM [engagement].[Discounts]
WHERE [Category] = N'Combo';

IF OBJECT_ID(N'engagement.DiscountComboMigrationLog', N'U') IS NOT NULL
BEGIN
    SELECT [DiscountId], [Code], [Reason], [LoggedAtUtc]
    FROM [engagement].[DiscountComboMigrationLog]
    ORDER BY [LoggedAtUtc], [Code];
END
