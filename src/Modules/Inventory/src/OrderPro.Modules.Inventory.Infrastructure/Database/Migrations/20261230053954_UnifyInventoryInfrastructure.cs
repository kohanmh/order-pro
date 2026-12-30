using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Inventory.Infrastructure.Database.Migrations;
/// <inheritdoc />
public partial class UnifyInventoryInfrastructure : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM inventory.OutboxMessages WITH (TABLOCKX, HOLDLOCK)
                       WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
                THROW 51221, 'Drain or reconcile pending legacy Inventory outbox messages before cutover.', 1;
            IF EXISTS (SELECT 1 FROM inventory.InboxMessages WITH (TABLOCKX, HOLDLOCK)
                       WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL
                         AND Type NOT IN (N'InventoryReservationRequestedIntegrationEvent', N'InventoryReleaseRequestedIntegrationEvent'))
                THROW 51222, 'Reconcile unrouted legacy Inventory inbox messages before cutover.', 1;
            IF EXISTS (SELECT Operation, IdempotencyKey FROM inventory.InventoryOperations WITH (TABLOCKX, HOLDLOCK)
                       GROUP BY Operation, IdempotencyKey HAVING COUNT_BIG(*) > 1)
                THROW 51223, 'Reconcile duplicate Inventory operation receipt keys before cutover.', 1;
            IF EXISTS (SELECT 1 FROM inventory.InventoryOperations
                       WHERE LEN(RequestFingerprint) <> 64 OR RequestFingerprint COLLATE Latin1_General_100_BIN2 LIKE N'%[^0-9A-Fa-f]%'
                         OR ResourceId = '00000000-0000-0000-0000-000000000000')
                THROW 51224, 'Reconcile invalid Inventory operation receipts before cutover.', 1;
            """);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "inventory",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "inventory",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationAttemptCount",
            schema: "inventory",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationMode",
            schema: "inventory",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationTimeout",
            schema: "inventory",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAtUtc",
            schema: "inventory",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "inventory",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "inventory",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Destination",
            schema: "inventory",
            table: "OutboxMessages",
            type: "nvarchar(1024)",
            maxLength: 1024,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "inventory",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "EventKind",
            schema: "inventory",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Headers",
            schema: "inventory",
            table: "OutboxMessages",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "inventory",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "inventory",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "PublishedAtUtc",
            schema: "inventory",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RoutingKey",
            schema: "inventory",
            table: "OutboxMessages",
            type: "nvarchar(255)",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "inventory",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "inventory",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TargetModule",
            schema: "inventory",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "inventory",
            table: "InboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "inventory",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "inventory",
            table: "InboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "inventory",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "inventory",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HandlerKey",
            schema: "inventory",
            table: "InboxMessages",
            type: "nvarchar(160)",
            maxLength: 160,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "inventory",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "inventory",
            table: "InboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "MessageId",
            schema: "inventory",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PayloadHash",
            schema: "inventory",
            table: "InboxMessages",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "inventory",
            table: "InboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "inventory",
            table: "InboxMessages",
            type: "tinyint",
            nullable: true);

        // Use an inner batch so idempotent deployment scripts compile after the columns exist.
        migrationBuilder.Sql("""
            EXEC sys.sp_executesql N'
                IF EXISTS (
                    SELECT 1 FROM inventory.InboxMessages inbox
                    CROSS APPLY (VALUES (TRY_CONVERT(uniqueidentifier,
                        JSON_VALUE(CASE WHEN ISJSON(inbox.Content) = 1 THEN inbox.Content ELSE N''{}'' END, ''$.Id''))))
                        payload(EventId)
                    WHERE inbox.Type IN (N''InventoryReservationRequestedIntegrationEvent'', N''InventoryReleaseRequestedIntegrationEvent'')
                      AND (payload.EventId IS NULL OR payload.EventId <> inbox.Id)
                )
                    THROW 51225, ''Reconcile invalid legacy Inventory inbox payloads before cutover.'', 1;

                UPDATE inbox
                SET MessageId = inbox.Id,
                    EventId = inbox.Id,
                    HandlerKey = route.HandlerKey,
                    SourceModule = N''ordering'',
                    Type = N''urn:message:OrderPro.Modules.Inventory.IntegrationEvents:'' + route.EventType,
                    Status = CASE WHEN receipt.InboxMessageId IS NOT NULL THEN 3
                                  WHEN inbox.DeadLetteredAtUtc IS NOT NULL THEN 4
                                  WHEN inbox.ProcessedOnUtc IS NOT NULL AND inbox.Error IS NOT NULL THEN 4
                                  WHEN inbox.ProcessedOnUtc IS NOT NULL THEN 3
                                  WHEN inbox.NextAttemptAtUtc IS NOT NULL THEN 2
                                  ELSE 0 END,
                    ProcessedOnUtc = CASE WHEN receipt.InboxMessageId IS NOT NULL
                                         THEN COALESCE(inbox.ProcessedOnUtc, inbox.OccurredOnUtc)
                                         ELSE inbox.ProcessedOnUtc END,
                    DeadLetteredAtUtc = CASE WHEN receipt.InboxMessageId IS NULL AND inbox.Error IS NOT NULL
                                           THEN COALESCE(inbox.DeadLetteredAtUtc, inbox.ProcessedOnUtc)
                                           ELSE inbox.DeadLetteredAtUtc END
                FROM inventory.InboxMessages inbox
                JOIN (VALUES
                    (N''InventoryReservationRequestedIntegrationEvent'', N''inventory.reservation-requested''),
                    (N''InventoryReleaseRequestedIntegrationEvent'', N''inventory.release-requested'')
                ) route(EventType, HandlerKey) ON route.EventType = inbox.Type
                LEFT JOIN inventory.InboxMessageConsumers receipt
                    ON receipt.InboxMessageId = inbox.Id AND receipt.Name = route.EventType + N''Handler'';
                ';

            IF SCHEMA_ID(N'inventory_messaging_archive') IS NULL
                EXEC(N'CREATE SCHEMA [inventory_messaging_archive]');
            ALTER SCHEMA inventory_messaging_archive TRANSFER inventory.InboxMessageConsumers;
            ALTER SCHEMA inventory_messaging_archive TRANSFER inventory.OutboxMessageConsumers;
            """);

        migrationBuilder.CreateTable(
            name: "IdempotencyRecords",
            schema: "inventory",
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

        migrationBuilder.Sql("""
            INSERT INTO inventory.IdempotencyRecords
                (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResourceId, Result, ResultVersion,
                 CreatedAtUtc, CompletedAtUtc, ExpiresAtUtc)
            SELECT Id, Operation, N'global', IdempotencyKey, RequestFingerprint, ResourceId, NULL, 1, CreatedAtUtc, CreatedAtUtc, NULL
            FROM inventory.InventoryOperations;
            ALTER SCHEMA inventory_messaging_archive TRANSFER inventory.InventoryOperations;
            """);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "inventory",
            table: "OutboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] IN (0,1,3,5)")
            .Annotation("SqlServer:Include", (string[])["Status", "EventKind", "LeaseUntilUtc", "AttemptCount", "ConfirmationAttemptCount"]);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "inventory",
            table: "OutboxMessages",
            columns: ["Status", "NextAttemptAtUtc", "OccurredOnUtc"],
            filter: "[Status] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "inventory",
            table: "InboxMessages",
            columns: ["MessageId", "HandlerKey"],
            unique: true,
            filter: "[MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "inventory",
            table: "InboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] < 3")
            .Annotation("SqlServer:Include", (string[])["Status", "AttemptCount", "LeaseUntilUtc"]);

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_ExpiresAtUtc",
            schema: "inventory",
            table: "IdempotencyRecords",
            column: "ExpiresAtUtc",
            filter: "[ExpiresAtUtc] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey",
            schema: "inventory",
            table: "IdempotencyRecords",
            columns: ["OperationName", "ScopeKey", "IdempotencyKey"],
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Inventory infrastructure cutover is forward-only. Restore the pre-cutover backup to roll back.");
}
