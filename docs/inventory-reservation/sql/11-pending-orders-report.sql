SELECT t.VendorOrderId, t.OrderId, t.VendorBranchId, t.TransferState, t.CreatedAtUtc, t.DispatchAttempt
FROM inventory.DistributorOrderTransfers AS t
WHERE t.TransferState IN (0, 1, 2, 3, 4, 8, 9)
ORDER BY t.CreatedAtUtc, t.VendorOrderId;