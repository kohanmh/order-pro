-- Volume discount tiers: one threshold pair and a per-tier reward.
-- Gift choice rows live on the cart and on the order.
--
-- MigrationId: 20261208164739_ReshapeVolumeDiscountTiers
-- MigrationId: 20261208165619_AddVolumeGiftChoices
-- ProductVersion: 10.0.11
--
-- Deletes experimental volume tier rows only.
-- Discount headers, usages, and order financial rows stay.
-- Non-volume tiers are copied onto the new columns before the old ones drop.
-- Run once. Stage and Production are out of scope for this delivery.

SET XACT_ABORT ON;
BEGIN TRANSACTION;

DELETE FROM [engagement].[DiscountTiers]
WHERE [DiscountId] IN (
    SELECT [Id]
    FROM [engagement].[Discounts]
    WHERE [Category] = N'Volume'
);

ALTER TABLE [engagement].[DiscountTiers]
    ADD [FixedAmount] decimal(18, 2) NULL;

ALTER TABLE [engagement].[DiscountTiers]
    ADD [PercentValue] decimal(9, 4) NULL;

ALTER TABLE [engagement].[DiscountTiers]
    ADD [RewardKind] nvarchar(20) NULL;

ALTER TABLE [engagement].[DiscountTiers]
    ADD [ThresholdFrom] decimal(18, 6) NULL;
GO

UPDATE [t]
SET
    [ThresholdFrom] = CASE
        WHEN [t].[MinQuantity] IS NOT NULL AND [t].[MinQuantity] > 0 THEN [t].[MinQuantity]
        WHEN [t].[MinAmount] > 0 THEN [t].[MinAmount]
        ELSE 0
    END,
    [RewardKind] = CASE [d].[ValueKind]
        WHEN N'Fixed' THEN N'FixedAmount'
        ELSE N'Percent'
    END,
    [PercentValue] = CASE
        WHEN [d].[ValueKind] = N'Percent' THEN [t].[Value]
        ELSE NULL
    END,
    [FixedAmount] = CASE
        WHEN [d].[ValueKind] = N'Fixed' THEN [t].[Value]
        ELSE NULL
    END
FROM [engagement].[DiscountTiers] AS [t]
INNER JOIN [engagement].[Discounts] AS [d]
    ON [d].[Id] = [t].[DiscountId];

ALTER TABLE [engagement].[DiscountTiers]
    DROP COLUMN [MinQuantity];

ALTER TABLE [engagement].[DiscountTiers]
    DROP COLUMN [MinAmount];

ALTER TABLE [engagement].[DiscountTiers]
    DROP COLUMN [Value];

EXEC sp_rename
    N'[engagement].[DiscountTiers].[MaxQuantity]',
    N'ThresholdTo',
    N'COLUMN';

ALTER TABLE [engagement].[DiscountTiers]
    DROP COLUMN [MaxAmount];

ALTER TABLE [engagement].[DiscountTiers]
    ALTER COLUMN [RewardKind] nvarchar(20) NOT NULL;

ALTER TABLE [engagement].[DiscountTiers]
    ALTER COLUMN [ThresholdFrom] decimal(18, 6) NOT NULL;

CREATE TABLE [engagement].[DiscountTierGiftOptions] (
    [Id] uniqueidentifier NOT NULL,
    [TierId] uniqueidentifier NOT NULL,
    [SortOrder] int NOT NULL,
    CONSTRAINT [PK_DiscountTierGiftOptions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_DiscountTierGiftOptions_DiscountTiers_TierId]
        FOREIGN KEY ([TierId])
        REFERENCES [engagement].[DiscountTiers] ([Id])
        ON DELETE CASCADE
);

CREATE TABLE [engagement].[DiscountTierGiftOptionItems] (
    [Id] uniqueidentifier NOT NULL,
    [OptionId] uniqueidentifier NOT NULL,
    [ProductId] uniqueidentifier NOT NULL,
    [Quantity] int NOT NULL,
    [Unit] nvarchar(20) NOT NULL,
    CONSTRAINT [PK_DiscountTierGiftOptionItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_DiscountTierGiftOptionItems_DiscountTierGiftOptions_OptionId]
        FOREIGN KEY ([OptionId])
        REFERENCES [engagement].[DiscountTierGiftOptions] ([Id])
        ON DELETE CASCADE
);

CREATE INDEX [IX_DiscountTierGiftOptions_TierId]
    ON [engagement].[DiscountTierGiftOptions] ([TierId]);

CREATE INDEX [IX_DiscountTierGiftOptionItems_OptionId]
    ON [engagement].[DiscountTierGiftOptionItems] ([OptionId]);

INSERT INTO [engagement].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261208164739_ReshapeVolumeDiscountTiers', N'10.0.11');

IF OBJECT_ID(N'[ordering].[CartVolumeGiftChoices]', N'U') IS NULL
BEGIN
    CREATE TABLE [ordering].[CartVolumeGiftChoices] (
        [Id] uniqueidentifier NOT NULL,
        [CartId] uniqueidentifier NOT NULL,
        [VendorBranchId] uniqueidentifier NOT NULL,
        [DiscountId] uniqueidentifier NOT NULL,
        [TierId] uniqueidentifier NOT NULL,
        [OptionId] uniqueidentifier NULL,
        [Waived] bit NOT NULL,
        [ChosenAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_CartVolumeGiftChoices] PRIMARY KEY ([Id])
    );

    CREATE UNIQUE INDEX [IX_CartVolumeGiftChoices_CartId_VendorBranchId_DiscountId]
        ON [ordering].[CartVolumeGiftChoices] ([CartId], [VendorBranchId], [DiscountId]);
END

IF OBJECT_ID(N'[ordering].[OrderVolumeGiftDecisions]', N'U') IS NULL
BEGIN
    CREATE TABLE [ordering].[OrderVolumeGiftDecisions] (
        [Id] uniqueidentifier NOT NULL,
        [OrderId] uniqueidentifier NOT NULL,
        [VendorBranchId] uniqueidentifier NOT NULL,
        [DiscountId] uniqueidentifier NOT NULL,
        [TierId] uniqueidentifier NOT NULL,
        [OptionId] uniqueidentifier NULL,
        [Waived] bit NOT NULL,
        CONSTRAINT [PK_OrderVolumeGiftDecisions] PRIMARY KEY ([Id])
    );

    CREATE UNIQUE INDEX [IX_OrderVolumeGiftDecisions_OrderId_DiscountId]
        ON [ordering].[OrderVolumeGiftDecisions] ([OrderId], [DiscountId]);
END

IF NOT EXISTS (
    SELECT 1
    FROM [ordering].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208165619_AddVolumeGiftChoices')
BEGIN
    INSERT INTO [ordering].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261208165619_AddVolumeGiftChoices', N'10.0.11');
END
GO

COMMIT TRANSACTION;
