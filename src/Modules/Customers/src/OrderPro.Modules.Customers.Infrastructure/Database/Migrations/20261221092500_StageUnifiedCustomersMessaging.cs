using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Customers.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class StageUnifiedCustomersMessaging : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (
                SELECT IdempotencyKey FROM customers.CustomerCreditLedgers
                WHERE IdempotencyKey <> N''
                GROUP BY IdempotencyKey HAVING COUNT(*) > 1
            )
                THROW 51000, 'Existing nonempty Customers ledger keys require reconciliation before creating the unique index.', 1;
            """);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "customers",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "customers",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationAttemptCount",
            schema: "customers",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationMode",
            schema: "customers",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationTimeout",
            schema: "customers",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAtUtc",
            schema: "customers",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "customers",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "customers",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Destination",
            schema: "customers",
            table: "OutboxMessages",
            type: "nvarchar(1024)",
            maxLength: 1024,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "customers",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "EventKind",
            schema: "customers",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Headers",
            schema: "customers",
            table: "OutboxMessages",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "customers",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "customers",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "PublishedAtUtc",
            schema: "customers",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RoutingKey",
            schema: "customers",
            table: "OutboxMessages",
            type: "nvarchar(255)",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "customers",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "customers",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TargetModule",
            schema: "customers",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "customers",
            table: "InboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "customers",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "customers",
            table: "InboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "customers",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "customers",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HandlerKey",
            schema: "customers",
            table: "InboxMessages",
            type: "nvarchar(160)",
            maxLength: 160,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "customers",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "customers",
            table: "InboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "MessageId",
            schema: "customers",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PayloadHash",
            schema: "customers",
            table: "InboxMessages",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "customers",
            table: "InboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "customers",
            table: "InboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "IdempotencyRecords",
            schema: "customers",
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

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "customers",
            table: "OutboxMessages",
            columns: ["Status", "NextAttemptAtUtc", "OccurredOnUtc"],
            filter: "[Status] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "customers",
            table: "InboxMessages",
            columns: ["MessageId", "HandlerKey"],
            unique: true,
            filter: "[MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "customers",
            table: "InboxMessages",
            columns: ["Status", "NextAttemptAtUtc", "OccurredOnUtc"],
            filter: "[Status] < 3");

        migrationBuilder.CreateIndex(
            name: "IX_CustomerCreditLedgers_IdempotencyKey",
            schema: "customers",
            table: "CustomerCreditLedgers",
            column: "IdempotencyKey",
            unique: true,
            filter: "[IdempotencyKey] <> N''");

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_ExpiresAtUtc",
            schema: "customers",
            table: "IdempotencyRecords",
            column: "ExpiresAtUtc",
            filter: "[ExpiresAtUtc] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey",
            schema: "customers",
            table: "IdempotencyRecords",
            columns: ["OperationName", "ScopeKey", "IdempotencyKey"],
            unique: true);

        migrationBuilder.Sql("""
            INSERT INTO customers.IdempotencyRecords
                (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResourceId, ResultVersion, CreatedAtUtc, CompletedAtUtc)
            SELECT r.Id, N'customers-mutation', N'module', TRIM(r.[Key]), r.Fingerprint, r.ResourceId, 1, r.CreatedAt, r.CreatedAt
            FROM customers.CustomerMutationReceipts r
            JOIN (
                SELECT TRIM([Key]) AS NormalizedKey FROM customers.CustomerMutationReceipts
                WHERE TRIM([Key]) <> N'' GROUP BY TRIM([Key]) HAVING COUNT(*) = 1
            ) candidates ON candidates.NormalizedKey = TRIM(r.[Key]);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM customers.InboxMessages WHERE Status IS NOT NULL)
                OR EXISTS (SELECT 1 FROM customers.OutboxMessages WHERE Status IS NOT NULL)
                OR EXISTS (
                    SELECT 1 FROM customers.IdempotencyRecords i
                    WHERE NOT EXISTS (SELECT 1 FROM customers.CustomerMutationReceipts r WHERE r.Id=i.Id
                       AND TRIM(r.[Key])=i.IdempotencyKey AND r.Fingerprint=i.Fingerprint AND r.ResourceId=i.ResourceId)
                )
                THROW 51001, 'Unified messaging already contains new data. Preserve and reconcile it before rollback.', 1;
            """);
        migrationBuilder.DropTable(
            name: "IdempotencyRecords",
            schema: "customers");

        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.DropIndex(
            name: "IX_InboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.DropIndex(
            name: "IX_CustomerCreditLedgers_IdempotencyKey",
            schema: "customers",
            table: "CustomerCreditLedgers");

        migrationBuilder.DropColumn(
            name: "CausationId",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmationAttemptCount",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmationMode",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmationTimeout",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmedAtUtc",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ContractVersion",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "CorrelationId",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Destination",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "EventId",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "EventKind",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Headers",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseId",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseUntilUtc",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "PublishedAtUtc",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "RoutingKey",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "SourceModule",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Status",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "TargetModule",
            schema: "customers",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "CausationId",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "ContractVersion",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "CorrelationId",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "EventId",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "HandlerKey",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseId",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseUntilUtc",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "MessageId",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "PayloadHash",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "SourceModule",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "Status",
            schema: "customers",
            table: "InboxMessages");

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "customers",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: false,
            oldClrType: typeof(DateTime),
            oldType: "datetime2",
            oldDefaultValueSql: "SYSUTCDATETIME()");

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "customers",
            table: "InboxMessages",
            type: "datetime2",
            nullable: false,
            oldClrType: typeof(DateTime),
            oldType: "datetime2",
            oldDefaultValueSql: "SYSUTCDATETIME()");
    }
}
