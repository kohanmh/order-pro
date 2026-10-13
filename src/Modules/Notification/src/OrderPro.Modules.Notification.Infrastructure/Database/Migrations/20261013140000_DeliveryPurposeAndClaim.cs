using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Notification.Infrastructure.Database.Migrations;

public partial class DeliveryPurposeAndClaim : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            ALTER TABLE [notification].[Deliveries] ADD [Purpose] nvarchar(16) NOT NULL CONSTRAINT DF_Deliveries_Purpose DEFAULT N'Marketing';
            ALTER TABLE [notification].[Deliveries] ADD [Actor] nvarchar(160) NULL;
            ALTER TABLE [notification].[Deliveries] ADD [Provider] nvarchar(64) NOT NULL CONSTRAINT DF_Deliveries_Provider DEFAULT N'';
            ALTER TABLE [notification].[Deliveries] ADD [ExternalId] nvarchar(128) NOT NULL CONSTRAINT DF_Deliveries_ExternalId DEFAULT N'';
            ALTER TABLE [notification].[Deliveries] ADD [ErrorCode] nvarchar(64) NOT NULL CONSTRAINT DF_Deliveries_ErrorCode DEFAULT N'';
            ALTER TABLE [notification].[Deliveries] ADD [ClaimedUntilUtc] datetime2 NULL;
            CREATE INDEX [IX_Deliveries_Claim] ON [notification].[Deliveries] ([ClaimedUntilUtc]);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP INDEX [IX_Deliveries_Claim] ON [notification].[Deliveries];
            ALTER TABLE [notification].[Deliveries] DROP CONSTRAINT DF_Deliveries_Purpose;
            ALTER TABLE [notification].[Deliveries] DROP CONSTRAINT DF_Deliveries_Provider;
            ALTER TABLE [notification].[Deliveries] DROP CONSTRAINT DF_Deliveries_ExternalId;
            ALTER TABLE [notification].[Deliveries] DROP CONSTRAINT DF_Deliveries_ErrorCode;
            ALTER TABLE [notification].[Deliveries] DROP COLUMN [Purpose];
            ALTER TABLE [notification].[Deliveries] DROP COLUMN [Actor];
            ALTER TABLE [notification].[Deliveries] DROP COLUMN [Provider];
            ALTER TABLE [notification].[Deliveries] DROP COLUMN [ExternalId];
            ALTER TABLE [notification].[Deliveries] DROP COLUMN [ErrorCode];
            ALTER TABLE [notification].[Deliveries] DROP COLUMN [ClaimedUntilUtc];
            """);
    }
}
