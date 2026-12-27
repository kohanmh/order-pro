using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Customers.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class IndexUnifiedOutboxEventKindClaim : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_EventKindActiveClaim",
            schema: "customers",
            table: "OutboxMessages",
            columns: ["EventKind", "NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] IN (0,1,3,5) AND [EventKind] IN (1,2)")
            .Annotation("SqlServer:Include", (string[])["Status", "LeaseUntilUtc", "AttemptCount", "ConfirmationAttemptCount"]);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_EventKindActiveClaim",
            schema: "customers",
            table: "OutboxMessages");
    }
}
