-- Sample only. Replace identifiers. Do not run against production.
DECLARE @Branch uniqueidentifier = '00000000-0000-0000-0000-000000000000';
DECLARE @Token uniqueidentifier = NEWID();
DECLARE @VendorOrder uniqueidentifier;
EXEC inventory.usp_ClaimDistributorOrders @VendorBranchId = @Branch, @BatchSize = 10, @DispatchToken = @Token, @OccurredAtUtc = SYSUTCDATETIME();
-- After a successful send:
-- EXEC inventory.usp_RecordDistributorDispatchResult @VendorOrderId = @VendorOrder, @DispatchToken = @Token, @DispatchResult = N'Sent', @ExternalOrderId = N'EXT-1', @OccurredAtUtc = SYSUTCDATETIME();
-- Then call inventory.usp_ApplyDistributorStockSnapshot with a full snapshot.