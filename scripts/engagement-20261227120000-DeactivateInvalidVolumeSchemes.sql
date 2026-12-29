-- Engagement: deactivate invalid experimental volume schemes.
-- MigrationId: 20261227120000_DeactivateInvalidVolumeSchemes
-- ProductVersion: 10.0.11
--
-- Does not rewrite 20261227073940_MoveVolumeRulesToIndependentTiers.
-- Active volume discounts without tiers or without tier products are turned off.

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

UPDATE d
SET d.[IsActive] = 0
FROM [engagement].[Discounts] AS d
WHERE d.[Category] = N'Volume'
  AND d.[IsActive] = 1
  AND (
        NOT EXISTS (
            SELECT 1
            FROM [engagement].[DiscountTiers] AS t
            WHERE t.[DiscountId] = d.[Id]
        )
        OR EXISTS (
            SELECT 1
            FROM [engagement].[DiscountTiers] AS t
            WHERE t.[DiscountId] = d.[Id]
              AND (
                    t.[TierOrder] <= 0
                    OR NOT EXISTS (
                        SELECT 1
                        FROM [engagement].[DiscountTierProducts] AS p
                        WHERE p.[DiscountTierId] = t.[Id]
                    )
              )
        )
  );

IF NOT EXISTS (
    SELECT 1
    FROM [engagement].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227120000_DeactivateInvalidVolumeSchemes')
BEGIN
    INSERT INTO [engagement].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261227120000_DeactivateInvalidVolumeSchemes', N'10.0.11');
END

COMMIT TRANSACTION;
