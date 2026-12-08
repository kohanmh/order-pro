using Microsoft.EntityFrameworkCore.Migrations;

namespace OrderPro.Modules.Engagement.Infrastructure.Database.Migrations;

public sealed partial class AddComboDiscountRules : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<string>(
            name: "ComboRulesJson", schema: "engagement", table: "Discounts", type: "nvarchar(max)", nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "ComboRulesJson", schema: "engagement", table: "Discounts");
}
