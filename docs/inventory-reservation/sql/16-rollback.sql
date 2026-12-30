-- Idempotent rollback of the distributor reservation schema.
-- Stops before dropping objects when any reservation is still active.
-- Does not drop inventory.Stocks, inventory.Warehouses, or ordering.Orders.

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'inventory.DistributorOrderReservations', N'U') IS NOT NULL
    EXEC(N'
        IF EXISTS (SELECT 1 FROM inventory.DistributorOrderReservations WHERE ReservationState = 0)
            THROW 51020, ''Inventory.ActiveDistributorReservation'', 1;');

BEGIN TRANSACTION;

IF SCHEMA_ID(N'inventory') IS NOT NULL
BEGIN
    DROP PROCEDURE IF EXISTS inventory.usp_ApplyDistributorStockSnapshot;
    DROP PROCEDURE IF EXISTS inventory.usp_RecordDistributorDispatchResult;
    DROP PROCEDURE IF EXISTS inventory.usp_ClaimDistributorOrders;
    DROP PROCEDURE IF EXISTS inventory.usp_MarkDistributorOrdersReadyToSend;
    DROP PROCEDURE IF EXISTS inventory.usp_CancelDistributorOrderReservation;
    DROP PROCEDURE IF EXISTS inventory.usp_ReserveDistributorOrderStock;

    DROP TABLE IF EXISTS inventory.DistributorDispatchBatchItems;
    DROP TABLE IF EXISTS inventory.DistributorDispatchBatches;
    DROP TABLE IF EXISTS inventory.DistributorOrderReservations;
    DROP TABLE IF EXISTS inventory.DistributorTransferEvents;
    DROP TABLE IF EXISTS inventory.DistributorStockSyncBatches;
    DROP TABLE IF EXISTS inventory.DistributorStockSyncState;
    DROP TABLE IF EXISTS inventory.DistributorOrderTransfers;
END;

IF SCHEMA_ID(N'ordering') IS NOT NULL
BEGIN
    DROP TABLE IF EXISTS ordering.DistributorTransferInbox;
    DROP TABLE IF EXISTS ordering.DistributorVendorOrderStatuses;
END;

IF OBJECT_ID(N'inventory.Stocks', N'U') IS NOT NULL
BEGIN
    ALTER TABLE inventory.Stocks DROP CONSTRAINT IF EXISTS CK_Stocks_DistributorReserved_Lte_Reserved;
    ALTER TABLE inventory.Stocks DROP CONSTRAINT IF EXISTS CK_Stocks_DistributorReserved_NonNegative;
    ALTER TABLE inventory.Stocks DROP CONSTRAINT IF EXISTS CK_Stocks_OnHand_NonNegative;
    ALTER TABLE inventory.Stocks DROP CONSTRAINT IF EXISTS CK_Stocks_Reserved_NonNegative;
    ALTER TABLE inventory.Stocks DROP CONSTRAINT IF EXISTS CK_Stocks_Quarantined_NonNegative;
END;

DECLARE @drop nvarchar(max);

SET @drop = NULL;
SELECT @drop = N'ALTER TABLE inventory.Stocks DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';'
FROM sys.default_constraints AS dc
INNER JOIN sys.columns AS c ON c.default_object_id = dc.object_id
WHERE dc.parent_object_id = OBJECT_ID(N'inventory.Stocks')
  AND c.name = N'DistributorReservedQuantity';
IF @drop IS NOT NULL
    EXEC(@drop);
IF COL_LENGTH(N'inventory.Stocks', N'DistributorReservedQuantity') IS NOT NULL
    EXEC(N'ALTER TABLE inventory.Stocks DROP COLUMN DistributorReservedQuantity;');

SET @drop = NULL;
SELECT @drop = N'ALTER TABLE inventory.Warehouses DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';'
FROM sys.default_constraints AS dc
INNER JOIN sys.columns AS c ON c.default_object_id = dc.object_id
WHERE dc.parent_object_id = OBJECT_ID(N'inventory.Warehouses')
  AND c.name = N'IsDistributorManaged';
IF @drop IS NOT NULL
    EXEC(@drop);
IF COL_LENGTH(N'inventory.Warehouses', N'IsDistributorManaged') IS NOT NULL
    EXEC(N'ALTER TABLE inventory.Warehouses DROP COLUMN IsDistributorManaged;');

SET @drop = NULL;
SELECT @drop = N'ALTER TABLE ordering.Orders DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';'
FROM sys.default_constraints AS dc
INNER JOIN sys.columns AS c ON c.default_object_id = dc.object_id
WHERE dc.parent_object_id = OBJECT_ID(N'ordering.Orders')
  AND c.name = N'InventoryReservationMode';
IF @drop IS NOT NULL
    EXEC(@drop);
IF COL_LENGTH(N'ordering.Orders', N'InventoryReservationMode') IS NOT NULL
    EXEC(N'ALTER TABLE ordering.Orders DROP COLUMN InventoryReservationMode;');
IF OBJECT_ID(N'inventory.__EFMigrationsHistory', N'U') IS NOT NULL
    EXEC(N'
        DELETE FROM inventory.__EFMigrationsHistory
        WHERE MigrationId = N''20261230120000_AddDistributorAtomicReservation'';');

IF OBJECT_ID(N'ordering.__EFMigrationsHistory', N'U') IS NOT NULL
    EXEC(N'
        DELETE FROM ordering.__EFMigrationsHistory
        WHERE MigrationId IN (
            N''20261230120100_AddInventoryReservationMode'',
            N''20261230120200_AddDistributorVendorOrderStatus'');');

COMMIT TRANSACTION;

PRINT N'Rollback completed. Base inventory and ordering tables were kept.';
