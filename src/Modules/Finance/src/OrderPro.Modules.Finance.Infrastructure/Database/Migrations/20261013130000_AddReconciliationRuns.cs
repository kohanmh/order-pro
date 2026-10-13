using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderPro.Modules.Finance.Infrastructure.Database.Migrations;

[Migration("20261013130000_AddReconciliationRuns")]
public class AddReconciliationRuns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF OBJECT_ID(N'[finance].[ReconciliationRuns]', N'U') IS NULL
            BEGIN
                CREATE TABLE [finance].[ReconciliationRuns]
                (
                    [Id] uniqueidentifier NOT NULL,
                    [StartedBy] uniqueidentifier NOT NULL,
                    [StartedAtUtc] datetime2 NOT NULL,
                    [CompletedAtUtc] datetime2 NOT NULL,
                    [AccountsChecked] int NOT NULL,
                    [WalletsChecked] int NOT NULL,
                    [InvoicesChecked] int NOT NULL,
                    [IssueCount] int NOT NULL,
                    CONSTRAINT [PK_ReconciliationRuns] PRIMARY KEY ([Id])
                );

                CREATE INDEX [IX_ReconciliationRuns_StartedAtUtc]
                    ON [finance].[ReconciliationRuns] ([StartedAtUtc]);
            END

            IF OBJECT_ID(N'[finance].[ReconciliationIssues]', N'U') IS NULL
            BEGIN
                CREATE TABLE [finance].[ReconciliationIssues]
                (
                    [Id] uniqueidentifier NOT NULL,
                    [RunId] uniqueidentifier NOT NULL,
                    [Scope] nvarchar(64) NOT NULL,
                    [ResourceId] uniqueidentifier NOT NULL,
                    [CachedMinorUnits] bigint NOT NULL,
                    [LedgerMinorUnits] bigint NOT NULL,
                    [DifferenceMinorUnits] bigint NOT NULL,
                    [Status] nvarchar(32) NOT NULL,
                    [AssignedTo] uniqueidentifier NULL,
                    [AcknowledgedBy] uniqueidentifier NULL,
                    [AcknowledgedAtUtc] datetime2 NULL,
                    [ResolvedBy] uniqueidentifier NULL,
                    [ResolvedAtUtc] datetime2 NULL,
                    [ResolutionNote] nvarchar(2000) NOT NULL CONSTRAINT [DF_ReconciliationIssues_ResolutionNote] DEFAULT (N''),
                    [RowVersion] rowversion NOT NULL,
                    CONSTRAINT [PK_ReconciliationIssues] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_ReconciliationIssues_ReconciliationRuns_RunId]
                        FOREIGN KEY ([RunId]) REFERENCES [finance].[ReconciliationRuns] ([Id])
                );

                CREATE INDEX [IX_ReconciliationIssues_RunId]
                    ON [finance].[ReconciliationIssues] ([RunId]);

                CREATE INDEX [IX_ReconciliationIssues_RunId_Status]
                    ON [finance].[ReconciliationIssues] ([RunId], [Status]);
            END
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF OBJECT_ID(N'[finance].[ReconciliationIssues]', N'U') IS NOT NULL
                DROP TABLE [finance].[ReconciliationIssues];

            IF OBJECT_ID(N'[finance].[ReconciliationRuns]', N'U') IS NOT NULL
                DROP TABLE [finance].[ReconciliationRuns];
            """);
    }
}
