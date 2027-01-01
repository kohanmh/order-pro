using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Engagement.Infrastructure.Database.Migrations;

/// <summary>
/// Drops the obsolete header QuantityUnit column. Volume condition basis lives
/// on each DiscountTier.CalculationBasis; other discount categories never used
/// the header unit for calculation.
/// </summary>
public partial class DropDiscountQuantityUnit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "QuantityUnit",
            schema: "engagement",
            table: "Discounts");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "QuantityUnit",
            schema: "engagement",
            table: "Discounts",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "Piece");
    }
}