SELECT t.VendorOrderId, t.OrderId, t.TransferState, t.ExternalInvoiceNumber, t.UpdatedAtUtc
FROM inventory.DistributorOrderTransfers AS t
WHERE t.TransferState IN (4, 5, 6, 8, 9)
ORDER BY t.UpdatedAtUtc;