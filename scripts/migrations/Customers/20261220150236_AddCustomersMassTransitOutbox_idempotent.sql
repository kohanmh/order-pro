-- Session options required to create SQL Server filtered indexes, including in sqlcmd.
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
    WHERE [MigrationId] = N'20261220150236_AddCustomersMassTransitOutbox'
)
BEGIN
    CREATE TABLE [customers].[InboxState] (
        [Id] bigint NOT NULL IDENTITY,
        [MessageId] uniqueidentifier NOT NULL,
        [ConsumerId] uniqueidentifier NOT NULL,
        [LockId] uniqueidentifier NOT NULL,
        [RowVersion] rowversion NULL,
        [Received] datetime2 NOT NULL,
        [ReceiveCount] int NOT NULL,
        [ExpirationTime] datetime2 NULL,
        [Consumed] datetime2 NULL,
        [Delivered] datetime2 NULL,
        [LastSequenceNumber] bigint NULL,
        CONSTRAINT [PK_InboxState] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_InboxState_MessageId_ConsumerId] UNIQUE ([MessageId], [ConsumerId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220150236_AddCustomersMassTransitOutbox'
)
BEGIN
    CREATE TABLE [customers].[OutboxState] (
        [OutboxId] uniqueidentifier NOT NULL,
        [LockId] uniqueidentifier NOT NULL,
        [RowVersion] rowversion NULL,
        [Created] datetime2 NOT NULL,
        [Delivered] datetime2 NULL,
        [LastSequenceNumber] bigint NULL,
        CONSTRAINT [PK_OutboxState] PRIMARY KEY ([OutboxId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220150236_AddCustomersMassTransitOutbox'
)
BEGIN
    CREATE TABLE [customers].[OutboxMessage] (
        [SequenceNumber] bigint NOT NULL IDENTITY,
        [EnqueueTime] datetime2 NULL,
        [SentTime] datetime2 NOT NULL,
        [Headers] nvarchar(max) NULL,
        [Properties] nvarchar(max) NULL,
        [InboxMessageId] uniqueidentifier NULL,
        [InboxConsumerId] uniqueidentifier NULL,
        [OutboxId] uniqueidentifier NULL,
        [MessageId] uniqueidentifier NOT NULL,
        [ContentType] nvarchar(256) NOT NULL,
        [MessageType] nvarchar(max) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [ConversationId] uniqueidentifier NULL,
        [CorrelationId] uniqueidentifier NULL,
        [InitiatorId] uniqueidentifier NULL,
        [RequestId] uniqueidentifier NULL,
        [SourceAddress] nvarchar(256) NULL,
        [DestinationAddress] nvarchar(256) NULL,
        [ResponseAddress] nvarchar(256) NULL,
        [FaultAddress] nvarchar(256) NULL,
        [ExpirationTime] datetime2 NULL,
        CONSTRAINT [PK_OutboxMessage] PRIMARY KEY ([SequenceNumber]),
        CONSTRAINT [FK_OutboxMessage_InboxState_InboxMessageId_InboxConsumerId] FOREIGN KEY ([InboxMessageId], [InboxConsumerId]) REFERENCES [customers].[InboxState] ([MessageId], [ConsumerId]),
        CONSTRAINT [FK_OutboxMessage_OutboxState_OutboxId] FOREIGN KEY ([OutboxId]) REFERENCES [customers].[OutboxState] ([OutboxId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220150236_AddCustomersMassTransitOutbox'
)
BEGIN
    CREATE INDEX [IX_InboxState_Delivered] ON [customers].[InboxState] ([Delivered]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220150236_AddCustomersMassTransitOutbox'
)
BEGIN
    CREATE INDEX [IX_OutboxMessage_EnqueueTime] ON [customers].[OutboxMessage] ([EnqueueTime]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220150236_AddCustomersMassTransitOutbox'
)
BEGIN
    CREATE INDEX [IX_OutboxMessage_ExpirationTime] ON [customers].[OutboxMessage] ([ExpirationTime]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220150236_AddCustomersMassTransitOutbox'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_OutboxMessage_InboxMessageId_InboxConsumerId_SequenceNumber] ON [customers].[OutboxMessage] ([InboxMessageId], [InboxConsumerId], [SequenceNumber]) WHERE [InboxMessageId] IS NOT NULL AND [InboxConsumerId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220150236_AddCustomersMassTransitOutbox'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_OutboxMessage_OutboxId_SequenceNumber] ON [customers].[OutboxMessage] ([OutboxId], [SequenceNumber]) WHERE [OutboxId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220150236_AddCustomersMassTransitOutbox'
)
BEGIN
    CREATE INDEX [IX_OutboxState_Created] ON [customers].[OutboxState] ([Created]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220150236_AddCustomersMassTransitOutbox'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261220150236_AddCustomersMassTransitOutbox', N'10.0.11');
END;

COMMIT;
GO
