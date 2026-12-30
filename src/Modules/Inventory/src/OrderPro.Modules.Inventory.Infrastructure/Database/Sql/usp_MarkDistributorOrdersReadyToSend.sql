CREATE OR ALTER PROCEDURE inventory.usp_MarkDistributorOrdersReadyToSend
    @OrderId uniqueidentifier,
    @OccurredAtUtc datetime2
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @@TRANCOUNT = 0
        THROW 51000, 'Inventory.TransactionRequired', 1;

    UPDATE inventory.DistributorOrderTransfers
    SET
        TransferState = 1,
        UpdatedAtUtc = @OccurredAtUtc
    WHERE OrderId = @OrderId
      AND TransferState = 0;
END
