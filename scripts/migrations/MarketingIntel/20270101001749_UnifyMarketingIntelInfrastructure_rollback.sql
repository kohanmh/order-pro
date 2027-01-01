BEGIN TRANSACTION;
IF EXISTS (SELECT 1 FROM [marketingintel].[InboxMessages] WITH (TABLOCKX, HOLDLOCK))
    OR EXISTS (SELECT 1 FROM [marketingintel].[OutboxMessages] WITH (TABLOCKX, HOLDLOCK))
    OR EXISTS (SELECT 1 FROM [marketingintel].[IdempotencyRecords] WITH (TABLOCKX, HOLDLOCK))
    THROW 51000, 'MarketingIntel messaging or receipt tables contain evidence. Back up and reconcile before rollback.', 1;

DROP TABLE [marketingintel].[IdempotencyRecords];

DROP TABLE [marketingintel].[InboxMessages];

DROP TABLE [marketingintel].[OutboxMessages];

DELETE FROM [marketingintel].[__EFMigrationsHistory]
WHERE [MigrationId] = N'20270101001749_UnifyMarketingIntelInfrastructure';

COMMIT;
GO
