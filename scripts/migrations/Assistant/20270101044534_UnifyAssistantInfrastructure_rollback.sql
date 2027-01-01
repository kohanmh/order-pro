BEGIN TRANSACTION;
IF EXISTS (SELECT 1 FROM [assistant].[InboxMessages] WITH (TABLOCKX, HOLDLOCK))
    OR EXISTS (SELECT 1 FROM [assistant].[OutboxMessages] WITH (TABLOCKX, HOLDLOCK))
    OR EXISTS (SELECT 1 FROM [assistant].[IdempotencyRecords] WITH (TABLOCKX, HOLDLOCK))
    THROW 51000, 'Assistant messaging or receipt tables contain evidence. Back up and reconcile before rollback.', 1;

DROP TABLE [assistant].[IdempotencyRecords];

DROP TABLE [assistant].[InboxMessages];

DROP TABLE [assistant].[OutboxMessages];

DELETE FROM [assistant].[__EFMigrationsHistory]
WHERE [MigrationId] = N'20270101044534_UnifyAssistantInfrastructure';

COMMIT;
GO
