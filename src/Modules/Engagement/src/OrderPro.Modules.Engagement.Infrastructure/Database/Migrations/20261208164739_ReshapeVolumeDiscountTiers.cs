using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Engagement.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class ReshapeVolumeDiscountTiers : Migration
{
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Experimental volume tiers are not converted. Tier rows are not referenced
            // by discount usages or order-item discounts; those rows point at the discount.
            migrationBuilder.Sql(
                """
                DELETE FROM [engagement].[DiscountTiers]
                WHERE [DiscountId] IN (
                    SELECT [Id] FROM [engagement].[Discounts] WHERE [Category] = N'Volume');
                """);

            migrationBuilder.AddColumn<decimal>(
                name: "FixedAmount",
                schema: "engagement",
                table: "DiscountTiers",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PercentValue",
                schema: "engagement",
                table: "DiscountTiers",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RewardKind",
                schema: "engagement",
                table: "DiscountTiers",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ThresholdFrom",
                schema: "engagement",
                table: "DiscountTiers",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE t
                SET
                    [ThresholdFrom] = CASE
                        WHEN t.[MinQuantity] IS NOT NULL AND t.[MinQuantity] > 0 THEN t.[MinQuantity]
                        WHEN t.[MinAmount] > 0 THEN t.[MinAmount]
                        ELSE 0
                    END,
                    [RewardKind] = CASE d.[ValueKind] WHEN N'Fixed' THEN N'FixedAmount' ELSE N'Percent' END,
                    [PercentValue] = CASE WHEN d.[ValueKind] = N'Percent' THEN t.[Value] ELSE NULL END,
                    [FixedAmount] = CASE WHEN d.[ValueKind] = N'Fixed' THEN t.[Value] ELSE NULL END
                FROM [engagement].[DiscountTiers] AS t
                INNER JOIN [engagement].[Discounts] AS d ON d.[Id] = t.[DiscountId];
                """);

            migrationBuilder.DropColumn(
                name: "MinQuantity",
                schema: "engagement",
                table: "DiscountTiers");

            migrationBuilder.DropColumn(
                name: "MinAmount",
                schema: "engagement",
                table: "DiscountTiers");

            migrationBuilder.DropColumn(
                name: "Value",
                schema: "engagement",
                table: "DiscountTiers");

            migrationBuilder.RenameColumn(
                name: "MaxQuantity",
                schema: "engagement",
                table: "DiscountTiers",
                newName: "ThresholdTo");

            migrationBuilder.DropColumn(
                name: "MaxAmount",
                schema: "engagement",
                table: "DiscountTiers");

            migrationBuilder.AlterColumn<string>(
                name: "RewardKind",
                schema: "engagement",
                table: "DiscountTiers",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "ThresholdFrom",
                schema: "engagement",
                table: "DiscountTiers",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,6)",
                oldPrecision: 18,
                oldScale: 6,
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "DiscountTierGiftOptions",
                schema: "engagement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TierId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountTierGiftOptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscountTierGiftOptions_DiscountTiers_TierId",
                        column: x => x.TierId,
                        principalSchema: "engagement",
                        principalTable: "DiscountTiers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DiscountTierGiftOptionItems",
                schema: "engagement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountTierGiftOptionItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscountTierGiftOptionItems_DiscountTierGiftOptions_OptionId",
                        column: x => x.OptionId,
                        principalSchema: "engagement",
                        principalTable: "DiscountTierGiftOptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DiscountTierGiftOptionItems_OptionId",
                schema: "engagement",
                table: "DiscountTierGiftOptionItems",
                column: "OptionId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountTierGiftOptions_TierId",
                schema: "engagement",
                table: "DiscountTierGiftOptions",
                column: "TierId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DiscountTierGiftOptionItems",
                schema: "engagement");

            migrationBuilder.DropTable(
                name: "DiscountTierGiftOptions",
                schema: "engagement");

            migrationBuilder.DropColumn(
                name: "FixedAmount",
                schema: "engagement",
                table: "DiscountTiers");

            migrationBuilder.DropColumn(
                name: "Percent",
                schema: "engagement",
                table: "DiscountTiers");

            migrationBuilder.DropColumn(
                name: "RewardKind",
                schema: "engagement",
                table: "DiscountTiers");

            migrationBuilder.DropColumn(
                name: "ThresholdFrom",
                schema: "engagement",
                table: "DiscountTiers");

            migrationBuilder.RenameColumn(
                name: "ThresholdTo",
                schema: "engagement",
                table: "DiscountTiers",
                newName: "MinQuantity");

            migrationBuilder.AddColumn<decimal>(
                name: "MaxAmount",
                schema: "engagement",
                table: "DiscountTiers",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MaxQuantity",
                schema: "engagement",
                table: "DiscountTiers",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MinAmount",
                schema: "engagement",
                table: "DiscountTiers",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "Value",
                schema: "engagement",
                table: "DiscountTiers",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);
        }
    }

