BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    IF EXISTS (SELECT 1 FROM [identity].[OutboxMessages] WITH (TABLOCKX, HOLDLOCK)
               WHERE Id NOT IN (SELECT Id FROM [identity_messaging_archive].[OutboxCutoverIds]))
       OR EXISTS (SELECT 1 FROM [identity_messaging_archive].[OutboxCutoverIds] prior
                  WHERE NOT EXISTS (SELECT 1 FROM [identity].[OutboxMessages] currentRow WHERE currentRow.Id=prior.Id))
       OR EXISTS (SELECT 1 FROM [identity].[InboxMessages] WITH (TABLOCKX, HOLDLOCK)
                  WHERE Id NOT IN (SELECT Id FROM [identity_messaging_archive].[InboxCutoverIds]))
       OR EXISTS (SELECT 1 FROM [identity_messaging_archive].[InboxCutoverIds] prior
                  WHERE NOT EXISTS (SELECT 1 FROM [identity].[InboxMessages] currentRow WHERE currentRow.Id=prior.Id))
       OR EXISTS (SELECT 1 FROM [identity].[IdempotencyRecords] WITH (TABLOCKX, HOLDLOCK))
        THROW 51503, 'Rollback requires reconciliation because Identity unified history has changed.', 1;
    ALTER SCHEMA [identity] TRANSFER [identity_messaging_archive].[OutboxMessageConsumers];
    ALTER SCHEMA [identity] TRANSFER [identity_messaging_archive].[InboxMessageConsumers];
    DROP TABLE [identity_messaging_archive].[OutboxCutoverIds];
    DROP TABLE [identity_messaging_archive].[InboxCutoverIds];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DROP TABLE [identity].[IdempotencyRecords];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DROP INDEX [IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [identity].[OutboxMessages];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DROP INDEX [IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc] ON [identity].[OutboxMessages];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DROP INDEX [IX_InboxMessages_MessageId_HandlerKey] ON [identity].[InboxMessages];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DROP INDEX [IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [identity].[InboxMessages];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'CausationId');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [CausationId];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'ConfirmationAttemptCount');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [ConfirmationAttemptCount];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'ConfirmationMode');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [ConfirmationMode];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var3 nvarchar(max);
    SELECT @var3 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'ConfirmationTimeout');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var3 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [ConfirmationTimeout];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var4 nvarchar(max);
    SELECT @var4 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'ConfirmedAtUtc');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var4 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [ConfirmedAtUtc];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var5 nvarchar(max);
    SELECT @var5 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'ContractVersion');
    IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var5 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [ContractVersion];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var6 nvarchar(max);
    SELECT @var6 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'CorrelationId');
    IF @var6 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var6 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [CorrelationId];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var7 nvarchar(max);
    SELECT @var7 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'Destination');
    IF @var7 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var7 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [Destination];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var8 nvarchar(max);
    SELECT @var8 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'EventId');
    IF @var8 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var8 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [EventId];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var9 nvarchar(max);
    SELECT @var9 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'EventKind');
    IF @var9 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var9 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [EventKind];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var10 nvarchar(max);
    SELECT @var10 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'Headers');
    IF @var10 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var10 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [Headers];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var11 nvarchar(max);
    SELECT @var11 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'LeaseId');
    IF @var11 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var11 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [LeaseId];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var12 nvarchar(max);
    SELECT @var12 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'LeaseUntilUtc');
    IF @var12 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var12 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [LeaseUntilUtc];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var13 nvarchar(max);
    SELECT @var13 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'PublishedAtUtc');
    IF @var13 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var13 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [PublishedAtUtc];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var14 nvarchar(max);
    SELECT @var14 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'RoutingKey');
    IF @var14 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var14 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [RoutingKey];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var15 nvarchar(max);
    SELECT @var15 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'SourceModule');
    IF @var15 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var15 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [SourceModule];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var16 nvarchar(max);
    SELECT @var16 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'Status');
    IF @var16 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var16 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [Status];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var17 nvarchar(max);
    SELECT @var17 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'TargetModule');
    IF @var17 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var17 + ';');
    ALTER TABLE [identity].[OutboxMessages] DROP COLUMN [TargetModule];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var18 nvarchar(max);
    SELECT @var18 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[InboxMessages]') AND [c].[name] = N'CausationId');
    IF @var18 IS NOT NULL EXEC(N'ALTER TABLE [identity].[InboxMessages] DROP CONSTRAINT ' + @var18 + ';');
    ALTER TABLE [identity].[InboxMessages] DROP COLUMN [CausationId];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var19 nvarchar(max);
    SELECT @var19 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[InboxMessages]') AND [c].[name] = N'ContractVersion');
    IF @var19 IS NOT NULL EXEC(N'ALTER TABLE [identity].[InboxMessages] DROP CONSTRAINT ' + @var19 + ';');
    ALTER TABLE [identity].[InboxMessages] DROP COLUMN [ContractVersion];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var20 nvarchar(max);
    SELECT @var20 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[InboxMessages]') AND [c].[name] = N'CorrelationId');
    IF @var20 IS NOT NULL EXEC(N'ALTER TABLE [identity].[InboxMessages] DROP CONSTRAINT ' + @var20 + ';');
    ALTER TABLE [identity].[InboxMessages] DROP COLUMN [CorrelationId];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var21 nvarchar(max);
    SELECT @var21 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[InboxMessages]') AND [c].[name] = N'EventId');
    IF @var21 IS NOT NULL EXEC(N'ALTER TABLE [identity].[InboxMessages] DROP CONSTRAINT ' + @var21 + ';');
    ALTER TABLE [identity].[InboxMessages] DROP COLUMN [EventId];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var22 nvarchar(max);
    SELECT @var22 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[InboxMessages]') AND [c].[name] = N'HandlerKey');
    IF @var22 IS NOT NULL EXEC(N'ALTER TABLE [identity].[InboxMessages] DROP CONSTRAINT ' + @var22 + ';');
    ALTER TABLE [identity].[InboxMessages] DROP COLUMN [HandlerKey];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var23 nvarchar(max);
    SELECT @var23 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[InboxMessages]') AND [c].[name] = N'LeaseId');
    IF @var23 IS NOT NULL EXEC(N'ALTER TABLE [identity].[InboxMessages] DROP CONSTRAINT ' + @var23 + ';');
    ALTER TABLE [identity].[InboxMessages] DROP COLUMN [LeaseId];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var24 nvarchar(max);
    SELECT @var24 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[InboxMessages]') AND [c].[name] = N'LeaseUntilUtc');
    IF @var24 IS NOT NULL EXEC(N'ALTER TABLE [identity].[InboxMessages] DROP CONSTRAINT ' + @var24 + ';');
    ALTER TABLE [identity].[InboxMessages] DROP COLUMN [LeaseUntilUtc];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var25 nvarchar(max);
    SELECT @var25 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[InboxMessages]') AND [c].[name] = N'MessageId');
    IF @var25 IS NOT NULL EXEC(N'ALTER TABLE [identity].[InboxMessages] DROP CONSTRAINT ' + @var25 + ';');
    ALTER TABLE [identity].[InboxMessages] DROP COLUMN [MessageId];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var26 nvarchar(max);
    SELECT @var26 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[InboxMessages]') AND [c].[name] = N'PayloadHash');
    IF @var26 IS NOT NULL EXEC(N'ALTER TABLE [identity].[InboxMessages] DROP CONSTRAINT ' + @var26 + ';');
    ALTER TABLE [identity].[InboxMessages] DROP COLUMN [PayloadHash];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var27 nvarchar(max);
    SELECT @var27 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[InboxMessages]') AND [c].[name] = N'SourceModule');
    IF @var27 IS NOT NULL EXEC(N'ALTER TABLE [identity].[InboxMessages] DROP CONSTRAINT ' + @var27 + ';');
    ALTER TABLE [identity].[InboxMessages] DROP COLUMN [SourceModule];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var28 nvarchar(max);
    SELECT @var28 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[InboxMessages]') AND [c].[name] = N'Status');
    IF @var28 IS NOT NULL EXEC(N'ALTER TABLE [identity].[InboxMessages] DROP CONSTRAINT ' + @var28 + ';');
    ALTER TABLE [identity].[InboxMessages] DROP COLUMN [Status];
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var29 nvarchar(max);
    SELECT @var29 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[OutboxMessages]') AND [c].[name] = N'OccurredOnUtc');
    IF @var29 IS NOT NULL EXEC(N'ALTER TABLE [identity].[OutboxMessages] DROP CONSTRAINT ' + @var29 + ';');
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DECLARE @var30 nvarchar(max);
    SELECT @var30 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[identity].[InboxMessages]') AND [c].[name] = N'OccurredOnUtc');
    IF @var30 IS NOT NULL EXEC(N'ALTER TABLE [identity].[InboxMessages] DROP CONSTRAINT ' + @var30 + ';');
END;

IF EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure'
)
BEGIN
    DELETE FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231163642_UnifyIdentityInfrastructure';
END;

COMMIT;
GO
