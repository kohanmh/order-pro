-- Generated from Inventory.Infrastructure Database/Sql/usp_RecordDistributorDispatchResult.sql. Do not edit a second copy of the procedure.
CREATE OR ALTER PROCEDURE inventory.usp_RecordDistributorDispatchResult
    @VendorOrderId uniqueidentifier,
    @DispatchToken uniqueidentifier,
    @DispatchResult nvarchar(40),
    @ExternalOrderId nvarchar(100) = NULL,
    @OccurredAtUtc datetime2
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;

    DECLARE @State tinyint;
    DECLARE @CurrentToken uniqueidentifier;

    SELECT
        @State = TransferState,
        @CurrentToken = DispatchToken
    FROM inventory.DistributorOrderTransfers WITH (UPDLOCK, HOLDLOCK)
    WHERE VendorOrderId = @VendorOrderId;

    IF @State IS NULL
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 51012, 'Inventory.InvalidSnapshot', 1;
    END

    IF @CurrentToken IS NULL OR @CurrentToken <> @DispatchToken
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 51009, 'Inventory.ReservationConflict', 1;
    END

    IF @State = 8
    BEGIN
        ROLLBACK TRANSACTION;
        THROW 51016, 'Orders.DistributorConfirmationRequired', 1;
    END

    IF @DispatchResult = N'Sent'
    BEGIN
        UPDATE inventory.DistributorOrderTransfers
        SET
            TransferState = 3,
            ExternalOrderId = COALESCE(@ExternalOrderId, ExternalOrderId),
            SentAtUtc = @OccurredAtUtc,
            UpdatedAtUtc = @OccurredAtUtc
        WHERE VendorOrderId = @VendorOrderId
          AND TransferState IN (2, 3);
        COMMIT TRANSACTION;
        RETURN;
    END

    IF @DispatchResult = N'DefinitelyNotSent'
    BEGIN
        UPDATE inventory.DistributorOrderTransfers
        SET
            TransferState = 1,
            DispatchToken = NULL,
            UpdatedAtUtc = @OccurredAtUtc
        WHERE VendorOrderId = @VendorOrderId
          AND TransferState = 2;
        COMMIT TRANSACTION;
        RETURN;
    END

    IF @DispatchResult = N'Unknown'
    BEGIN
        UPDATE inventory.DistributorOrderTransfers
        SET
            TransferState = 8,
            UpdatedAtUtc = @OccurredAtUtc
        WHERE VendorOrderId = @VendorOrderId
          AND TransferState IN (2, 3, 8);
        COMMIT TRANSACTION;
        RETURN;
    END

    ROLLBACK TRANSACTION;
    THROW 51012, 'Inventory.InvalidSnapshot', 1;
END
