using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Finance.Infrastructure.Database.Migrations;

[Migration("20261013120000_AddInvoiceVoidFields")]
public class AddInvoiceVoidFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF COL_LENGTH('finance.Invoices', 'VoidedBy') IS NULL
            BEGIN
                ALTER TABLE [finance].[Invoices] ADD [VoidedBy] uniqueidentifier NULL;
            END
            IF COL_LENGTH('finance.Invoices', 'VoidedAtUtc') IS NULL
            BEGIN
                ALTER TABLE [finance].[Invoices] ADD [VoidedAtUtc] datetime2 NULL;
            END
            IF COL_LENGTH('finance.Invoices', 'VoidReason') IS NULL
            BEGIN
                ALTER TABLE [finance].[Invoices] ADD [VoidReason] nvarchar(2000) NOT NULL CONSTRAINT DF_Invoices_VoidReason DEFAULT(N'');
            END
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF COL_LENGTH('finance.Invoices', 'VoidReason') IS NOT NULL
            BEGIN
                ALTER TABLE [finance].[Invoices] DROP CONSTRAINT DF_Invoices_VoidReason;
                ALTER TABLE [finance].[Invoices] DROP COLUMN [VoidReason];
            END
            IF COL_LENGTH('finance.Invoices', 'VoidedAtUtc') IS NOT NULL
                ALTER TABLE [finance].[Invoices] DROP COLUMN [VoidedAtUtc];
            IF COL_LENGTH('finance.Invoices', 'VoidedBy') IS NOT NULL
                ALTER TABLE [finance].[Invoices] DROP COLUMN [VoidedBy];
            """);
    }
}
