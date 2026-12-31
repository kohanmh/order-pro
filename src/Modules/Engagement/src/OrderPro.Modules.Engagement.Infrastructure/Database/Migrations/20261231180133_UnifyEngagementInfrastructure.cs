using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Engagement.Infrastructure.Database.Migrations;
/// <inheritdoc />
public partial class UnifyEngagementInfrastructure : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [engagement].[OutboxMessages] WITH (TABLOCKX, HOLDLOCK)
                       WHERE ProcessedOnUtc IS NULL OR DeadLetteredAtUtc IS NOT NULL)
                THROW 51601, 'Drain and reconcile all legacy Engagement outbox work before cutover.', 1;
            IF EXISTS (SELECT 1 FROM [engagement].[InboxMessages] WITH (TABLOCKX, HOLDLOCK)
                       WHERE ProcessedOnUtc IS NULL OR DeadLetteredAtUtc IS NOT NULL)
                THROW 51602, 'Drain and reconcile all legacy Engagement inbox work before cutover.', 1;
            IF SCHEMA_ID(N'engagement_messaging_archive') IS NULL
                EXEC(N'CREATE SCHEMA [engagement_messaging_archive]');
            SELECT Id INTO [engagement_messaging_archive].[OutboxCutoverIds] FROM [engagement].[OutboxMessages];
            SELECT Id INTO [engagement_messaging_archive].[InboxCutoverIds] FROM [engagement].[InboxMessages];
            ALTER SCHEMA [engagement_messaging_archive] TRANSFER [engagement].[OutboxMessageConsumers];
            ALTER SCHEMA [engagement_messaging_archive] TRANSFER [engagement].[InboxMessageConsumers];
            """);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "engagement",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "engagement",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationAttemptCount",
            schema: "engagement",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationMode",
            schema: "engagement",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationTimeout",
            schema: "engagement",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAtUtc",
            schema: "engagement",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "engagement",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "engagement",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Destination",
            schema: "engagement",
            table: "OutboxMessages",
            type: "nvarchar(1024)",
            maxLength: 1024,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "engagement",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "EventKind",
            schema: "engagement",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Headers",
            schema: "engagement",
            table: "OutboxMessages",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "engagement",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "engagement",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "PublishedAtUtc",
            schema: "engagement",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RoutingKey",
            schema: "engagement",
            table: "OutboxMessages",
            type: "nvarchar(255)",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "engagement",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "engagement",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TargetModule",
            schema: "engagement",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "engagement",
            table: "InboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "engagement",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "engagement",
            table: "InboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "engagement",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "engagement",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HandlerKey",
            schema: "engagement",
            table: "InboxMessages",
            type: "nvarchar(160)",
            maxLength: 160,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "engagement",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "engagement",
            table: "InboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "MessageId",
            schema: "engagement",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PayloadHash",
            schema: "engagement",
            table: "InboxMessages",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "engagement",
            table: "InboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "engagement",
            table: "InboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "IdempotencyRecords",
            schema: "engagement",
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

        // Legacy messages have already been processed. Retain ids and contents, mark terminal,
        // and do not re-dispatch them under the new protocol.
        migrationBuilder.Sql("""
            UPDATE [engagement].[OutboxMessages]
            SET EventId=Id, EventKind=0, SourceModule=N'engagement', Status=2;
            UPDATE [engagement].[InboxMessages]
            SET EventId=Id, MessageId=Id, SourceModule=N'legacy', HandlerKey=N'engagement.legacy', Status=3;
            """);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "engagement",
            table: "OutboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] IN (0,1,3,5)")
            .Annotation("SqlServer:Include", (string[])["Status", "EventKind", "LeaseUntilUtc", "AttemptCount", "ConfirmationAttemptCount"]);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "engagement",
            table: "OutboxMessages",
            columns: ["Status", "NextAttemptAtUtc", "OccurredOnUtc"],
            filter: "[Status] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "engagement",
            table: "InboxMessages",
            columns: ["MessageId", "HandlerKey"],
            unique: true,
            filter: "[MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "engagement",
            table: "InboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] < 3")
            .Annotation("SqlServer:Include", (string[])["Status", "AttemptCount", "LeaseUntilUtc"]);

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_ExpiresAtUtc",
            schema: "engagement",
            table: "IdempotencyRecords",
            column: "ExpiresAtUtc",
            filter: "[ExpiresAtUtc] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey",
            schema: "engagement",
            table: "IdempotencyRecords",
            columns: ["OperationName", "ScopeKey", "IdempotencyKey"],
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [engagement].[OutboxMessages] WITH (TABLOCKX, HOLDLOCK)
                       WHERE Id NOT IN (SELECT Id FROM [engagement_messaging_archive].[OutboxCutoverIds]))
               OR EXISTS (SELECT 1 FROM [engagement_messaging_archive].[OutboxCutoverIds] prior
                          WHERE NOT EXISTS (SELECT 1 FROM [engagement].[OutboxMessages] currentRow WHERE currentRow.Id=prior.Id))
               OR EXISTS (SELECT 1 FROM [engagement].[InboxMessages] WITH (TABLOCKX, HOLDLOCK)
                          WHERE Id NOT IN (SELECT Id FROM [engagement_messaging_archive].[InboxCutoverIds]))
               OR EXISTS (SELECT 1 FROM [engagement_messaging_archive].[InboxCutoverIds] prior
                          WHERE NOT EXISTS (SELECT 1 FROM [engagement].[InboxMessages] currentRow WHERE currentRow.Id=prior.Id))
               OR EXISTS (SELECT 1 FROM [engagement].[IdempotencyRecords] WITH (TABLOCKX, HOLDLOCK))
                THROW 51603, 'Rollback requires reconciliation because Engagement unified history has changed.', 1;
            ALTER SCHEMA [engagement] TRANSFER [engagement_messaging_archive].[OutboxMessageConsumers];
            ALTER SCHEMA [engagement] TRANSFER [engagement_messaging_archive].[InboxMessageConsumers];
            DROP TABLE [engagement_messaging_archive].[OutboxCutoverIds];
            DROP TABLE [engagement_messaging_archive].[InboxCutoverIds];
            """);

        migrationBuilder.DropTable(
            name: "IdempotencyRecords",
            schema: "engagement");

        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "engagement",
            table: "InboxMessages");

        migrationBuilder.DropIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "engagement",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "CausationId",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmationAttemptCount",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmationMode",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmationTimeout",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmedAtUtc",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ContractVersion",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "CorrelationId",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Destination",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "EventId",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "EventKind",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Headers",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseId",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseUntilUtc",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "PublishedAtUtc",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "RoutingKey",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "SourceModule",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Status",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "TargetModule",
            schema: "engagement",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "CausationId",
            schema: "engagement",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "ContractVersion",
            schema: "engagement",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "CorrelationId",
            schema: "engagement",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "EventId",
            schema: "engagement",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "HandlerKey",
            schema: "engagement",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseId",
            schema: "engagement",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseUntilUtc",
            schema: "engagement",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "MessageId",
            schema: "engagement",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "PayloadHash",
            schema: "engagement",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "SourceModule",
            schema: "engagement",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "Status",
            schema: "engagement",
            table: "InboxMessages");

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "engagement",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: false,
            oldClrType: typeof(DateTime),
            oldType: "datetime2",
            oldDefaultValueSql: "SYSUTCDATETIME()");

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "engagement",
            table: "InboxMessages",
            type: "datetime2",
            nullable: false,
            oldClrType: typeof(DateTime),
            oldType: "datetime2",
            oldDefaultValueSql: "SYSUTCDATETIME()");


}
}
