using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.Inventory.Infrastructure.Database;

#nullable disable

namespace OrderPro.Modules.Inventory.Infrastructure.Database.Migrations;

[DbContext(typeof(InventoryDbContext))]
[Migration("20261005054500_Enlarge Inbox Content")]
public partial class EnlargeInboxContent : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Content",
            schema: "inventory",
            table: "InboxMessages",
            type: "nvarchar(max)",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(2000)",
            oldMaxLength: 2000);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Content",
            schema: "inventory",
            table: "InboxMessages",
            type: "nvarchar(2000)",
            maxLength: 2000,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(max)");
    }
}
