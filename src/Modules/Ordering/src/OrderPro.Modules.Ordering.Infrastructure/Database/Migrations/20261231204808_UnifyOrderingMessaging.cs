using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Ordering.Infrastructure.Database.Migrations;
/// <inheritdoc />
public partial class UnifyOrderingMessaging : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM ordering.OutboxMessages WITH (TABLOCKX, HOLDLOCK)
                       WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
                THROW 51261, 'Drain or reconcile pending legacy Ordering outbox messages before cutover.', 1;
            IF EXISTS (SELECT 1 FROM ordering.OutboxMessages WHERE DeadLetteredAtUtc IS NOT NULL AND ProcessedOnUtc IS NULL
                       AND Type NOT IN (N'OrderSubmittedDomainEvent', N'OrderCanceledDomainEvent', N'OrderCompletedDomainEvent'))
                THROW 51262, 'Reconcile unrouted dead-letter Ordering outbox messages before cutover.', 1;
            IF EXISTS (SELECT 1 FROM ordering.InboxMessages WITH (TABLOCKX, HOLDLOCK)
                       WHERE (ProcessedOnUtc IS NULL OR Error IS NOT NULL)
                         AND Type NOT IN (N'OrderCancellationRequestedIntegrationEvent', N'OrderCompletionRequestedIntegrationEvent'))
                THROW 51263, 'Reconcile unrouted legacy Ordering inbox messages before cutover.', 1;
            """);
        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "ordering",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "ordering",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationAttemptCount",
            schema: "ordering",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationMode",
            schema: "ordering",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationTimeout",
            schema: "ordering",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAtUtc",
            schema: "ordering",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "ordering",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "ordering",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Destination",
            schema: "ordering",
            table: "OutboxMessages",
            type: "nvarchar(1024)",
            maxLength: 1024,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "ordering",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "EventKind",
            schema: "ordering",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Headers",
            schema: "ordering",
            table: "OutboxMessages",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "ordering",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "ordering",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "PublishedAtUtc",
            schema: "ordering",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RoutingKey",
            schema: "ordering",
            table: "OutboxMessages",
            type: "nvarchar(255)",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "ordering",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "ordering",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TargetModule",
            schema: "ordering",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "ordering",
            table: "InboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "ordering",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "ordering",
            table: "InboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "ordering",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "ordering",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HandlerKey",
            schema: "ordering",
            table: "InboxMessages",
            type: "nvarchar(160)",
            maxLength: 160,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "ordering",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "ordering",
            table: "InboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "MessageId",
            schema: "ordering",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PayloadHash",
            schema: "ordering",
            table: "InboxMessages",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "ordering",
            table: "InboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "ordering",
            table: "InboxMessages",
            type: "tinyint",
            nullable: true);

        // Transform routed receipt identity; preserve original payloads and archived consumers.
        migrationBuilder.Sql("""
            EXEC sys.sp_executesql N'
                IF EXISTS (
                    SELECT 1 FROM ordering.InboxMessages m
                    CROSS APPLY (VALUES (TRY_CONVERT(uniqueidentifier,
                        JSON_VALUE(CASE WHEN ISJSON(m.Content) = 1 THEN m.Content ELSE N''{}'' END, ''$.Id'')))) payload(EventId)
                    WHERE m.Type IN (N''OrderCancellationRequestedIntegrationEvent'', N''OrderCompletionRequestedIntegrationEvent'')
                      AND (payload.EventId IS NULL OR payload.EventId <> m.Id))
                    THROW 51264, ''Reconcile invalid legacy Ordering inbox payloads.'', 1;

                IF EXISTS (
                    SELECT 1 FROM ordering.OutboxMessages m
                    CROSS APPLY (VALUES (TRY_CONVERT(uniqueidentifier,
                        JSON_VALUE(CASE WHEN ISJSON(m.Content) = 1 THEN m.Content ELSE N''{}'' END, ''$.Id'')))) payload(EventId)
                    WHERE m.Type IN (N''OrderSubmittedDomainEvent'', N''OrderCanceledDomainEvent'', N''OrderCompletedDomainEvent'')
                      AND (payload.EventId IS NULL OR payload.EventId <> m.Id))
                    THROW 51265, ''Reconcile invalid legacy Ordering outbox payloads.'', 1;

                UPDATE inbox
                SET MessageId = inbox.Id, EventId = inbox.Id,
                    HandlerKey = route.HandlerKey, SourceModule = N''ordering'',
                    Type = N''urn:message:OrderPro.Modules.Ordering.IntegrationEvents:'' + route.EventType,
                    Status = CASE WHEN receipt.InboxMessageId IS NOT NULL THEN 3
                                  WHEN inbox.DeadLetteredAtUtc IS NOT NULL OR (inbox.ProcessedOnUtc IS NOT NULL AND inbox.Error IS NOT NULL) THEN 4
                                  WHEN inbox.ProcessedOnUtc IS NOT NULL THEN 3
                                  WHEN inbox.NextAttemptAtUtc IS NOT NULL THEN 2 ELSE 0 END,
                    ProcessedOnUtc = CASE WHEN receipt.InboxMessageId IS NOT NULL
                                         THEN COALESCE(inbox.ProcessedOnUtc, inbox.OccurredOnUtc) ELSE inbox.ProcessedOnUtc END,
                    DeadLetteredAtUtc = CASE WHEN receipt.InboxMessageId IS NULL AND inbox.Error IS NOT NULL
                                           THEN COALESCE(inbox.DeadLetteredAtUtc, inbox.ProcessedOnUtc) ELSE inbox.DeadLetteredAtUtc END
                FROM ordering.InboxMessages inbox
                JOIN (VALUES
                    (N''OrderCancellationRequestedIntegrationEvent'', N''ordering.cancellation-requested''),
                    (N''OrderCompletionRequestedIntegrationEvent'', N''ordering.completion-requested'')
                ) route(EventType, HandlerKey) ON route.EventType = inbox.Type
                LEFT JOIN ordering.InboxMessageConsumers receipt
                    ON receipt.InboxMessageId = inbox.Id AND receipt.Name = route.EventType + N''Handler'';

                UPDATE m
                SET EventId = m.Id, EventKind = 0, SourceModule = N''ordering'',
                    Type = N''OrderPro.Modules.Ordering.Domain.Orders.Events.'' + m.Type,
                    Status = CASE WHEN receipt.OutboxMessageId IS NOT NULL OR m.ProcessedOnUtc IS NOT NULL THEN 2 ELSE 6 END,
                    ProcessedOnUtc = CASE WHEN receipt.OutboxMessageId IS NOT NULL
                                         THEN COALESCE(m.ProcessedOnUtc, m.OccurredOnUtc) ELSE m.ProcessedOnUtc END
                FROM ordering.OutboxMessages m
                LEFT JOIN ordering.OutboxMessageConsumers receipt
                    ON receipt.OutboxMessageId = m.Id AND receipt.Name = m.Type + N''Handler''
                WHERE m.Type IN (N''OrderSubmittedDomainEvent'', N''OrderCanceledDomainEvent'', N''OrderCompletedDomainEvent'');
            ';
            IF SCHEMA_ID(N'ordering_messaging_archive') IS NULL
                EXEC(N'CREATE SCHEMA ordering_messaging_archive');
            ALTER SCHEMA ordering_messaging_archive TRANSFER ordering.InboxMessageConsumers;
            ALTER SCHEMA ordering_messaging_archive TRANSFER ordering.OutboxMessageConsumers;
            """);
        migrationBuilder.CreateTable(
            name: "IdempotencyRecords",
            schema: "ordering",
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
            schema: "ordering",
            table: "OutboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] IN (0,1,3,5)")
            .Annotation("SqlServer:Include", (string[])["Status", "EventKind", "LeaseUntilUtc", "AttemptCount", "ConfirmationAttemptCount"]);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "ordering",
            table: "OutboxMessages",
            columns: ["Status", "NextAttemptAtUtc", "OccurredOnUtc"],
            filter: "[Status] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "ordering",
            table: "InboxMessages",
            columns: ["MessageId", "HandlerKey"],
            unique: true,
            filter: "[MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "ordering",
            table: "InboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] < 3")
            .Annotation("SqlServer:Include", (string[])["Status", "AttemptCount", "LeaseUntilUtc"]);

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_ExpiresAtUtc",
            schema: "ordering",
            table: "IdempotencyRecords",
            column: "ExpiresAtUtc",
            filter: "[ExpiresAtUtc] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey",
            schema: "ordering",
            table: "IdempotencyRecords",
            columns: ["OperationName", "ScopeKey", "IdempotencyKey"],
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Ordering messaging cutover is forward-only. Restore the pre-cutover backup to roll back.");
}
