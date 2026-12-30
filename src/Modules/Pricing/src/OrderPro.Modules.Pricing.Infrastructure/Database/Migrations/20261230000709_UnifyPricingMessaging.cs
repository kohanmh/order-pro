using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Pricing.Infrastructure.Database.Migrations;
/// <inheritdoc />
public partial class UnifyPricingMessaging : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            -- Preserve every legacy outbox row and consumer receipt. The old worker
            -- must be drained or reconciled before the new worker can take ownership.
            IF EXISTS (SELECT 1 FROM pricing.OutboxMessages WITH (TABLOCKX, HOLDLOCK)
                       WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
                THROW 51211, 'Drain or reconcile pending legacy Pricing outbox messages before cutover.', 1;
            IF SCHEMA_ID(N'pricing_messaging_archive') IS NULL
                EXEC(N'CREATE SCHEMA [pricing_messaging_archive]');
            ALTER SCHEMA pricing_messaging_archive TRANSFER pricing.OutboxMessageConsumers;
            """);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "pricing",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "pricing",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationAttemptCount",
            schema: "pricing",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationMode",
            schema: "pricing",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationTimeout",
            schema: "pricing",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAtUtc",
            schema: "pricing",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "pricing",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "pricing",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Destination",
            schema: "pricing",
            table: "OutboxMessages",
            type: "nvarchar(1024)",
            maxLength: 1024,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "pricing",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "EventKind",
            schema: "pricing",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Headers",
            schema: "pricing",
            table: "OutboxMessages",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "pricing",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "pricing",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "PublishedAtUtc",
            schema: "pricing",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RoutingKey",
            schema: "pricing",
            table: "OutboxMessages",
            type: "nvarchar(255)",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "pricing",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "pricing",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TargetModule",
            schema: "pricing",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "IdempotencyRecords",
            schema: "pricing",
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
            schema: "pricing",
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

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "pricing",
            table: "OutboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] IN (0,1,3,5)")
            .Annotation("SqlServer:Include", (string[])["Status", "EventKind", "LeaseUntilUtc", "AttemptCount", "ConfirmationAttemptCount"]);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "pricing",
            table: "OutboxMessages",
            columns: ["Status", "NextAttemptAtUtc", "OccurredOnUtc"],
            filter: "[Status] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_ExpiresAtUtc",
            schema: "pricing",
            table: "IdempotencyRecords",
            column: "ExpiresAtUtc",
            filter: "[ExpiresAtUtc] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey",
            schema: "pricing",
            table: "IdempotencyRecords",
            columns: ["OperationName", "ScopeKey", "IdempotencyKey"],
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "pricing",
            table: "InboxMessages",
            columns: ["MessageId", "HandlerKey"],
            unique: true,
            filter: "[MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "pricing",
            table: "InboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] < 3")
            .Annotation("SqlServer:Include", (string[])["Status", "AttemptCount", "LeaseUntilUtc"]);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Pricing messaging cutover is forward-only. Restore the pre-cutover backup to roll back.");
}
