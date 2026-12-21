using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Customers.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class AddCustomersModuleTransactionalOutbox : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ModuleOutboxMessages",
            schema: "customers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Contract = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                Body = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Headers = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Destination = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                RoutingKey = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                EnqueuedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                AvailableAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                Attempts = table.Column<int>(type: "int", nullable: false),
                LeaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LeaseUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeliveredAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                FailedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                Failure = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ModuleOutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ModuleOutboxMessages_AvailableAt_EnqueuedAt",
            schema: "customers",
            table: "ModuleOutboxMessages",
            columns: ["AvailableAt", "EnqueuedAt"],
            filter: "[DeliveredAt] IS NULL AND [FailedAt] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ModuleOutboxMessages_DeliveredAt",
            schema: "customers",
            table: "ModuleOutboxMessages",
            column: "DeliveredAt",
            filter: "[DeliveredAt] IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ModuleOutboxMessages",
            schema: "customers");
    }
}
