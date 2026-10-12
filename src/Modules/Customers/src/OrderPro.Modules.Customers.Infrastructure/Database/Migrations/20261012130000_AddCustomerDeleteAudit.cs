using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Customers.Infrastructure.Database.Migrations;

[Migration("20261012130000_AddCustomerDeleteAudit")]
public class AddCustomerDeleteAudit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "DeletedByUserId",
            schema: "customers",
            table: "Customers",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "DeleteReason",
            schema: "customers",
            table: "Customers",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DeletedByUserId",
            schema: "customers",
            table: "Customers");

        migrationBuilder.DropColumn(
            name: "DeleteReason",
            schema: "customers",
            table: "Customers");
    }
}
