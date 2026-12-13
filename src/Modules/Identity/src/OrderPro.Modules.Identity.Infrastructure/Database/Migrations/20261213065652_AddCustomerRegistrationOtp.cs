using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Identity.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class AddCustomerRegistrationOtp : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "RegistrationProof",
            schema: "identity",
            table: "Users",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "RegistrationProofExpiresAtUtc",
            schema: "identity",
            table: "Users",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Purpose",
            schema: "identity",
            table: "OtpCodes",
            type: "int",
            nullable: false,
            defaultValue: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "RegistrationProof",
            schema: "identity",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "RegistrationProofExpiresAtUtc",
            schema: "identity",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "Purpose",
            schema: "identity",
            table: "OtpCodes");
    }
}
