
BEGIN TRANSACTION;

DELETE customers.__EFMigrationsHistory
WHERE MigrationId like N'%CreateVendorBranchAccessRequest%'

DROP TABLE IF EXISTS [customers].[VendorBranchAccessRequests]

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

CREATE INDEX [IX_VendorBranchAccessRequests_RequestedByUserId_RequestedAtUtc] ON [customers].[VendorBranchAccessRequests] ([RequestedByUserId], [RequestedAtUtc]);

INSERT INTO [customers].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261201030939_CreateVendorBranchAccessRequest', N'10.0.11');

COMMIT;
GO

