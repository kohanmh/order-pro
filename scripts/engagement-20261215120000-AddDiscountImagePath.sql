-- Engagement: Discounts.ImagePath for optional custom discount scheme images
-- MigrationId: 20261215120000_AddDiscountImagePath
-- Idempotent: skips column / history row when already present.

BEGIN TRANSACTION;

IF COL_LENGTH(N'engagement.Discounts', N'ImagePath') IS NULL
BEGIN
    ALTER TABLE [engagement].[Discounts]
    ADD [ImagePath] nvarchar(1000) NULL;
END

IF NOT EXISTS (
    SELECT 1
    FROM [engagement].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215120000_AddDiscountImagePath')
BEGIN
    INSERT INTO [engagement].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215120000_AddDiscountImagePath', N'10.0.11');
END

COMMIT TRANSACTION;