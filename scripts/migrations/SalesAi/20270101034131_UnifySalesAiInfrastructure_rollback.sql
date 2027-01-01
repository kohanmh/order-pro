BEGIN TRANSACTION;
IF EXISTS (SELECT 1 FROM [salesai].[InboxMessages] WITH (TABLOCKX, HOLDLOCK))
    OR EXISTS (SELECT 1 FROM [salesai].[OutboxMessages] WITH (TABLOCKX, HOLDLOCK))
    OR EXISTS (SELECT 1 FROM [salesai].[IdempotencyRecords] WITH (TABLOCKX, HOLDLOCK))
    THROW 51000, 'SalesAi messaging or receipt tables contain evidence. Back up and reconcile before rollback.', 1;

DROP TABLE [salesai].[IdempotencyRecords];

DROP TABLE [salesai].[InboxMessages];

DROP TABLE [salesai].[OutboxMessages];

DELETE FROM [salesai].[__EFMigrationsHistory]
WHERE [MigrationId] = N'20270101034131_UnifySalesAiInfrastructure';

COMMIT;
GO
