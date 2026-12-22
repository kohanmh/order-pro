using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Customers.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class CoverUnifiedInboxClaim : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_InboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "customers",
            table: "InboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] < 3")
            .Annotation("SqlServer:Include", (string[])["Status", "AttemptCount", "LeaseUntilUtc"]);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "customers",
            table: "InboxMessages",
            columns: ["Status", "NextAttemptAtUtc", "OccurredOnUtc"],
            filter: "[Status] < 3");
    }
}
