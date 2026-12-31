using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Finance.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class UnifyFinanceInfrastructure : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM finance.OutboxMessages WITH (TABLOCKX, HOLDLOCK)
                       WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
                THROW 51301, 'Drain or reconcile pending Finance outbox messages before cutover.', 1;
            IF EXISTS (SELECT 1 FROM finance.InboxMessages WITH (TABLOCKX, HOLDLOCK)
                       WHERE ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
                THROW 51302, 'Drain or reconcile pending Finance inbox messages before cutover.', 1;
            IF EXISTS (SELECT Operation, IdempotencyKey FROM finance.FinanceMutationReceipts WITH (TABLOCKX, HOLDLOCK)
                       GROUP BY Operation, IdempotencyKey HAVING COUNT_BIG(*) > 1)
                THROW 51303, 'Reconcile ambiguous Finance receipt identities before cutover.', 1;
            IF EXISTS (SELECT 1 FROM finance.FinanceMutationReceipts
                       WHERE Operation NOT IN (N'void_invoice', N'void_credit_note', N'issue_credit_note')
                         OR LEN(LTRIM(RTRIM(IdempotencyKey)))=0
                         OR DATALENGTH(IdempotencyKey)<>DATALENGTH(LTRIM(RTRIM(IdempotencyKey)))
                         OR LEN(Fingerprint)<>64 OR Fingerprint COLLATE Latin1_General_100_BIN2 LIKE N'%[^0-9a-f]%'
                         OR ResourceId='00000000-0000-0000-0000-000000000000')
                THROW 51304, 'Reconcile unsupported Finance receipt evidence before cutover.', 1;
            IF SCHEMA_ID(N'finance_messaging_archive') IS NULL
                EXEC(N'CREATE SCHEMA [finance_messaging_archive]');
            SELECT Id, Type INTO finance_messaging_archive.InboxCutoverIds FROM finance.InboxMessages;
            SELECT Id INTO finance_messaging_archive.OutboxCutoverIds FROM finance.OutboxMessages;
            ALTER SCHEMA finance_messaging_archive TRANSFER finance.OutboxMessageConsumers;
            ALTER SCHEMA finance_messaging_archive TRANSFER finance.InboxMessageConsumers;
            ALTER SCHEMA finance_messaging_archive TRANSFER finance.FinanceMutationReceipts;
            """);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "finance",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "finance",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationAttemptCount",
            schema: "finance",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationMode",
            schema: "finance",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmationTimeout",
            schema: "finance",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAtUtc",
            schema: "finance",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "finance",
            table: "OutboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "finance",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Destination",
            schema: "finance",
            table: "OutboxMessages",
            type: "nvarchar(1024)",
            maxLength: 1024,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "finance",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "EventKind",
            schema: "finance",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Headers",
            schema: "finance",
            table: "OutboxMessages",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "finance",
            table: "OutboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "finance",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "PublishedAtUtc",
            schema: "finance",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RoutingKey",
            schema: "finance",
            table: "OutboxMessages",
            type: "nvarchar(255)",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "finance",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "finance",
            table: "OutboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TargetModule",
            schema: "finance",
            table: "OutboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "finance",
            table: "InboxMessages",
            type: "datetime2",
            nullable: false,
            defaultValueSql: "SYSUTCDATETIME()",
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<Guid>(
            name: "CausationId",
            schema: "finance",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ContractVersion",
            schema: "finance",
            table: "InboxMessages",
            type: "int",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<Guid>(
            name: "CorrelationId",
            schema: "finance",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "EventId",
            schema: "finance",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HandlerKey",
            schema: "finance",
            table: "InboxMessages",
            type: "nvarchar(160)",
            maxLength: 160,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "LeaseId",
            schema: "finance",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "LeaseUntilUtc",
            schema: "finance",
            table: "InboxMessages",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "MessageId",
            schema: "finance",
            table: "InboxMessages",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PayloadHash",
            schema: "finance",
            table: "InboxMessages",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceModule",
            schema: "finance",
            table: "InboxMessages",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<byte>(
            name: "Status",
            schema: "finance",
            table: "InboxMessages",
            type: "tinyint",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "IdempotencyRecords",
            schema: "finance",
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
            EXEC sys.sp_executesql N'
                INSERT INTO finance.IdempotencyRecords
                    (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResourceId, Result, ResultVersion, CreatedAtUtc, CompletedAtUtc, ExpiresAtUtc)
                SELECT Id, Operation, N''global'', IdempotencyKey, Fingerprint, ResourceId, NULL, 1, CreatedAtUtc, CreatedAtUtc, NULL
                FROM finance_messaging_archive.FinanceMutationReceipts;

                IF EXISTS (SELECT 1 FROM finance.InboxMessages
                           WHERE Type=N''InvoiceIssuanceRequestedIntegrationEvent''
                             AND ISNULL(TRY_CONVERT(uniqueidentifier,
                               JSON_VALUE(CASE WHEN ISJSON(Content)=1 THEN Content ELSE N''{}'' END, N''$.Id'')),
                               CONVERT(uniqueidentifier, N''00000000-0000-0000-0000-000000000000'')) <> Id)
                    THROW 51305, ''Reconcile legacy Finance invoice inbox EventId values before cutover.'', 1;

                UPDATE inbox
                SET MessageId=inbox.Id, EventId=inbox.Id, SourceModule=N''ordering'',
                    HandlerKey=N''finance.invoice-issuance-requested'',
                    Type=N''urn:message:OrderPro.Modules.Finance.IntegrationEvents:InvoiceIssuanceRequestedIntegrationEvent'',
                    Status=CASE WHEN EXISTS (SELECT 1 FROM finance_messaging_archive.InboxMessageConsumers c
                        WHERE c.InboxMessageId=inbox.Id AND c.Name=N''InvoiceIssuanceRequestedIntegrationEventHandler'') THEN 3
                      WHEN inbox.DeadLetteredAtUtc IS NOT NULL OR inbox.Error IS NOT NULL THEN 4 ELSE 3 END
                FROM finance.InboxMessages inbox WHERE inbox.Type=N''InvoiceIssuanceRequestedIntegrationEvent'';
            ';
            """);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "finance",
            table: "OutboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] IN (0,1,3,5)")
            .Annotation("SqlServer:Include", (string[])["Status", "EventKind", "LeaseUntilUtc", "AttemptCount", "ConfirmationAttemptCount"]);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "finance",
            table: "OutboxMessages",
            columns: ["Status", "NextAttemptAtUtc", "OccurredOnUtc"],
            filter: "[Status] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "finance",
            table: "InboxMessages",
            columns: ["MessageId", "HandlerKey"],
            unique: true,
            filter: "[MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "finance",
            table: "InboxMessages",
            columns: ["NextAttemptAtUtc", "OccurredOnUtc", "Id"],
            filter: "[Status] < 3")
            .Annotation("SqlServer:Include", (string[])["Status", "AttemptCount", "LeaseUntilUtc"]);

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_ExpiresAtUtc",
            schema: "finance",
            table: "IdempotencyRecords",
            column: "ExpiresAtUtc",
            filter: "[ExpiresAtUtc] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey",
            schema: "finance",
            table: "IdempotencyRecords",
            columns: ["OperationName", "ScopeKey", "IdempotencyKey"],
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM finance.InboxMessages inbox WHERE NOT EXISTS
                       (SELECT 1 FROM finance_messaging_archive.InboxCutoverIds prior WHERE prior.Id=inbox.Id))
                OR EXISTS (SELECT 1 FROM finance.OutboxMessages outbox WHERE NOT EXISTS
                       (SELECT 1 FROM finance_messaging_archive.OutboxCutoverIds prior WHERE prior.Id=outbox.Id))
                OR EXISTS (SELECT 1 FROM finance.IdempotencyRecords receipt WHERE NOT EXISTS
                       (SELECT 1 FROM finance_messaging_archive.FinanceMutationReceipts prior WHERE prior.Id=receipt.Id))
                THROW 51306, 'Rollback requires reconciliation because Finance has written unified history.', 1;
            UPDATE inbox SET Type=prior.Type FROM finance.InboxMessages inbox
            JOIN finance_messaging_archive.InboxCutoverIds prior ON inbox.Id=prior.Id;
            ALTER SCHEMA finance TRANSFER finance_messaging_archive.FinanceMutationReceipts;
            ALTER SCHEMA finance TRANSFER finance_messaging_archive.InboxMessageConsumers;
            ALTER SCHEMA finance TRANSFER finance_messaging_archive.OutboxMessageConsumers;
            DROP TABLE finance_messaging_archive.InboxCutoverIds;
            DROP TABLE finance_messaging_archive.OutboxCutoverIds;
            """);

        migrationBuilder.DropTable(
            name: "IdempotencyRecords",
            schema: "finance");

        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropIndex(
            name: "IX_InboxMessages_MessageId_HandlerKey",
            schema: "finance",
            table: "InboxMessages");

        migrationBuilder.DropIndex(
            name: "IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id",
            schema: "finance",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "CausationId",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmationAttemptCount",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmationMode",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmationTimeout",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ConfirmedAtUtc",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ContractVersion",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "CorrelationId",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Destination",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "EventId",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "EventKind",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Headers",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseId",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseUntilUtc",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "PublishedAtUtc",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "RoutingKey",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "SourceModule",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Status",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "TargetModule",
            schema: "finance",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "CausationId",
            schema: "finance",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "ContractVersion",
            schema: "finance",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "CorrelationId",
            schema: "finance",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "EventId",
            schema: "finance",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "HandlerKey",
            schema: "finance",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseId",
            schema: "finance",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "LeaseUntilUtc",
            schema: "finance",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "MessageId",
            schema: "finance",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "PayloadHash",
            schema: "finance",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "SourceModule",
            schema: "finance",
            table: "InboxMessages");

        migrationBuilder.DropColumn(
            name: "Status",
            schema: "finance",
            table: "InboxMessages");

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "finance",
            table: "OutboxMessages",
            type: "datetime2",
            nullable: false,
            oldClrType: typeof(DateTime),
            oldType: "datetime2",
            oldDefaultValueSql: "SYSUTCDATETIME()");

        migrationBuilder.AlterColumn<DateTime>(
            name: "OccurredOnUtc",
            schema: "finance",
            table: "InboxMessages",
            type: "datetime2",
            nullable: false,
            oldClrType: typeof(DateTime),
            oldType: "datetime2",
            oldDefaultValueSql: "SYSUTCDATETIME()");
    }
}
