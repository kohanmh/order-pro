using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Ordering.Infrastructure.Database.Migrations;

public partial class CutoverOrderingIdempotency : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT Operation, IdempotencyKey FROM ordering.RoutingOperations WITH (TABLOCKX, HOLDLOCK)
                       GROUP BY Operation, IdempotencyKey HAVING COUNT_BIG(*) > 1)
                THROW 51266, 'Reconcile ambiguous duplicate legacy Ordering receipt keys before cutover.', 1;
            IF EXISTS (SELECT 1 FROM ordering.RoutingOperations
                       WHERE LEN(RequestFingerprint) <> 64
                          OR RequestFingerprint COLLATE Latin1_General_100_BIN2 LIKE N'%[^0-9A-Fa-f]%'
                          OR ResourceId = '00000000-0000-0000-0000-000000000000'
                          OR LEN(Operation) = 0 OR LEN(IdempotencyKey) = 0)
                THROW 51267, 'Reconcile invalid legacy Ordering receipts before cutover.', 1;
            IF EXISTS (SELECT 1 FROM ordering.RoutingOperations legacy
                       JOIN ordering.IdempotencyRecords currentReceipt WITH (TABLOCKX, HOLDLOCK)
                        ON currentReceipt.Id = legacy.Id
                        OR (currentReceipt.OperationName = legacy.Operation AND currentReceipt.ScopeKey = N'global'
                            AND currentReceipt.IdempotencyKey = legacy.IdempotencyKey))
                THROW 51268, 'Reconcile overlapping legacy and unified Ordering receipts before cutover.', 1;

            INSERT INTO ordering.IdempotencyRecords
                (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResourceId, Result, ResultVersion,
                 CreatedAtUtc, CompletedAtUtc, ExpiresAtUtc)
            SELECT Id, Operation, N'global', IdempotencyKey, RequestFingerprint, ResourceId, NULL, 1,
                   CreatedAtUtc, CreatedAtUtc, NULL
            FROM ordering.RoutingOperations;

            IF SCHEMA_ID(N'ordering_messaging_archive') IS NULL
                EXEC(N'CREATE SCHEMA ordering_messaging_archive');
            ALTER SCHEMA ordering_messaging_archive TRANSFER ordering.RoutingOperations;
            -- FulfillmentOperations had no live behavior and no operation/fingerprint identity.
            -- Retain the historical rows, never invent a replay scope or discard evidence.
            ALTER SCHEMA ordering_messaging_archive TRANSFER ordering.FulfillmentOperations;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Ordering receipt cutover is forward-only. Restore the pre-cutover backup to roll back.");
}
