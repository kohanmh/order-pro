using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Engagement.Infrastructure.Database.Migrations;

/// <summary>
/// Converts valid Combo schemes into a single Volume tier. Invalid rows are
/// logged and deactivated. Combo runtime remains until parity tests pass.
/// </summary>
public partial class MigrateComboDiscountsToVolume : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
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
            END;

            DECLARE @DiscountId uniqueidentifier;
            DECLARE @Code nvarchar(50);
            DECLARE @ComboRulesJson nvarchar(max);
            DECLARE @ValueKind nvarchar(20);
            DECLARE @Value decimal(18, 2);
            DECLARE @TierId uniqueidentifier;

            DECLARE combo_cursor CURSOR LOCAL FAST_FORWARD FOR
                SELECT d.Id, d.Code, d.ComboRulesJson, d.ValueKind, d.Value
                FROM [engagement].[Discounts] AS d
                WHERE d.Category = N'Combo';

            OPEN combo_cursor;
            FETCH NEXT FROM combo_cursor INTO @DiscountId, @Code, @ComboRulesJson, @ValueKind, @Value;
            WHILE @@FETCH_STATUS = 0
            BEGIN
                IF EXISTS (
                    SELECT 1
                    FROM [engagement].[DiscountCatalogCategories]
                    WHERE [DiscountId] = @DiscountId)
                BEGIN
                    INSERT INTO [engagement].[DiscountComboMigrationLog] ([DiscountId], [Code], [Reason], [SnapshotJson])
                    VALUES (@DiscountId, @Code, N'طرح ترکیبی دارای شرط دسته‌بندی است و تبدیل دقیق ممکن نیست.', @ComboRulesJson);
                    UPDATE [engagement].[Discounts] SET [IsActive] = 0 WHERE [Id] = @DiscountId;
                    FETCH NEXT FROM combo_cursor INTO @DiscountId, @Code, @ComboRulesJson, @ValueKind, @Value;
                    CONTINUE;
                END;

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
                           p.ProductId,
                           CASE WHEN p.Quantity > 0 THEN p.Quantity ELSE NULL END,
                           CASE WHEN p.Quantity > 0 THEN p.Quantity ELSE NULL END,
                           1
                    FROM [engagement].[DiscountProducts] AS p
                    WHERE p.DiscountId = @DiscountId;
                END;

                IF NOT EXISTS (SELECT 1 FROM [engagement].[DiscountTierProducts] WHERE [DiscountTierId] = @TierId)
                BEGIN
                    INSERT INTO [engagement].[DiscountComboMigrationLog] ([DiscountId], [Code], [Reason], [SnapshotJson])
                    VALUES (@DiscountId, @Code, N'طرح ترکیبی فاقد فهرست صریح کالا است.', @ComboRulesJson);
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
                               COALESCE(TRY_CONVERT(uniqueidentifier, JSON_VALUE(optionRow.value, '$.OptionId')), giftOption.Id),
                               TRY_CONVERT(uniqueidentifier, JSON_VALUE(itemRow.value, '$.ProductId')),
                               TRY_CONVERT(int, JSON_VALUE(itemRow.value, '$.Quantity')),
                               COALESCE(JSON_VALUE(itemRow.value, '$.Unit'), N'عدد')
                        FROM OPENJSON(@ComboRulesJson, '$.GiftOptions') AS optionRow
                        INNER JOIN [engagement].[DiscountTierGiftOptions] AS giftOption
                            ON giftOption.TierId = @TierId
                           AND giftOption.SortOrder = TRY_CONVERT(int, optionRow.[key])
                        CROSS APPLY OPENJSON(optionRow.value, '$.Items') AS itemRow
                        WHERE TRY_CONVERT(uniqueidentifier, JSON_VALUE(itemRow.value, '$.ProductId')) IS NOT NULL
                          AND TRY_CONVERT(int, JSON_VALUE(itemRow.value, '$.Quantity')) > 0;
                    END;

                    UPDATE [engagement].[Discounts]
                    SET [Category] = N'Volume',
                        [ComboRulesJson] = NULL
                    WHERE [Id] = @DiscountId;
                END;

                FETCH NEXT FROM combo_cursor INTO @DiscountId, @Code, @ComboRulesJson, @ValueKind, @Value;
            END;

            CLOSE combo_cursor;
            DEALLOCATE combo_cursor;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF OBJECT_ID(N'engagement.DiscountComboMigrationLog', N'U') IS NOT NULL
                DROP TABLE [engagement].[DiscountComboMigrationLog];
            """);
    }
}
