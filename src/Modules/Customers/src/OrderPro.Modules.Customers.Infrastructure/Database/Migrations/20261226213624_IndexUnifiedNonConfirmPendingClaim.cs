using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Customers.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class IndexUnifiedNonConfirmPendingClaim : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_NonConfirmPendingClaim",
            schema: "customers",
            table: "OutboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] = 0 AND [ConfirmationMode] = 0 AND [EventKind] IN (1,2)")
            .Annotation("SqlServer:Include", (string[])["EventKind", "AttemptCount", "LeaseUntilUtc"]);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_NonConfirmPendingClaim",
            schema: "customers",
            table: "OutboxMessages");
    }
}
