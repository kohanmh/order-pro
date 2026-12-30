using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Pricing.Infrastructure.Database.Migrations;

public partial class UnifyPricingBusinessIdempotency : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            -- The previous table did not have a unique index on Key. Stop if its records
            -- cannot be transferred into the shared table without discarding a receipt.
            IF EXISTS (
                SELECT [Key] FROM pricing.MutationReceipts WITH (TABLOCKX, HOLDLOCK)
                GROUP BY [Key] HAVING COUNT_BIG(*) > 1
            )
                THROW 51212, 'Reconcile duplicate Pricing mutation receipt keys before cutover.', 1;

            IF EXISTS (
                SELECT 1 FROM pricing.MutationReceipts
                WHERE LEN(Fingerprint) <> 64
                    OR Fingerprint COLLATE Latin1_General_100_BIN2 LIKE N'%[^0-9a-f]%'
            )
                THROW 51213, 'Reconcile Pricing mutation receipts whose fingerprints cannot be transferred.', 1;

            INSERT INTO pricing.IdempotencyRecords
                (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResourceId,
                 Result, ResultVersion, CreatedAtUtc, CompletedAtUtc, ExpiresAtUtc)
            SELECT Id, N'pricing-mutation', N'global', [Key], Fingerprint, ResourceId,
                   NULL, 1, CreatedAtUtc, CreatedAtUtc, NULL
            FROM pricing.MutationReceipts;

            IF SCHEMA_ID(N'pricing_messaging_archive') IS NULL
                EXEC(N'CREATE SCHEMA [pricing_messaging_archive]');
            ALTER SCHEMA pricing_messaging_archive TRANSFER pricing.MutationReceipts;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Pricing idempotency cutover is forward-only. Restore the pre-cutover backup to roll back.");
}
