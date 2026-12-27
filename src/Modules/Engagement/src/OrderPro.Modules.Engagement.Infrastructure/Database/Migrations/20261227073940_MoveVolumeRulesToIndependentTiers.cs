using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Engagement.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class MoveVolumeRulesToIndependentTiers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CalculationBasis",
            schema: "engagement",
            table: "DiscountTiers",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<int>(
            name: "TierOrder",
            schema: "engagement",
            table: "DiscountTiers",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "Title",
            schema: "engagement",
            table: "DiscountTierGiftOptions",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateTable(
            name: "DiscountTierProducts",
            schema: "engagement",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DiscountTierId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DiscountTierProducts", x => x.Id);
                table.ForeignKey(
                    name: "FK_DiscountTierProducts_DiscountTiers_DiscountTierId",
                    column: x => x.DiscountTierId,
                    principalSchema: "engagement",
                    principalTable: "DiscountTiers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        // Existing discount rows stay in place. New required tier columns are
        // filled only so the unique index and check constraints can be created.
        migrationBuilder.Sql(
            """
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
            """);

        migrationBuilder.CreateIndex(
            name: "IX_DiscountTiers_DiscountId_TierOrder",
            schema: "engagement",
            table: "DiscountTiers",
            columns: ["DiscountId", "TierOrder"],
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DiscountTierProducts_DiscountTierId_ProductId",
            schema: "engagement",
            table: "DiscountTierProducts",
            columns: ["DiscountTierId", "ProductId"],
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DiscountTierProducts_ProductId_DiscountTierId",
            schema: "engagement",
            table: "DiscountTierProducts",
            columns: ["ProductId", "DiscountTierId"]);

        migrationBuilder.Sql(
            """
            ALTER TABLE [engagement].[DiscountTiers]
                ADD CONSTRAINT [CK_DiscountTiers_TierOrder] CHECK ([TierOrder] > 0);
            ALTER TABLE [engagement].[DiscountTiers]
                ADD CONSTRAINT [CK_DiscountTiers_MinValue] CHECK ([ThresholdFrom] > 0);
            ALTER TABLE [engagement].[DiscountTiers]
                ADD CONSTRAINT [CK_DiscountTiers_MaxValue]
                CHECK ([ThresholdTo] IS NULL OR [ThresholdTo] >= [ThresholdFrom]);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_TierOrder')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_TierOrder];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MinValue')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MinValue];
            IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DiscountTiers_MaxValue')
                ALTER TABLE [engagement].[DiscountTiers] DROP CONSTRAINT [CK_DiscountTiers_MaxValue];
            """);

        migrationBuilder.DropTable(
            name: "DiscountTierProducts",
            schema: "engagement");

        migrationBuilder.DropIndex(
            name: "IX_DiscountTiers_DiscountId_TierOrder",
            schema: "engagement",
            table: "DiscountTiers");

        migrationBuilder.DropColumn(
            name: "CalculationBasis",
            schema: "engagement",
            table: "DiscountTiers");

        migrationBuilder.DropColumn(
            name: "TierOrder",
            schema: "engagement",
            table: "DiscountTiers");

        migrationBuilder.DropColumn(
            name: "Title",
            schema: "engagement",
            table: "DiscountTierGiftOptions");
    }
}
