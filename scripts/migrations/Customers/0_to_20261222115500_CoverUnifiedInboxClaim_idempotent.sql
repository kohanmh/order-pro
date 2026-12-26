IF OBJECT_ID(N'[customers].[__EFMigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'customers') IS NULL EXEC(N'CREATE SCHEMA [customers];');
    CREATE TABLE [customers].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    IF SCHEMA_ID(N'customers') IS NULL EXEC(N'CREATE SCHEMA [customers];');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[Countries] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(200) NOT NULL,
        [Code] nvarchar(10) NOT NULL,
        [IsActive] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Countries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[CustomerCategories] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Slug] nvarchar(250) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [Color] nvarchar(7) NOT NULL,
        [SortOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_CustomerCategories] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[CustomerMutationReceipts] (
        [Id] uniqueidentifier NOT NULL,
        [Key] nvarchar(160) NOT NULL,
        [Fingerprint] nvarchar(64) NOT NULL,
        [ResourceId] uniqueidentifier NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CustomerMutationReceipts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[Customers] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(300) NOT NULL,
        [FirstName] nvarchar(150) NOT NULL,
        [LastName] nvarchar(150) NOT NULL,
        [NationalCode] nvarchar(20) NOT NULL,
        [EconomicCode] nvarchar(50) NOT NULL,
        [RegistrationNumber] nvarchar(100) NOT NULL,
        [Phone] nvarchar(50) NOT NULL,
        [Address] nvarchar(max) NOT NULL,
        [PostalCode] nvarchar(20) NOT NULL,
        [CreditLimit] decimal(15,2) NOT NULL,
        [CurrentCredit] decimal(15,2) NOT NULL,
        [IsDeleted] bit NOT NULL,
        [DeletedAt] datetime2 NULL,
        [DeletedByUserId] uniqueidentifier NULL,
        [DeleteReason] nvarchar(500) NULL,
        [OutSourceID] nvarchar(100) NOT NULL,
        [OutSourceStatusID] nvarchar(100) NOT NULL,
        [OutSourceCompanyID] int NULL,
        [IsActive] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Customers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[InboxMessageConsumers] (
        [InboxMessageId] uniqueidentifier NOT NULL,
        [Name] nvarchar(500) NOT NULL,
        CONSTRAINT [PK_InboxMessageConsumers] PRIMARY KEY ([InboxMessageId], [Name])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[InboxMessages] (
        [Id] uniqueidentifier NOT NULL,
        [Type] nvarchar(max) NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [OccurredOnUtc] datetime2 NOT NULL,
        [ProcessedOnUtc] datetime2 NULL,
        [Error] nvarchar(max) NULL,
        CONSTRAINT [PK_InboxMessages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[OutboxMessageConsumers] (
        [OutboxMessageId] uniqueidentifier NOT NULL,
        [Name] nvarchar(500) NOT NULL,
        CONSTRAINT [PK_OutboxMessageConsumers] PRIMARY KEY ([OutboxMessageId], [Name])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[OutboxMessages] (
        [Id] uniqueidentifier NOT NULL,
        [Type] nvarchar(500) NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [OccurredOnUtc] datetime2 NOT NULL,
        [ProcessedOnUtc] datetime2 NULL,
        [Error] nvarchar(max) NULL,
        CONSTRAINT [PK_OutboxMessages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[StoreCategories] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [DiscountPercent] decimal(5,2) NOT NULL,
        [IsDefault] bit NOT NULL,
        [SortOrder] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_StoreCategories] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[StoreMethodRestrictions] (
        [Id] uniqueidentifier NOT NULL,
        [Scope] nvarchar(20) NOT NULL,
        [ScopeId] uniqueidentifier NOT NULL,
        [Kind] nvarchar(20) NOT NULL,
        [MethodId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_StoreMethodRestrictions] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[Provinces] (
        [Id] int NOT NULL IDENTITY,
        [CountryId] int NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [IsActive] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Provinces] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Provinces_Countries_CountryId] FOREIGN KEY ([CountryId]) REFERENCES [customers].[Countries] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[CustomerCategoryMemberships] (
        [Id] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [CategoryId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_CustomerCategoryMemberships] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomerCategoryMemberships_CustomerCategories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [customers].[CustomerCategories] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CustomerCategoryMemberships_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [customers].[Customers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[CustomerCreditLedgers] (
        [Id] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [ChangeType] nvarchar(10) NOT NULL,
        [Amount] decimal(15,2) NOT NULL,
        [BalanceBefore] decimal(15,2) NOT NULL,
        [BalanceAfter] decimal(15,2) NOT NULL,
        [IdempotencyKey] nvarchar(160) NOT NULL,
        [OrderId] uniqueidentifier NULL,
        [Description] nvarchar(max) NOT NULL,
        [CreatedByUserId] uniqueidentifier NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_CustomerCreditLedgers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomerCreditLedgers_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [customers].[Customers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[CustomerMemberships] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_CustomerMemberships] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomerMemberships_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [customers].[Customers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[Cities] (
        [Id] int NOT NULL IDENTITY,
        [ProvinceId] int NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [IsActive] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Cities] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Cities_Provinces_ProvinceId] FOREIGN KEY ([ProvinceId]) REFERENCES [customers].[Provinces] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[Stores] (
        [Id] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Phone] nvarchar(50) NOT NULL,
        [Fax] nvarchar(50) NULL,
        [Address] nvarchar(max) NOT NULL,
        [PostalCode] nvarchar(20) NOT NULL,
        [Latitude] decimal(18,10) NULL,
        [Longitude] decimal(18,10) NULL,
        [CityId] int NULL,
        [TagCode] nvarchar(100) NOT NULL,
        [NfcTagGuid] nvarchar(64) NULL,
        [VisitQrCode] nvarchar(64) NULL,
        [Description] nvarchar(max) NULL,
        [DiscountPercent] decimal(5,2) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Stores] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Stores_Cities_CityId] FOREIGN KEY ([CityId]) REFERENCES [customers].[Cities] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Stores_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [customers].[Customers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[StoreAccessGrants] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [StoreId] uniqueidentifier NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_StoreAccessGrants] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StoreAccessGrants_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [customers].[Customers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StoreAccessGrants_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [customers].[Stores] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[StoreCategoryMemberships] (
        [Id] uniqueidentifier NOT NULL,
        [StoreId] uniqueidentifier NOT NULL,
        [CategoryId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_StoreCategoryMemberships] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StoreCategoryMemberships_StoreCategories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [customers].[StoreCategories] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StoreCategoryMemberships_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [customers].[Stores] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE TABLE [customers].[StoreVendorBranches] (
        [Id] uniqueidentifier NOT NULL,
        [StoreId] uniqueidentifier NOT NULL,
        [VendorId] uniqueidentifier NOT NULL,
        [VendorBranchId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_StoreVendorBranches] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StoreVendorBranches_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [customers].[Stores] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_Cities_ProvinceId] ON [customers].[Cities] ([ProvinceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_CustomerCategoryMemberships_CategoryId] ON [customers].[CustomerCategoryMemberships] ([CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_CustomerCategoryMemberships_CustomerId] ON [customers].[CustomerCategoryMemberships] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_CustomerCreditLedgers_CustomerId] ON [customers].[CustomerCreditLedgers] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_CustomerMemberships_CustomerId] ON [customers].[CustomerMemberships] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_OutboxMessages_ProcessedOnUtc] ON [customers].[OutboxMessages] ([ProcessedOnUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_Provinces_CountryId] ON [customers].[Provinces] ([CountryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_StoreAccessGrants_CustomerId] ON [customers].[StoreAccessGrants] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_StoreAccessGrants_StoreId] ON [customers].[StoreAccessGrants] ([StoreId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_StoreCategoryMemberships_CategoryId] ON [customers].[StoreCategoryMemberships] ([CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_StoreCategoryMemberships_StoreId] ON [customers].[StoreCategoryMemberships] ([StoreId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_Stores_CityId] ON [customers].[Stores] ([CityId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_Stores_CustomerId] ON [customers].[Stores] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    CREATE INDEX [IX_StoreVendorBranches_StoreId] ON [customers].[StoreVendorBranches] ([StoreId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121055410_Create Database'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261121055410_Create Database', N'10.0.11');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129054314_AddRetryAndDeadLetterFieldsToOutboxInbox'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [AttemptCount] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129054314_AddRetryAndDeadLetterFieldsToOutboxInbox'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [DeadLetteredAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129054314_AddRetryAndDeadLetterFieldsToOutboxInbox'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [LastAttemptAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129054314_AddRetryAndDeadLetterFieldsToOutboxInbox'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [NextAttemptAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129054314_AddRetryAndDeadLetterFieldsToOutboxInbox'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [AttemptCount] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129054314_AddRetryAndDeadLetterFieldsToOutboxInbox'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [DeadLetteredAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129054314_AddRetryAndDeadLetterFieldsToOutboxInbox'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [LastAttemptAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129054314_AddRetryAndDeadLetterFieldsToOutboxInbox'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [NextAttemptAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129054314_AddRetryAndDeadLetterFieldsToOutboxInbox'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129054314_AddRetryAndDeadLetterFieldsToOutboxInbox', N'10.0.11');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130053713_EnforceUniqueStoreVendorBranchPerVendor'
)
BEGIN
    IF EXISTS (
        SELECT 1
        FROM [customers].[StoreVendorBranches]
        GROUP BY [StoreId], [VendorId]
        HAVING COUNT_BIG(*) > 1
    )
        THROW 51001, 'Duplicate StoreId/VendorId mappings must be resolved before this migration.', 1;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130053713_EnforceUniqueStoreVendorBranchPerVendor'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StoreVendorBranches_StoreId_VendorId] ON [customers].[StoreVendorBranches] ([StoreId], [VendorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130053713_EnforceUniqueStoreVendorBranchPerVendor'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130053713_EnforceUniqueStoreVendorBranchPerVendor', N'10.0.11');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201030939_CreateVendorBranchAccessRequest'
)
BEGIN
    CREATE TABLE [customers].[VendorBranchAccessRequests] (
        [Id] uniqueidentifier NOT NULL,
        [RequestedByUserId] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [StoreId] uniqueidentifier NOT NULL,
        [VendorId] uniqueidentifier NOT NULL,
        [Status] int NOT NULL,
        [RequestedAtUtc] datetime2 NOT NULL,
        [ReviewedByUserId] uniqueidentifier NULL,
        [ReviewedAtUtc] datetime2 NULL,
        [ReviewNote] nvarchar(500) NULL,
        [ApprovedStoreVendorBranchId] uniqueidentifier NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_VendorBranchAccessRequests] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201030939_CreateVendorBranchAccessRequest'
)
BEGIN
    CREATE INDEX [IX_VendorBranchAccessRequests_RequestedByUserId_RequestedAtUtc] ON [customers].[VendorBranchAccessRequests] ([RequestedByUserId], [RequestedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201030939_CreateVendorBranchAccessRequest'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201030939_CreateVendorBranchAccessRequest', N'10.0.11');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072554_AddStoreRegistrationCoverage'
)
BEGIN
    ALTER TABLE [customers].[Stores] ADD [InitialCoverage] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072554_AddStoreRegistrationCoverage'
)
BEGIN
    ALTER TABLE [customers].[Stores] ADD [RegistrationFingerprint] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261213072554_AddStoreRegistrationCoverage'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261213072554_AddStoreRegistrationCoverage', N'10.0.11');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215120000_AddStoreRoleCode'
)
BEGIN
    ALTER TABLE [customers].[Stores] ADD [RoleCode] nvarchar(50) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215120000_AddStoreRoleCode'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215120000_AddStoreRoleCode', N'10.0.11');
END;

COMMIT;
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

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    IF EXISTS (
        SELECT IdempotencyKey FROM customers.CustomerCreditLedgers
        WHERE IdempotencyKey <> N''
        GROUP BY IdempotencyKey HAVING COUNT(*) > 1
    )
        THROW 51000, 'Existing nonempty Customers ledger keys require reconciliation before creating the unique index.', 1;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[customers].[OutboxMessages]') AND [c].[name] = N'OccurredOnUtc');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [customers].[OutboxMessages] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [customers].[OutboxMessages] ADD DEFAULT (SYSUTCDATETIME()) FOR [OccurredOnUtc];
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [CausationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [ConfirmationAttemptCount] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [ConfirmationMode] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [ConfirmationTimeout] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [ConfirmedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [ContractVersion] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [CorrelationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [Destination] nvarchar(1024) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [EventId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [EventKind] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [Headers] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [LeaseId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [LeaseUntilUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [PublishedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [RoutingKey] nvarchar(255) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [SourceModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [Status] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[OutboxMessages] ADD [TargetModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    DECLARE @var3 nvarchar(max);
    SELECT @var3 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[customers].[InboxMessages]') AND [c].[name] = N'OccurredOnUtc');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [customers].[InboxMessages] DROP CONSTRAINT ' + @var3 + ';');
    ALTER TABLE [customers].[InboxMessages] ADD DEFAULT (SYSUTCDATETIME()) FOR [OccurredOnUtc];
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [CausationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [ContractVersion] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [CorrelationId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [EventId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [HandlerKey] nvarchar(160) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [LeaseId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [LeaseUntilUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [MessageId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [PayloadHash] varchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [SourceModule] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    ALTER TABLE [customers].[InboxMessages] ADD [Status] tinyint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    CREATE TABLE [customers].[IdempotencyRecords] (
        [Id] uniqueidentifier NOT NULL,
        [OperationName] nvarchar(100) NOT NULL,
        [ScopeKey] nvarchar(160) NOT NULL,
        [IdempotencyKey] nvarchar(160) NOT NULL,
        [Fingerprint] varchar(64) NOT NULL,
        [ResourceId] uniqueidentifier NULL,
        [Result] nvarchar(2000) NULL,
        [ResultVersion] int NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CompletedAtUtc] datetime2 NULL,
        [ExpiresAtUtc] datetime2 NULL,
        CONSTRAINT [PK_IdempotencyRecords] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc] ON [customers].[OutboxMessages] ([Status], [NextAttemptAtUtc], [OccurredOnUtc]) WHERE [Status] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InboxMessages_MessageId_HandlerKey] ON [customers].[InboxMessages] ([MessageId], [HandlerKey]) WHERE [MessageId] IS NOT NULL AND [HandlerKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_InboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc] ON [customers].[InboxMessages] ([Status], [NextAttemptAtUtc], [OccurredOnUtc]) WHERE [Status] < 3');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CustomerCreditLedgers_IdempotencyKey] ON [customers].[CustomerCreditLedgers] ([IdempotencyKey]) WHERE [IdempotencyKey] <> N''''');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_IdempotencyRecords_ExpiresAtUtc] ON [customers].[IdempotencyRecords] ([ExpiresAtUtc]) WHERE [ExpiresAtUtc] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    CREATE UNIQUE INDEX [IX_IdempotencyRecords_OperationName_ScopeKey_IdempotencyKey] ON [customers].[IdempotencyRecords] ([OperationName], [ScopeKey], [IdempotencyKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    INSERT INTO customers.IdempotencyRecords
        (Id, OperationName, ScopeKey, IdempotencyKey, Fingerprint, ResourceId, ResultVersion, CreatedAtUtc, CompletedAtUtc)
    SELECT r.Id, N'customers-mutation', N'module', TRIM(r.[Key]), r.Fingerprint, r.ResourceId, 1, r.CreatedAt, r.CreatedAt
    FROM customers.CustomerMutationReceipts r
    JOIN (
        SELECT TRIM([Key]) AS NormalizedKey FROM customers.CustomerMutationReceipts
        WHERE TRIM([Key]) <> N'' GROUP BY TRIM([Key]) HAVING COUNT(*) = 1
    ) candidates ON candidates.NormalizedKey = TRIM(r.[Key]);
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092500_StageUnifiedCustomersMessaging'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261221092500_StageUnifiedCustomersMessaging', N'10.0.11');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221092954_RefreshUnifiedLedgerMetadata'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261221092954_RefreshUnifiedLedgerMetadata', N'10.0.11');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221120751_IndexUnifiedOutboxClaim'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [customers].[OutboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [EventKind], [LeaseUntilUtc], [AttemptCount], [ConfirmationAttemptCount]) WHERE [Status] IN (0,1,3,5)');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221120751_IndexUnifiedOutboxClaim'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261221120751_IndexUnifiedOutboxClaim', N'10.0.11');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222115500_CoverUnifiedInboxClaim'
)
BEGIN
    DROP INDEX [IX_InboxMessages_Status_NextAttemptAtUtc_OccurredOnUtc] ON [customers].[InboxMessages];
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222115500_CoverUnifiedInboxClaim'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_InboxMessages_NextAttemptAtUtc_OccurredOnUtc_Id] ON [customers].[InboxMessages] ([NextAttemptAtUtc], [OccurredOnUtc], [Id]) INCLUDE ([Status], [AttemptCount], [LeaseUntilUtc]) WHERE [Status] < 3');
END;

IF NOT EXISTS (
    SELECT * FROM [customers].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222115500_CoverUnifiedInboxClaim'
)
BEGIN
    INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261222115500_CoverUnifiedInboxClaim', N'10.0.11');
END;

COMMIT;
GO
