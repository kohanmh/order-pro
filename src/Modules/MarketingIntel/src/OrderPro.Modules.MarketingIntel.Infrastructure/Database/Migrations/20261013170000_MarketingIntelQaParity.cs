using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Database.Migrations;

/// <inheritdoc />
public partial class MarketingIntelQaParity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            ALTER TABLE [marketingintel].[ConsentRecords] ADD [GrantedAtUtc] datetime2 NULL;
            ALTER TABLE [marketingintel].[ConsentRecords] ADD [RevokedAtUtc] datetime2 NULL;

            ALTER TABLE [marketingintel].[Campaigns] ADD [BudgetLimit] decimal(18,4) NULL;
            ALTER TABLE [marketingintel].[Campaigns] ADD [BudgetSpent] decimal(18,4) NOT NULL CONSTRAINT DF_Campaigns_BudgetSpent DEFAULT 0;
            ALTER TABLE [marketingintel].[Campaigns] ADD [CostPerMessage] decimal(18,4) NOT NULL CONSTRAINT DF_Campaigns_CostPerMessage DEFAULT 0;
            ALTER TABLE [marketingintel].[Campaigns] ADD [MinChurnScore] decimal(18,4) NULL;
            ALTER TABLE [marketingintel].[Campaigns] ADD [MinPropensityScore] decimal(18,4) NULL;
            ALTER TABLE [marketingintel].[Campaigns] ADD [RequireInStockProductId] uniqueidentifier NULL;
            ALTER TABLE [marketingintel].[Campaigns] ADD [Hypothesis] nvarchar(500) NOT NULL CONSTRAINT DF_Campaigns_Hypothesis DEFAULT N'';
            ALTER TABLE [marketingintel].[Campaigns] ADD [ScheduledAtUtc] datetime2 NULL;
            ALTER TABLE [marketingintel].[Campaigns] ADD [KpiName] nvarchar(80) NOT NULL CONSTRAINT DF_Campaigns_KpiName DEFAULT N'';
            ALTER TABLE [marketingintel].[Campaigns] ADD [ConversionWindowDays] int NOT NULL CONSTRAINT DF_Campaigns_ConversionWindowDays DEFAULT 14;
            ALTER TABLE [marketingintel].[Campaigns] ADD [ScenarioType] nvarchar(64) NOT NULL CONSTRAINT DF_Campaigns_ScenarioType DEFAULT N'';

            ALTER TABLE [marketingintel].[CampaignExecutions] ADD [SkipReason] nvarchar(32) NOT NULL CONSTRAINT DF_CampaignExecutions_SkipReason DEFAULT N'';

            ALTER TABLE [marketingintel].[ContentDrafts] ADD [Approved] bit NOT NULL CONSTRAINT DF_ContentDrafts_Approved DEFAULT 0;
            ALTER TABLE [marketingintel].[ContentDrafts] ADD [ApprovedBy] uniqueidentifier NULL;
            ALTER TABLE [marketingintel].[ContentDrafts] ADD [ApprovedAtUtc] datetime2 NULL;

            CREATE TABLE [marketingintel].[CustomerRfms] (
                [Id] uniqueidentifier NOT NULL,
                [CustomerId] uniqueidentifier NOT NULL,
                [UserId] uniqueidentifier NULL,
                [RecencyDays] int NOT NULL,
                [Frequency] int NOT NULL,
                [Monetary] decimal(18,4) NOT NULL,
                [RScore] int NOT NULL,
                [FScore] int NOT NULL,
                [MScore] int NOT NULL,
                [SegmentLabel] nvarchar(32) NOT NULL,
                [ComputedAtUtc] datetime2 NOT NULL,
                CONSTRAINT [PK_CustomerRfms] PRIMARY KEY ([Id])
            );

            CREATE UNIQUE INDEX [IX_CustomerRfms_CustomerId] ON [marketingintel].[CustomerRfms] ([CustomerId]);

            CREATE TABLE [marketingintel].[ModelRegistries] (
                [Id] uniqueidentifier NOT NULL,
                [Name] nvarchar(120) NOT NULL,
                [Version] nvarchar(32) NOT NULL,
                [Status] nvarchar(32) NOT NULL,
                [MetricsJson] nvarchar(max) NOT NULL,
                [FeatureSchemaJson] nvarchar(max) NOT NULL,
                [OwnerId] uniqueidentifier NULL,
                [Notes] nvarchar(500) NOT NULL,
                [RowVersion] rowversion NOT NULL,
                [CreatedAtUtc] datetime2 NOT NULL,
                CONSTRAINT [PK_ModelRegistries] PRIMARY KEY ([Id])
            );

            CREATE UNIQUE INDEX [IX_ModelRegistries_Name_Version] ON [marketingintel].[ModelRegistries] ([Name], [Version]);

            ;WITH duplicates AS (
                SELECT Id,
                       ROW_NUMBER() OVER (
                           PARTITION BY UserId, Purpose, Channel
                           ORDER BY RecordedAtUtc DESC, Id DESC) AS RowNumber
                FROM [marketingintel].[ConsentRecords]
                WHERE UserId IS NOT NULL
            )
            DELETE FROM duplicates WHERE RowNumber > 1;

            CREATE UNIQUE INDEX [IX_ConsentRecords_UserId_Purpose_Channel]
            ON [marketingintel].[ConsentRecords] ([UserId], [Purpose], [Channel])
            WHERE [UserId] IS NOT NULL;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP INDEX [IX_ConsentRecords_UserId_Purpose_Channel] ON [marketingintel].[ConsentRecords];
            DROP TABLE [marketingintel].[ModelRegistries];
            DROP TABLE [marketingintel].[CustomerRfms];
            ALTER TABLE [marketingintel].[ContentDrafts] DROP CONSTRAINT DF_ContentDrafts_Approved;
            ALTER TABLE [marketingintel].[ContentDrafts] DROP COLUMN [Approved];
            ALTER TABLE [marketingintel].[ContentDrafts] DROP COLUMN [ApprovedBy];
            ALTER TABLE [marketingintel].[ContentDrafts] DROP COLUMN [ApprovedAtUtc];
            ALTER TABLE [marketingintel].[CampaignExecutions] DROP CONSTRAINT DF_CampaignExecutions_SkipReason;
            ALTER TABLE [marketingintel].[CampaignExecutions] DROP COLUMN [SkipReason];
            ALTER TABLE [marketingintel].[Campaigns] DROP CONSTRAINT DF_Campaigns_BudgetSpent;
            ALTER TABLE [marketingintel].[Campaigns] DROP CONSTRAINT DF_Campaigns_CostPerMessage;
            ALTER TABLE [marketingintel].[Campaigns] DROP CONSTRAINT DF_Campaigns_Hypothesis;
            ALTER TABLE [marketingintel].[Campaigns] DROP CONSTRAINT DF_Campaigns_KpiName;
            ALTER TABLE [marketingintel].[Campaigns] DROP CONSTRAINT DF_Campaigns_ConversionWindowDays;
            ALTER TABLE [marketingintel].[Campaigns] DROP CONSTRAINT DF_Campaigns_ScenarioType;
            ALTER TABLE [marketingintel].[Campaigns] DROP COLUMN [BudgetLimit];
            ALTER TABLE [marketingintel].[Campaigns] DROP COLUMN [BudgetSpent];
            ALTER TABLE [marketingintel].[Campaigns] DROP COLUMN [CostPerMessage];
            ALTER TABLE [marketingintel].[Campaigns] DROP COLUMN [MinChurnScore];
            ALTER TABLE [marketingintel].[Campaigns] DROP COLUMN [MinPropensityScore];
            ALTER TABLE [marketingintel].[Campaigns] DROP COLUMN [RequireInStockProductId];
            ALTER TABLE [marketingintel].[Campaigns] DROP COLUMN [Hypothesis];
            ALTER TABLE [marketingintel].[Campaigns] DROP COLUMN [ScheduledAtUtc];
            ALTER TABLE [marketingintel].[Campaigns] DROP COLUMN [KpiName];
            ALTER TABLE [marketingintel].[Campaigns] DROP COLUMN [ConversionWindowDays];
            ALTER TABLE [marketingintel].[Campaigns] DROP COLUMN [ScenarioType];
            ALTER TABLE [marketingintel].[ConsentRecords] DROP COLUMN [GrantedAtUtc];
            ALTER TABLE [marketingintel].[ConsentRecords] DROP COLUMN [RevokedAtUtc];
            """);
    }
}
