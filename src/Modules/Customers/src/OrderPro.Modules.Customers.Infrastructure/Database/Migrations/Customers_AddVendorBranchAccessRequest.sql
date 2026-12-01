BEGIN TRANSACTION;
CREATE TABLE [customers].[VendorBranchAccessRequests] (
    [Id] uniqueidentifier NOT NULL,
    [RequestedByUserId] uniqueidentifier NOT NULL,
    [CustomerId] uniqueidentifier NOT NULL,
    [StoreId] uniqueidentifier NOT NULL,
    [VendorId] uniqueidentifier NOT NULL,
    [VendorBranchId] uniqueidentifier NOT NULL,
    [RequestedFromProductId] uniqueidentifier NULL,
    [RequestedFromVendorProductId] uniqueidentifier NULL,
    [Status] int NOT NULL,
    [Tag] nvarchar(1000) NULL,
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

CREATE INDEX [IX_VendorBranchAccessRequests_RequestedByUserId_RequestedAtUtc] ON [customers].[VendorBranchAccessRequests] ([RequestedByUserId], [RequestedAtUtc]);

CREATE UNIQUE INDEX [IX_VendorBranchAccessRequests_StoreId_VendorBranchId] ON [customers].[VendorBranchAccessRequests] ([StoreId], [VendorBranchId]) WHERE [Status] = 0;

INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261201030939_CreateVendorBranchAccessRequest', N'10.0.11');

COMMIT;
GO

