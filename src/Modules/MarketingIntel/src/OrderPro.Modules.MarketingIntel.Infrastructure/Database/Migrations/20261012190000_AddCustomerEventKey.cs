using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class AddCustomerEventKey : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "EventKey",
            schema: "marketingintel",
            table: "CustomerEvents",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_CustomerEvents_EventKey",
            schema: "marketingintel",
            table: "CustomerEvents",
            column: "EventKey",
            unique: true,
            filter: "[EventKey] IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_CustomerEvents_EventKey",
            schema: "marketingintel",
            table: "CustomerEvents");

        migrationBuilder.DropColumn(
            name: "EventKey",
            schema: "marketingintel",
            table: "CustomerEvents");
    }
}
