using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.SalesAi.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class AddDecisionLogs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DecisionLogs",
            schema: "salesai",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Kind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Outcome = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DecisionLogs", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_DecisionLogs_OccurredAtUtc",
            schema: "salesai",
            table: "DecisionLogs",
            column: "OccurredAtUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DecisionLogs",
            schema: "salesai");
    }
}
