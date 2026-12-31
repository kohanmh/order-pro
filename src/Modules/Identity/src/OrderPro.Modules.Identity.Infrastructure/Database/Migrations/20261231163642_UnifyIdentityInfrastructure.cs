using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Identity.Infrastructure.Database.Migrations;
/// <inheritdoc />
public partial class UnifyIdentityInfrastructure : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [identity].[OutboxMessages] WITH (TABLOCKX, HOLDLOCK)
                       WHERE ProcessedOnUtc IS NULL OR DeadLetteredAtUtc IS NOT NULL)
                THROW 51501, 'Drain and reconcile all legacy Identity outbox work before cutover.', 1;
            IF EXISTS (SELECT 1 FROM [identity].[InboxMessages] WITH (TABLOCKX, HOLDLOCK)
                       WHERE ProcessedOnUtc IS NULL OR DeadLetteredAtUtc IS NOT NULL)
                THROW 51502, 'Drain and reconcile all legacy Identity inbox work before cutover.', 1;
            IF SCHEMA_ID(N'identity_messaging_archive') IS NULL
                EXEC(N'CREATE SCHEMA [identity_messaging_archive]');
            SELECT Id INTO [identity_messaging_archive].[OutboxCutoverIds] FROM [identity].[OutboxMessages];
            SELECT Id INTO [identity_messaging_archive].[InboxCutoverIds] FROM [identity].[InboxMessages];
            ALTER SCHEMA [identity_messaging_archive] TRANSFER [identity].[OutboxMessageConsumers];
            ALTER SCHEMA [identity_messaging_archive] TRANSFER [identity].[InboxMessageConsumers];
            """);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "identity",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "identity",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationAttemptCount",
            schema: "identity",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationMode",
            schema: "identity",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationTimeout",
            schema: "identity",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAtUtc",
            schema: "identity",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "identity",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "identity",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Destination",
            schema: "identity",
            table: "OutboxMessages",
            type: "nvarchar(1024)",
            maxLength: 1024,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "identity",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "EventKind",
            schema: "identity",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Headers",
            schema: "identity",
            table: "OutboxMessages",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "identity",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "identity",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "PublishedAtUtc",
            schema: "identity",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RoutingKey",
            schema: "identity",
            table: "OutboxMessages",
            type: "nvarchar(255)",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "identity",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "identity",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TargetModule",
            schema: "identity",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "identity",
            table: "InboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "identity",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "identity",
            table: "InboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "identity",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "identity",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HandlerKey",
            schema: "identity",
            table: "InboxMessages",
            type: "nvarchar(160)",
            maxLength: 160,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "identity",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "identity",
            table: "InboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "MessageId",
            schema: "identity",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PayloadHash",
            schema: "identity",
            table: "InboxMessages",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "identity",
            table: "InboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "identity",
            table: "InboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "IdempotencyRecords",
            schema: "identity",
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
            UPDATE [identity].[OutboxMessages]
            SET EventId=Id, EventKind=0, SourceModule=N'identity', Status=2;
            UPDATE [identity].[InboxMessages]
            SET EventId=Id, MessageId=Id, SourceModule=N'legacy', HandlerKey=N'identity.legacy', Status=3;
            """);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "identity",
            table: "OutboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] IN (0,1,3,5)")
            .Annotation("SqlServer:Include", (string[])["Status", "EventKind", "LeaseUntilUtc", "AttemptCount", "ConfirmationAttemptCount"]);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "identity",
            table: "OutboxMessages",
            columns: ["Status", "NextAttemptAtUtc", "OccurredOnUtc"],
            filter: "[Status] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "identity",
            table: "InboxMessages",
            columns: ["MessageId", "HandlerKey"],
            unique: true,
            filter: "[MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "identity",
            table: "InboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] < 3")
            .Annotation("SqlServer:Include", (string[])["Status", "AttemptCount", "LeaseUntilUtc"]);

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_ExpiresAtUtc",
            schema: "identity",
            table: "IdempotencyRecords",
            column: "ExpiresAtUtc",
            filter: "[ExpiresAtUtc] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey",
            schema: "identity",
            table: "IdempotencyRecords",
            columns: ["OperationName", "ScopeKey", "IdempotencyKey"],
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [identity].[OutboxMessages] WITH (TABLOCKX, HOLDLOCK)
                       WHERE Id NOT IN (SELECT Id FROM [identity_messaging_archive].[OutboxCutoverIds]))
               OR EXISTS (SELECT 1 FROM [identity_messaging_archive].[OutboxCutoverIds] prior
                          WHERE NOT EXISTS (SELECT 1 FROM [identity].[OutboxMessages] currentRow WHERE currentRow.Id=prior.Id))
               OR EXISTS (SELECT 1 FROM [identity].[InboxMessages] WITH (TABLOCKX, HOLDLOCK)
                          WHERE Id NOT IN (SELECT Id FROM [identity_messaging_archive].[InboxCutoverIds]))
               OR EXISTS (SELECT 1 FROM [identity_messaging_archive].[InboxCutoverIds] prior
                          WHERE NOT EXISTS (SELECT 1 FROM [identity].[InboxMessages] currentRow WHERE currentRow.Id=prior.Id))
               OR EXISTS (SELECT 1 FROM [identity].[IdempotencyRecords] WITH (TABLOCKX, HOLDLOCK))
                THROW 51503, 'Rollback requires reconciliation because Identity unified history has changed.', 1;
            ALTER SCHEMA [identity] TRANSFER [identity_messaging_archive].[OutboxMessageConsumers];
            ALTER SCHEMA [identity] TRANSFER [identity_messaging_archive].[InboxMessageConsumers];
            DROP TABLE [identity_messaging_archive].[OutboxCutoverIds];
            DROP TABLE [identity_messaging_archive].[InboxCutoverIds];
            """);

        migrationBuilder.DropTable(
            name: "IdempotencyRecords",
            schema: "identity");

        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "identity",
            table: "InboxMessages");

        migrationBuilder.DropIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "identity",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "CausationId",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmationAttemptCount",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmationMode",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmationTimeout",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmedAtUtc",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ContractVersion",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "CorrelationId",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Destination",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "EventId",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "EventKind",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Headers",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseId",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseUntilUtc",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "PublishedAtUtc",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "RoutingKey",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "SourceModule",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Status",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "TargetModule",
            schema: "identity",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "CausationId",
            schema: "identity",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "ContractVersion",
            schema: "identity",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "CorrelationId",
            schema: "identity",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "EventId",
            schema: "identity",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "HandlerKey",
            schema: "identity",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseId",
            schema: "identity",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseUntilUtc",
            schema: "identity",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "MessageId",
            schema: "identity",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "PayloadHash",
            schema: "identity",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "SourceModule",
            schema: "identity",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "Status",
            schema: "identity",
            table: "InboxMessages");

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "identity",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: false,
            oldClrType: typeof(DateTime),
            oldType: "datetime2",
            oldDefaultValueSql: "SYSUTCDATETIME()");

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "identity",
            table: "InboxMessages",
            type: "datetime2",
            nullable: false,
            oldClrType: typeof(DateTime),
            oldType: "datetime2",
            oldDefaultValueSql: "SYSUTCDATETIME()");


}
}
