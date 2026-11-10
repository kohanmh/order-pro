using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.Assistant.Infrastructure.Database;

namespace OrderPro.Modules.Assistant.Infrastructure.Database.Migrations;

[DbContext(typeof(AssistantDbContext))]
[Migration("20261110160000_RecordProviderTrace")]
public class RecordProviderTrace : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ProviderTrace",
            schema: "assistant",
            table: "AgentTurns",
            type: "nvarchar(2000)",
            maxLength: 2000,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ProviderTrace",
            schema: "assistant",
            table: "AgentTurns");
    }
}
