-- Read-only checks that can run before the distributor reservation columns exist.
-- This script does not delete, merge, or rewrite rows.
-- Blocking findings raise an error after the result sets are returned.
-- References to columns added by the upgrade use dynamic SQL so this batch compiles beforehand.

SET NOCOUNT ON;

IF OBJECT_ID(N'inventory.Stocks', N'U') IS NULL
   OR OBJECT_ID(N'inventory.Warehouses', N'U') IS NULL
   OR OBJECT_ID(N'ordering.Orders', N'U') IS NULL
    THROW 51000, 'Inventory.BaseSchemaMissing', 1;

SELECT WarehouseId, ProductId, COUNT(*) AS ActiveDuplicates
FROM inventory.Stocks
WHERE IsActive = 1
GROUP BY WarehouseId, ProductId
HAVING COUNT(*) > 1;

SELECT Id, WarehouseId, ProductId, OnHandQuantity, ReservedQuantity, QuarantinedQuantity
FROM inventory.Stocks
WHERE OnHandQuantity < 0
   OR ReservedQuantity < 0
   OR QuarantinedQuantity < 0;

SELECT Id, Code, Name, VendorBranchId
FROM inventory.Warehouses
WHERE IsActive = 1
  AND VendorBranchId IS NULL;

SELECT VendorBranchId, COUNT(*) AS ActiveWarehouses
FROM inventory.Warehouses
WHERE IsActive = 1
  AND VendorBranchId IS NOT NULL
GROUP BY VendorBranchId
HAVING COUNT(*) > 1;

IF COL_LENGTH(N'inventory.Stocks', N'DistributorReservedQuantity') IS NOT NULL
    EXEC(N'
        SELECT Id, OnHandQuantity, ReservedQuantity, DistributorReservedQuantity, QuarantinedQuantity
        FROM inventory.Stocks
        WHERE DistributorReservedQuantity < 0
           OR DistributorReservedQuantity > ReservedQuantity;');

IF COL_LENGTH(N'inventory.Warehouses', N'IsDistributorManaged') IS NOT NULL
    EXEC(N'
        SELECT VendorBranchId, COUNT(*) AS ActiveDistributorWarehouses
        FROM inventory.Warehouses
        WHERE IsActive = 1
          AND IsDistributorManaged = 1
          AND VendorBranchId IS NOT NULL
        GROUP BY VendorBranchId
        HAVING COUNT(*) > 1;');

IF EXISTS (
    SELECT 1
    FROM inventory.Stocks
    WHERE IsActive = 1
    GROUP BY WarehouseId, ProductId
    HAVING COUNT(*) > 1)
    THROW 51021, 'Inventory.DuplicateActiveStock', 1;

IF EXISTS (
    SELECT 1
    FROM inventory.Stocks
    WHERE OnHandQuantity < 0
       OR ReservedQuantity < 0
       OR QuarantinedQuantity < 0)
    THROW 51021, 'Inventory.InvalidStockQuantity', 1;

IF COL_LENGTH(N'inventory.Stocks', N'DistributorReservedQuantity') IS NOT NULL
    EXEC(N'
        IF EXISTS (
            SELECT 1
            FROM inventory.Stocks
            WHERE DistributorReservedQuantity < 0
               OR DistributorReservedQuantity > ReservedQuantity)
            THROW 51021, ''Inventory.InvalidStockQuantity'', 1;');

IF COL_LENGTH(N'inventory.Warehouses', N'IsDistributorManaged') IS NOT NULL
    EXEC(N'
        IF EXISTS (
            SELECT 1
            FROM inventory.Warehouses
            WHERE IsActive = 1
              AND IsDistributorManaged = 1
              AND VendorBranchId IS NOT NULL
            GROUP BY VendorBranchId
            HAVING COUNT(*) > 1)
            THROW 51022, ''Inventory.DuplicateDistributorWarehouse'', 1;');

PRINT N'Preflight completed. Review warehouses with a missing or shared VendorBranchId before mapping.';
