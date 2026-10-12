using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Pricing.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class AddVendorPriceHistoryAndCreatedBy : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "CreatedByUserId",
            schema: "pricing",
            table: "VendorPrices",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "VendorPriceHistories",
            schema: "pricing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                VendorPriceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                VendorProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                StoreId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                MinimumQuantity = table.Column<int>(type: "int", nullable: false),
                Price = table.Column<decimal>(type: "decimal(15,2)", precision: 15, scale: 2, nullable: false),
                UnitCost = table.Column<decimal>(type: "decimal(15,2)", precision: 15, scale: 2, nullable: false),
                ValidFromUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                ValidUntilUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                ChangeKind = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                ChangedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ChangedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VendorPriceHistories", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_VendorPriceHistories_VendorPriceId_ChangedAtUtc",
            schema: "pricing",
            table: "VendorPriceHistories",
            columns: ["VendorPriceId", "ChangedAtUtc"]);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "VendorPriceHistories",
            schema: "pricing");

        migrationBuilder.DropColumn(
            name: "CreatedByUserId",
            schema: "pricing",
            table: "VendorPrices");
    }
}
