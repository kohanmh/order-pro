using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Customers.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class AddStoreRegistrationCoverage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "InitialCoverage",
            schema: "customers",
            table: "Stores",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RegistrationFingerprint",
            schema: "customers",
            table: "Stores",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "InitialCoverage",
            schema: "customers",
            table: "Stores");

        migrationBuilder.DropColumn(
            name: "RegistrationFingerprint",
            schema: "customers",
            table: "Stores");
    }
}
