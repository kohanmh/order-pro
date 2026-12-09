using Microsoft.EntityFrameworkCore.Migrations;

namespace OrderPro.Modules.Ordering.Infrastructure.Database.Migrations;

public partial class AddVolumeGiftPurchaseFingerprint : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<string>(
            name: "PurchaseFingerprint",
            schema: "ordering",
            table: "CartVolumeGiftChoices",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(
            name: "PurchaseFingerprint",
            schema: "ordering",
            table: "CartVolumeGiftChoices");
}
