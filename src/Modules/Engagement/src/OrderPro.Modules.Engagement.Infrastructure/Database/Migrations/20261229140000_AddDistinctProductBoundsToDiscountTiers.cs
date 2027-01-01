using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Engagement.Infrastructure.Database.Migrations;

/// <summary>
/// Adds optional distinct-product bounds to volume tiers and allows a None
/// calculation basis with a nullable purchase threshold.
/// </summary>
public partial class AddDistinctProductBoundsToDiscountTiers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MinValue')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MinValue];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MaxValue')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MaxValue];
            """);

        // SQL Server cannot ALTER COLUMN while IX_DiscountTiers_DiscountId_ThresholdFrom
        // depends on ThresholdFrom. Recreate the same index after the nullability change.
        migrationBuilder.Sql(
            """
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

            CREATE NONCLUSTERED INDEX [IX_DiscountTiers_DiscountId_ThresholdFrom]
                ON [engagement].[DiscountTiers] ([DiscountId], [ThresholdFrom]);
            """);

        migrationBuilder.AddColumn<int>(
            name: "MinDistinctProducts",
            schema: "engagement",
            table: "DiscountTiers",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MaxDistinctProducts",
            schema: "engagement",
            table: "DiscountTiers",
            type: "int",
            nullable: true);

        migrationBuilder.Sql(
            """
            ALTER TABLE [engagement].[DiscountTiers]
                ADD CONSTRAINT [CK_DiscountTiers_MinValue]
                CHECK ([ThresholdFrom] IS NULL OR [ThresholdFrom] > 0);
            ALTER TABLE [engagement].[DiscountTiers]
                ADD CONSTRAINT [CK_DiscountTiers_MaxValue]
                CHECK ([ThresholdTo] IS NULL OR ([ThresholdFrom] IS NOT NULL AND [ThresholdTo] >= [ThresholdFrom]));
            ALTER TABLE [engagement].[DiscountTiers]
                ADD CONSTRAINT [CK_DiscountTiers_MinDistinctProducts]
                CHECK ([MinDistinctProducts] IS NULL OR [MinDistinctProducts] >= 1);
            ALTER TABLE [engagement].[DiscountTiers]
                ADD CONSTRAINT [CK_DiscountTiers_MaxDistinctProducts]
                CHECK ([MaxDistinctProducts] IS NULL OR [MaxDistinctProducts] >= 1);
            ALTER TABLE [engagement].[DiscountTiers]
                ADD CONSTRAINT [CK_DiscountTiers_DistinctProductsRange]
                CHECK (
                    [MinDistinctProducts] IS NULL
                    OR [MaxDistinctProducts] IS NULL
                    OR [MinDistinctProducts] <= [MaxDistinctProducts]);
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
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_BasisBounds')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_BasisBounds];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_DistinctProductsRange')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_DistinctProductsRange];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MaxDistinctProducts')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MaxDistinctProducts];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MinDistinctProducts')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MinDistinctProducts];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MinValue')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MinValue];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MaxValue')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MaxValue];
            """);

        migrationBuilder.DropColumn(
            name: "MaxDistinctProducts",
            schema: "engagement",
            table: "DiscountTiers");

        migrationBuilder.DropColumn(
            name: "MinDistinctProducts",
            schema: "engagement",
            table: "DiscountTiers");

        migrationBuilder.Sql(
            """
            UPDATE [engagement].[DiscountTiers]
            SET [ThresholdFrom] = 1
            WHERE [ThresholdFrom] IS NULL;
            """);

        migrationBuilder.Sql(
            """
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
                ALTER COLUMN [ThresholdFrom] decimal(18, 6) NOT NULL;

            CREATE NONCLUSTERED INDEX [IX_DiscountTiers_DiscountId_ThresholdFrom]
                ON [engagement].[DiscountTiers] ([DiscountId], [ThresholdFrom]);
            """);

        migrationBuilder.Sql(
            """
            ALTER TABLE [engagement].[DiscountTiers]
                ADD CONSTRAINT [CK_DiscountTiers_MinValue] CHECK ([ThresholdFrom] > 0);
            ALTER TABLE [engagement].[DiscountTiers]
                ADD CONSTRAINT [CK_DiscountTiers_MaxValue]
                CHECK ([ThresholdTo] IS NULL OR [ThresholdTo] >= [ThresholdFrom]);
            """);
    }
}
