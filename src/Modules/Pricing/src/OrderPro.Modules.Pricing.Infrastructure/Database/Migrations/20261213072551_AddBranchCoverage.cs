using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Pricing.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class AddBranchCoverage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CoverageDraft",
            schema: "pricing",
            table: "VendorBranches",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "CoveragePublishedAtUtc",
            schema: "pricing",
            table: "VendorBranches",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "CoveragePublishedBy",
            schema: "pricing",
            table: "VendorBranches",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PublishedCoverage",
            schema: "pricing",
            table: "VendorBranches",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PublishedCoverageWkt",
            schema: "pricing",
            table: "VendorBranches",
            type: "nvarchar(max)",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CoverageDraft",
            schema: "pricing",
            table: "VendorBranches");

        migrationBuilder.DropColumn(
            name: "CoveragePublishedAtUtc",
            schema: "pricing",
            table: "VendorBranches");

        migrationBuilder.DropColumn(
            name: "CoveragePublishedBy",
            schema: "pricing",
            table: "VendorBranches");

        migrationBuilder.DropColumn(
            name: "PublishedCoverage",
            schema: "pricing",
            table: "VendorBranches");

        migrationBuilder.DropColumn(
            name: "PublishedCoverageWkt",
            schema: "pricing",
            table: "VendorBranches");
    }
}
