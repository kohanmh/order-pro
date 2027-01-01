using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class UnifyMarketingIntelInfrastructure : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "IdempotencyRecords",
            schema: "marketingintel",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OperationName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                ScopeKey = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                IdempotencyKey = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                Fingerprint = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Result = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                ResultVersion = table.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IdempotencyRecords", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "InboxMessages",
            schema: "marketingintel",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OccurredOnUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                ProcessedOnUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Error = table.Column<string>(type: "nvarchar(max)", nullable: true),
                AttemptCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                LastAttemptAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                NextAttemptAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeadLetteredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                HandlerKey = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                ContractVersion = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                PayloadHash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                SourceModule = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CausationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Status = table.Column<byte>(type: "tinyint", nullable: true),
                LeaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LeaseUntilUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InboxMessages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "marketingintel",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OccurredOnUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                ProcessedOnUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Error = table.Column<string>(type: "nvarchar(max)", nullable: true),
                AttemptCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                LastAttemptAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                NextAttemptAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                DeadLetteredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                EventKind = table.Column<byte>(type: "tinyint", nullable: true),
                ContractVersion = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                Headers = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SourceModule = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                TargetModule = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Destination = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                RoutingKey = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CausationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ConfirmationMode = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                ConfirmationTimeout = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                Status = table.Column<byte>(type: "tinyint", nullable: true),
                ConfirmationAttemptCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ConfirmedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                LeaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LeaseUntilUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_ExpiresAtUtc",
            schema: "marketingintel",
            table: "IdempotencyRecords",
            column: "ExpiresAtUtc",
            filter: "[ExpiresAtUtc] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey",
            schema: "marketingintel",
            table: "IdempotencyRecords",
            columns: ["OperationName", "ScopeKey", "IdempotencyKey"],
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "marketingintel",
            table: "InboxMessages",
            columns: ["MessageId", "HandlerKey"],
            unique: true,
            filter: "[MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "marketingintel",
            table: "InboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] < 3")
            .Annotation("SqlServer:Include", (string[])["Status", "AttemptCount", "LeaseUntilUtc"]);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "marketingintel",
            table: "OutboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] IN (0,1,3,5)")
            .Annotation("SqlServer:Include", (string[])["Status", "EventKind", "LeaseUntilUtc", "AttemptCount", "ConfirmationAttemptCount"]);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedOnUtc",
            schema: "marketingintel",
            table: "OutboxMessages",
            column: "ProcessedOnUtc");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "marketingintel",
            table: "OutboxMessages",
            columns: ["Status", "NextAttemptAtUtc", "OccurredOnUtc"],
            filter: "[Status] IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [marketingintel].[InboxMessages] WITH (TABLOCKX, HOLDLOCK))
                OR EXISTS (SELECT 1 FROM [marketingintel].[OutboxMessages] WITH (TABLOCKX, HOLDLOCK))
                OR EXISTS (SELECT 1 FROM [marketingintel].[IdempotencyRecords] WITH (TABLOCKX, HOLDLOCK))
                THROW 51000, 'MarketingIntel messaging or receipt tables contain evidence. Back up and reconcile before rollback.', 1;
            """);

        migrationBuilder.DropTable(
            name: "IdempotencyRecords",
            schema: "marketingintel");

        migrationBuilder.DropTable(
            name: "InboxMessages",
            schema: "marketingintel");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "marketingintel");
    }
}
