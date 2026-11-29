using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.FieldSales.Infrastructure.Database.Migrations;

/// <summary>
/// Stops mapping the legacy inbox/outbox tables without dropping their data.
/// The original migration ID remains available for databases that applied it.
/// </summary>
public partial class RetireFieldSalesInboxOutboxMappings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The four legacy tables are intentionally preserved. Removing the EF mappings
        // changes only the model snapshot and requires no SQL schema operation.
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The legacy tables are still present, so restoring the earlier model is metadata-only.
    }
}
