using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Catalog.Infrastructure.Database.Migrations;
/// <inheritdoc />
public partial class UnifyCatalogMessaging : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM catalog.OutboxMessages WITH (TABLOCKX, HOLDLOCK)
                       WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
                THROW 51201, 'Drain or reconcile pending legacy Catalog outbox messages before cutover.', 1;

            IF EXISTS (SELECT 1 FROM catalog.InboxMessages WITH (TABLOCKX, HOLDLOCK)
                       WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL
                         AND Type NOT IN (N'VendorProductCreatedIntegrationEvent', N'VendorProductUpdatedIntegrationEvent',
                                          N'VendorProductArchivedIntegrationEvent'))
                THROW 51202, 'Reconcile unrouted legacy Catalog inbox messages before cutover.', 1;
            """);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "catalog",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "catalog",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationAttemptCount",
            schema: "catalog",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationMode",
            schema: "catalog",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationTimeout",
            schema: "catalog",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAtUtc",
            schema: "catalog",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "catalog",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "catalog",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Destination",
            schema: "catalog",
            table: "OutboxMessages",
            type: "nvarchar(1024)",
            maxLength: 1024,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "catalog",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "EventKind",
            schema: "catalog",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Headers",
            schema: "catalog",
            table: "OutboxMessages",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "catalog",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "catalog",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "PublishedAtUtc",
            schema: "catalog",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RoutingKey",
            schema: "catalog",
            table: "OutboxMessages",
            type: "nvarchar(255)",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "catalog",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "catalog",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TargetModule",
            schema: "catalog",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "catalog",
            table: "InboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "catalog",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "catalog",
            table: "InboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "catalog",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "catalog",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HandlerKey",
            schema: "catalog",
            table: "InboxMessages",
            type: "nvarchar(160)",
            maxLength: 160,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "catalog",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "catalog",
            table: "InboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "MessageId",
            schema: "catalog",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PayloadHash",
            schema: "catalog",
            table: "InboxMessages",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "catalog",
            table: "InboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "catalog",
            table: "InboxMessages",
            type: "tinyint",
            nullable: true);

        // Use an inner batch so idempotent deployment scripts compile after the columns exist.
        migrationBuilder.Sql("""
            EXEC sys.sp_executesql N'
                IF EXISTS (
                    SELECT 1 FROM catalog.InboxMessages inbox
                    CROSS APPLY (VALUES (TRY_CONVERT(uniqueidentifier,
                        JSON_VALUE(CASE WHEN ISJSON(inbox.Content) = 1 THEN inbox.Content ELSE N''{}'' END, ''$.Id''))))
                        payload(EventId)
                    WHERE inbox.Type IN (N''VendorProductCreatedIntegrationEvent'', N''VendorProductUpdatedIntegrationEvent'',
                                         N''VendorProductArchivedIntegrationEvent'')
                      AND (payload.EventId IS NULL OR payload.EventId <> inbox.Id)
                )
                    THROW 51203, ''Reconcile invalid legacy Catalog inbox payloads before cutover.'', 1;

                UPDATE inbox
                SET MessageId = inbox.Id,
                    EventId = inbox.Id,
                    HandlerKey = route.HandlerKey,
                    SourceModule = N''pricing'',
                    Type = N''urn:message:OrderPro.Modules.Pricing.IntegrationEvents:'' + route.EventType,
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
                FROM catalog.InboxMessages inbox
                JOIN (VALUES
                    (N''VendorProductCreatedIntegrationEvent'', N''catalog.vendor-product-created''),
                    (N''VendorProductUpdatedIntegrationEvent'', N''catalog.vendor-product-updated''),
                    (N''VendorProductArchivedIntegrationEvent'', N''catalog.vendor-product-archived'')
                ) route(EventType, HandlerKey) ON route.EventType = inbox.Type
                LEFT JOIN catalog.InboxMessageConsumers receipt
                    ON receipt.InboxMessageId = inbox.Id AND receipt.Name = route.EventType + N''Handler'';
                ';

            IF SCHEMA_ID(N'catalog_messaging_archive') IS NULL
                EXEC(N'CREATE SCHEMA [catalog_messaging_archive]');
            ALTER SCHEMA catalog_messaging_archive TRANSFER catalog.InboxMessageConsumers;
            ALTER SCHEMA catalog_messaging_archive TRANSFER catalog.OutboxMessageConsumers;
            """);

        migrationBuilder.CreateTable(
            name: "IdempotencyRecords",
            schema: "catalog",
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
            name: "IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "catalog",
            table: "OutboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] IN (0,1,3,5)")
            .Annotation("SqlServer:Include", (string[])["Status", "EventKind", "LeaseUntilUtc", "AttemptCount", "ConfirmationAttemptCount"]);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "catalog",
            table: "OutboxMessages",
            columns: ["Status", "NextAttemptAtUtc", "OccurredOnUtc"],
            filter: "[Status] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "catalog",
            table: "InboxMessages",
            columns: ["MessageId", "HandlerKey"],
            unique: true,
            filter: "[MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "catalog",
            table: "InboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] < 3")
            .Annotation("SqlServer:Include", (string[])["Status", "AttemptCount", "LeaseUntilUtc"]);

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_ExpiresAtUtc",
            schema: "catalog",
            table: "IdempotencyRecords",
            column: "ExpiresAtUtc",
            filter: "[ExpiresAtUtc] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey",
            schema: "catalog",
            table: "IdempotencyRecords",
            columns: ["OperationName", "ScopeKey", "IdempotencyKey"],
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Catalog messaging cutover is forward-only. Restore the pre-cutover backup to roll back.");
}
