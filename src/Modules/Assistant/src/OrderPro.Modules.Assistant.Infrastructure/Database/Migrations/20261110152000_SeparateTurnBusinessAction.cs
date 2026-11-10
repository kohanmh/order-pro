using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.Assistant.Infrastructure.Database;

namespace OrderPro.Modules.Assistant.Infrastructure.Database.Migrations;

[DbContext(typeof(AssistantDbContext))]
[Migration("20261110152000_SeparateTurnBusinessAction")]
public class SeparateTurnBusinessAction : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "BusinessAction",
            schema: "assistant",
            table: "AgentTurns",
            type: "nvarchar(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "None");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "BusinessAction",
            schema: "assistant",
            table: "AgentTurns");
    }
}
