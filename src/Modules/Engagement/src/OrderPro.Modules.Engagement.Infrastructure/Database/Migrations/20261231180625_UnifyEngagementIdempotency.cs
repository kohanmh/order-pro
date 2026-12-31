using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Engagement.Infrastructure.Database.Migrations;

public partial class UnifyEngagementIdempotency : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (
                SELECT IdempotencyKey FROM [engagement].[CampaignMutationReceipts] WITH (TABLOCKX,HOLDLOCK)
                GROUP BY IdempotencyKey HAVING COUNT_BIG(*) > 1)
                THROW 51604, 'Reconcile ambiguous legacy Engagement receipt keys before cutover.', 1;

            IF EXISTS (
                SELECT 1 FROM [engagement].[CampaignMutationReceipts] WITH (TABLOCKX,HOLDLOCK)
                WHERE LEN(IdempotencyKey)=0 OR ResourceId='00000000-0000-0000-0000-000000000000'
                   OR DATALENGTH(RequestFingerprint)<>128
                   OR RequestFingerprint COLLATE Latin1_General_100_BIN2 LIKE N'%[^0-9a-f]%')
                THROW 51605, 'Reconcile invalid legacy Engagement receipt evidence before cutover.', 1;

            IF EXISTS (SELECT 1 FROM [engagement].[IdempotencyRecords] WITH (TABLOCKX,HOLDLOCK))
                THROW 51606, 'Unexpected Engagement unified receipt history exists before cutover.', 1;

            INSERT [engagement].[IdempotencyRecords]
                (Id,OperationName,ScopeKey,IdempotencyKey,Fingerprint,ResourceId,ResultVersion,CreatedAtUtc,CompletedAtUtc)
            SELECT Id,N'engagement_mutation',N'global',IdempotencyKey,RequestFingerprint,ResourceId,1,CreatedAtUtc,CreatedAtUtc
            FROM [engagement].[CampaignMutationReceipts];

            ALTER SCHEMA [engagement_messaging_archive] TRANSFER [engagement].[CampaignMutationReceipts];
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (
                SELECT Id, OperationName COLLATE Latin1_General_100_BIN2,
                    ScopeKey COLLATE Latin1_General_100_BIN2, IdempotencyKey COLLATE Latin1_General_100_BIN2,
                    Fingerprint COLLATE Latin1_General_100_BIN2, ResourceId, ResultVersion, CreatedAtUtc, CompletedAtUtc
                FROM [engagement].[IdempotencyRecords] WITH (TABLOCKX,HOLDLOCK)
                EXCEPT
                SELECT Id, N'engagement_mutation' COLLATE Latin1_General_100_BIN2,
                    N'global' COLLATE Latin1_General_100_BIN2, IdempotencyKey COLLATE Latin1_General_100_BIN2,
                    CONVERT(varchar(64),RequestFingerprint) COLLATE Latin1_General_100_BIN2,
                    ResourceId, 1, CreatedAtUtc, CreatedAtUtc
                FROM [engagement_messaging_archive].[CampaignMutationReceipts])
              OR EXISTS (
                SELECT Id, IdempotencyKey COLLATE Latin1_General_100_BIN2, ResourceId
                FROM [engagement_messaging_archive].[CampaignMutationReceipts]
                EXCEPT
                SELECT Id, IdempotencyKey COLLATE Latin1_General_100_BIN2, ResourceId
                FROM [engagement].[IdempotencyRecords])
              OR EXISTS (SELECT 1 FROM [engagement].[IdempotencyRecords] WHERE Result IS NOT NULL OR ExpiresAtUtc IS NOT NULL)
                THROW 51607, 'Rollback requires reconciliation because Engagement receipt history has changed.', 1;

            DELETE FROM [engagement].[IdempotencyRecords];
            ALTER SCHEMA [engagement] TRANSFER [engagement_messaging_archive].[CampaignMutationReceipts];
            """);
    }
}
