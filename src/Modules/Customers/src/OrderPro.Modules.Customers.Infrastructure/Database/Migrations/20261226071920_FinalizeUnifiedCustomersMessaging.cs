using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Customers.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class FinalizeUnifiedCustomersMessaging : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Populated databases must use the existing, separately approved archive review.
        // Transfer empty compatibility tables here so fresh migration streams also reach the final schema.
        migrationBuilder.Sql("""
            SET XACT_ABORT ON;
            DECLARE @active int, @archived int;
            SELECT @active = COUNT(CASE WHEN schema_id = SCHEMA_ID(N'customers') THEN 1 END),
                   @archived = COUNT(CASE WHEN schema_id = SCHEMA_ID(N'customers_messaging_archive') THEN 1 END)
            FROM sys.tables
            WHERE name IN (N'InboxMessageConsumers', N'OutboxMessageConsumers', N'ModuleOutboxMessages',
                           N'OutboxMessage', N'InboxState', N'OutboxState', N'CustomerMutationReceipts');

            IF @active <> 0 OR @archived <> 7
            BEGIN
                IF @active <> 7 OR @archived <> 0
                    THROW 51006, 'Customers compatibility tables are not in a complete active or archived state.', 1;

                EXEC sys.sp_executesql N'
                    IF EXISTS (SELECT 1 FROM customers.InboxMessageConsumers WITH (TABLOCKX, HOLDLOCK))
                        OR EXISTS (SELECT 1 FROM customers.OutboxMessageConsumers WITH (TABLOCKX, HOLDLOCK))
                        OR EXISTS (SELECT 1 FROM customers.ModuleOutboxMessages WITH (TABLOCKX, HOLDLOCK))
                        OR EXISTS (SELECT 1 FROM customers.OutboxMessage WITH (TABLOCKX, HOLDLOCK))
                        OR EXISTS (SELECT 1 FROM customers.InboxState WITH (TABLOCKX, HOLDLOCK))
                        OR EXISTS (SELECT 1 FROM customers.OutboxState WITH (TABLOCKX, HOLDLOCK))
                        OR EXISTS (SELECT 1 FROM customers.CustomerMutationReceipts WITH (TABLOCKX, HOLDLOCK))
                        OR EXISTS (SELECT 1 FROM customers.InboxMessages WITH (TABLOCKX, HOLDLOCK)
                                   WHERE Status IS NULL AND ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
                        OR EXISTS (SELECT 1 FROM customers.OutboxMessages WITH (TABLOCKX, HOLDLOCK)
                                   WHERE Status IS NULL AND ProcessedOnUtc IS NULL AND DeadLetteredAtUtc IS NULL)
                        THROW 51007, ''Complete Customers messaging reconciliation and the approved archive review first.'', 1;

                    IF SCHEMA_ID(N''customers_messaging_archive'') IS NULL
                        EXEC(N''CREATE SCHEMA [customers_messaging_archive]'');
                    ALTER SCHEMA customers_messaging_archive TRANSFER customers.InboxMessageConsumers;
                    ALTER SCHEMA customers_messaging_archive TRANSFER customers.OutboxMessageConsumers;
                    ALTER SCHEMA customers_messaging_archive TRANSFER customers.ModuleOutboxMessages;
                    ALTER SCHEMA customers_messaging_archive TRANSFER customers.OutboxMessage;
                    ALTER SCHEMA customers_messaging_archive TRANSFER customers.InboxState;
                    ALTER SCHEMA customers_messaging_archive TRANSFER customers.OutboxState;
                    ALTER SCHEMA customers_messaging_archive TRANSFER customers.CustomerMutationReceipts;';
            END
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Customers messaging archival is forward-only. Use the approved recovery procedure.");
}
