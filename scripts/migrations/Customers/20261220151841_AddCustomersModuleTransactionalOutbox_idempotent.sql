SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET QUOTED_IDENTIFIER ON;
GO
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220151841_AddCustomersModuleTransactionalOutbox'
)
BEGIN
    CREATE TABLE [customers].[ModuleOutboxMessages] (
        [Id] uniqueidentifier NOT NULL,
        [Contract] nvarchar(512) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [Headers] nvarchar(max) NULL,
        [CorrelationId] uniqueidentifier NULL,
        [ConversationId] uniqueidentifier NULL,
        [RequestId] uniqueidentifier NULL,
        [Destination] nvarchar(1024) NULL,
        [RoutingKey] nvarchar(255) NULL,
        [EnqueuedAt] datetime2 NOT NULL,
        [AvailableAt] datetime2 NOT NULL,
        [Attempts] int NOT NULL,
        [LeaseId] uniqueidentifier NULL,
        [LeaseUntil] datetime2 NULL,
        [DeliveredAt] datetime2 NULL,
        [FailedAt] datetime2 NULL,
        [Failure] nvarchar(128) NULL,
        CONSTRAINT [PK_ModuleOutboxMessages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220151841_AddCustomersModuleTransactionalOutbox'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_ModuleOutboxMessages_AvailableAt_EnqueuedAt] ON [customers].[ModuleOutboxMessages] ([AvailableAt], [EnqueuedAt]) WHERE [DeliveredAt] IS NULL AND [FailedAt] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220151841_AddCustomersModuleTransactionalOutbox'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_ModuleOutboxMessages_DeliveredAt] ON [customers].[ModuleOutboxMessages] ([DeliveredAt]) WHERE [DeliveredAt] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220151841_AddCustomersModuleTransactionalOutbox'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261220151841_AddCustomersModuleTransactionalOutbox', N'10.0.11');
END;

COMMIT;
GO
