-- MarketingIntel: CustomerEvents.EventKey for PRODUCT_VIEWED / search idempotency (PBI 15505).
IF COL_LENGTH('marketingintel.CustomerEvents', 'EventKey') IS NULL
BEGIN
    ALTER TABLE [marketingintel].[CustomerEvents]
        ADD [EventKey] nvarchar(64) NULL;
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_CustomerEvents_EventKey'
      AND object_id = OBJECT_ID(N'marketingintel.CustomerEvents')
)
BEGIN
    CREATE UNIQUE INDEX [IX_CustomerEvents_EventKey]
        ON [marketingintel].[CustomerEvents] ([EventKey])
        WHERE [EventKey] IS NOT NULL;
END
GO
