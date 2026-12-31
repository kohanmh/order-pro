using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Notification.Infrastructure.Database.Migrations;
/// <inheritdoc />
public partial class UnifyNotificationInfrastructure : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF OBJECT_ID(N'notification.OutboxMessages', N'U') IS NOT NULL
                THROW 51401, 'Reconcile unexpected legacy Notification outbox schema before cutover.', 1;
            IF EXISTS (SELECT 1 FROM notification.InboxMessages WITH (TABLOCKX, HOLDLOCK)
                       WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
                THROW 51402, 'Drain pending legacy Notification inbox messages before cutover.', 1;
            IF EXISTS (SELECT 1 FROM notification.InboxMessages
                       WHERE Type=N'OrderPlacedNotificationRequestedIntegrationEvent'
                       AND (TRY_CONVERT(uniqueidentifier, JSON_VALUE(CASE WHEN ISJSON(Content)=1 THEN Content ELSE N'{}' END,N'$.Id')) IS NULL
                            OR TRY_CONVERT(uniqueidentifier, JSON_VALUE(CASE WHEN ISJSON(Content)=1 THEN Content ELSE N'{}' END,N'$.Id')) <> Id))
                THROW 51403, 'Reconcile invalid legacy Notification event IDs before cutover.', 1;
            IF SCHEMA_ID(N'notification_messaging_archive') IS NULL
                EXEC(N'CREATE SCHEMA [notification_messaging_archive]');
            SELECT Id, Type INTO notification_messaging_archive.InboxCutoverIds FROM notification.InboxMessages;
            ALTER SCHEMA notification_messaging_archive TRANSFER notification.InboxMessageConsumers;
            """);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "notification",
            table: "InboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "notification",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "notification",
            table: "InboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "notification",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "notification",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HandlerKey",
            schema: "notification",
            table: "InboxMessages",
            type: "nvarchar(160)",
            maxLength: 160,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "notification",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "notification",
            table: "InboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "MessageId",
            schema: "notification",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PayloadHash",
            schema: "notification",
            table: "InboxMessages",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "notification",
            table: "InboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "notification",
            table: "InboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "IdempotencyRecords",
            schema: "notification",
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
            name: "OutboxMessages",
            schema: "notification",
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

        migrationBuilder.Sql("""
            EXEC sys.sp_executesql N'
                UPDATE inbox
                SET MessageId=inbox.Id, EventId=inbox.Id, SourceModule=N''ordering'',
                    HandlerKey=N''notification.order-placed'',
                    Type=N''urn:message:OrderPro.Modules.Notification.IntegrationEvents:OrderPlacedNotificationRequestedIntegrationEvent'',
                    Status=CASE WHEN EXISTS (SELECT 1 FROM notification_messaging_archive.InboxMessageConsumers c
                        WHERE c.InboxMessageId=inbox.Id AND c.Name=N''OrderPlacedNotificationRequestedIntegrationEventHandler'') THEN 3
                        WHEN inbox.DeadLetteredAtUtc IS NOT NULL OR inbox.Error IS NOT NULL THEN 4 ELSE 3 END
                FROM notification.InboxMessages inbox WHERE inbox.Type=N''OrderPlacedNotificationRequestedIntegrationEvent'';
            ';
            """);
        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "notification",
            table: "InboxMessages",
            columns: ["MessageId", "HandlerKey"],
            unique: true,
            filter: "[MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "notification",
            table: "InboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] < 3")
            .Annotation("SqlServer:Include", (string[])["Status", "AttemptCount", "LeaseUntilUtc"]);

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_ExpiresAtUtc",
            schema: "notification",
            table: "IdempotencyRecords",
            column: "ExpiresAtUtc",
            filter: "[ExpiresAtUtc] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey",
            schema: "notification",
            table: "IdempotencyRecords",
            columns: ["OperationName", "ScopeKey", "IdempotencyKey"],
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "notification",
            table: "OutboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] IN (0,1,3,5)")
            .Annotation("SqlServer:Include", (string[])["Status", "EventKind", "LeaseUntilUtc", "AttemptCount", "ConfirmationAttemptCount"]);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedOnUtc",
            schema: "notification",
            table: "OutboxMessages",
            column: "ProcessedOnUtc");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "notification",
            table: "OutboxMessages",
            columns: ["Status", "NextAttemptAtUtc", "OccurredOnUtc"],
            filter: "[Status] IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM notification.InboxMessages inbox
                WHERE NOT EXISTS (SELECT 1 FROM notification_messaging_archive.InboxCutoverIds prior WHERE prior.Id=inbox.Id))
                OR EXISTS (SELECT 1 FROM notification.OutboxMessages)
                OR EXISTS (SELECT 1 FROM notification.IdempotencyRecords)
                THROW 51404, 'Rollback requires reconciliation because Notification has written unified history.', 1;
            UPDATE inbox SET Type=prior.Type FROM notification.InboxMessages inbox
                JOIN notification_messaging_archive.InboxCutoverIds prior ON inbox.Id=prior.Id;
            """);
        migrationBuilder.DropTable(
            name: "IdempotencyRecords",
            schema: "notification");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "notification");

        migrationBuilder.DropIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "notification",
            table: "InboxMessages");

        migrationBuilder.DropIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "notification",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "CausationId",
            schema: "notification",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "ContractVersion",
            schema: "notification",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "CorrelationId",
            schema: "notification",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "EventId",
            schema: "notification",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "HandlerKey",
            schema: "notification",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseId",
            schema: "notification",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseUntilUtc",
            schema: "notification",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "MessageId",
            schema: "notification",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "PayloadHash",
            schema: "notification",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "SourceModule",
            schema: "notification",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "Status",
            schema: "notification",
            table: "InboxMessages");

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "notification",
            table: "InboxMessages",
            type: "datetime2",
            nullable: false,
            oldClrType: typeof(DateTime),
            oldType: "datetime2",
            oldDefaultValueSql: "SYSUTCDATETIME()");

        migrationBuilder.Sql("""
            ALTER SCHEMA notification TRANSFER notification_messaging_archive.InboxMessageConsumers;
            DROP TABLE notification_messaging_archive.InboxCutoverIds;
            """);
    }
}
