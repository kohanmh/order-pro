using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Engagement.Infrastructure.Database.Migrations;

/// <summary>
/// Expand step for the unified stepped-discount model. Adds independent
/// quantity, carton, amount and reward-scope columns, copies valid legacy
/// volume bounds, and leaves CalculationBasis/Threshold columns in place
/// until the contract migration.
/// </summary>
public partial class ExpandSteppedDiscountSchema : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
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
            """);

        migrationBuilder.Sql(
            """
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
            """);

        migrationBuilder.Sql(
            """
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
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTierProducts_QuantityRange')
                ALTER TABLE [engagement].[DiscountTierProducts] DROP CONSTRAINT [CK_DiscountTierProducts_QuantityRange];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTierProducts_MaxQuantity')
                ALTER TABLE [engagement].[DiscountTierProducts] DROP CONSTRAINT [CK_DiscountTierProducts_MaxQuantity];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTierProducts_MinQuantity')
                ALTER TABLE [engagement].[DiscountTierProducts] DROP CONSTRAINT [CK_DiscountTierProducts_MinQuantity];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_RewardScope')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_RewardScope];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_AmountRange')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_AmountRange];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MaxAmount')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MaxAmount];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MinAmount')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MinAmount];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_CartonsRange')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_CartonsRange];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MaxCartons')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MaxCartons];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MinCartons')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MinCartons];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_QuantityRange')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_QuantityRange];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MaxQuantity')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MaxQuantity];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MinQuantity')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MinQuantity];
            """);

        migrationBuilder.DropColumn(name: "IsRequired", schema: "engagement", table: "DiscountTierProducts");
        migrationBuilder.DropColumn(name: "MaxQuantity", schema: "engagement", table: "DiscountTierProducts");
        migrationBuilder.DropColumn(name: "MinQuantity", schema: "engagement", table: "DiscountTierProducts");
        migrationBuilder.Sql(
            """
            IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = N'DF_DiscountTiers_RewardScope')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [DF_DiscountTiers_RewardScope];
            """);
        migrationBuilder.DropColumn(name: "RewardScope", schema: "engagement", table: "DiscountTiers");
        migrationBuilder.DropColumn(name: "MaxAmount", schema: "engagement", table: "DiscountTiers");
        migrationBuilder.DropColumn(name: "MinAmount", schema: "engagement", table: "DiscountTiers");
        migrationBuilder.DropColumn(name: "MaxCartons", schema: "engagement", table: "DiscountTiers");
        migrationBuilder.DropColumn(name: "MinCartons", schema: "engagement", table: "DiscountTiers");
        migrationBuilder.DropColumn(name: "MaxQuantity", schema: "engagement", table: "DiscountTiers");
        migrationBuilder.DropColumn(name: "MinQuantity", schema: "engagement", table: "DiscountTiers");
    }
}
