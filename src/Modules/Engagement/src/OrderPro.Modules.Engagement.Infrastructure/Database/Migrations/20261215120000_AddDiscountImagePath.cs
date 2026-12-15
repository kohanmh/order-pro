using Microsoft.EntityFrameworkCore.Migrations;

namespace OrderPro.Modules.Engagement.Infrastructure.Database.Migrations;

public sealed partial class AddDiscountImagePath : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<string>(
            name: "ImagePath",
            schema: "engagement",
            table: "Discounts",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(
            name: "ImagePath",
            schema: "engagement",
            table: "Discounts");
}
