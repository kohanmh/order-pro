-- Explicit branch to warehouse mapping. Replace the sample identifiers before execution.
-- This script does not pick the first warehouse.

-- UPDATE inventory.Warehouses
-- SET IsDistributorManaged = 1
-- WHERE Id = '00000000-0000-0000-0000-000000000000'
--   AND VendorBranchId = '00000000-0000-0000-0000-000000000000'
--   AND IsActive = 1;