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
    WHERE [MigrationId] = N'20261221063152_UseSqlClockForCustomersModuleOutbox'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[customers].[ModuleOutboxMessages]') AND [c].[name] = N'EnqueuedAt');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [customers].[ModuleOutboxMessages] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [customers].[ModuleOutboxMessages] ADD DEFAULT (SYSUTCDATETIME()) FOR [EnqueuedAt];
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221063152_UseSqlClockForCustomersModuleOutbox'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[customers].[ModuleOutboxMessages]') AND [c].[name] = N'AvailableAt');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [customers].[ModuleOutboxMessages] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [customers].[ModuleOutboxMessages] ADD DEFAULT (SYSUTCDATETIME()) FOR [AvailableAt];
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221063152_UseSqlClockForCustomersModuleOutbox'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261221063152_UseSqlClockForCustomersModuleOutbox', N'10.0.11');
END;

COMMIT;
GO
