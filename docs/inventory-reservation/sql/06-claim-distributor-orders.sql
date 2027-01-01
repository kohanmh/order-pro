-- Generated from Inventory.Infrastructure Database/Sql/usp_ClaimDistributorOrders.sql. Do not edit a second copy of the procedure.
CREATE OR ALTER PROCEDURE inventory.usp_ClaimDistributorOrders
    @VendorBranchId uniqueidentifier,
    @BatchSize int,
    @DispatchToken uniqueidentifier,
    @OccurredAtUtc datetime2
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @BatchSize IS NULL OR @BatchSize < 1
        SET @BatchSize = 1;
    IF @BatchSize > 100
        SET @BatchSize = 100;

    BEGIN TRANSACTION;

    DECLARE @ResourceName nvarchar(255) = N'OrderPro:Inventory:Branch:' + LOWER(CONVERT(nvarchar(36), @VendorBranchId));
    DECLARE @LockResult int;
    EXEC @LockResult = sys.sp_getapplock
        @Resource = @ResourceName,
        @LockMode = 'Shared',
        @LockOwner = 'Transaction',
        @LockTimeout = 5000,
        @DbPrincipal = 'public';
    IF @LockResult < 0
        THROW 51005, 'Inventory.ReservationBusy', 1;

    IF EXISTS (SELECT 1 FROM inventory.DistributorDispatchBatches WHERE DispatchToken = @DispatchToken)
    BEGIN
        SELECT i.VendorOrderId
        FROM inventory.DistributorDispatchBatchItems AS i
        WHERE i.DispatchToken = @DispatchToken
        ORDER BY i.VendorOrderId;
        COMMIT TRANSACTION;
        RETURN;
    END

    INSERT INTO inventory.DistributorDispatchBatches (DispatchToken, VendorBranchId, BatchSize, CreatedAtUtc)
    VALUES (@DispatchToken, @VendorBranchId, @BatchSize, @OccurredAtUtc);

    CREATE TABLE #Claimed (VendorOrderId uniqueidentifier NOT NULL PRIMARY KEY);

    INSERT INTO #Claimed (VendorOrderId)
    SELECT TOP (@BatchSize) t.VendorOrderId
    FROM inventory.DistributorOrderTransfers AS t WITH (UPDLOCK, ROWLOCK)
    WHERE t.VendorBranchId = @VendorBranchId
      AND t.TransferState = 1
    ORDER BY t.CreatedAtUtc, t.VendorOrderId;

    UPDATE t
    SET
        t.TransferState = 2,
        t.DispatchToken = @DispatchToken,
        t.DispatchAttempt = t.DispatchAttempt + 1,
        t.ClaimedAtUtc = @OccurredAtUtc,
        t.UpdatedAtUtc = @OccurredAtUtc
    FROM inventory.DistributorOrderTransfers AS t
    INNER JOIN #Claimed AS c ON c.VendorOrderId = t.VendorOrderId
    WHERE t.TransferState = 1;

    INSERT INTO inventory.DistributorDispatchBatchItems (DispatchToken, VendorOrderId)
    SELECT @DispatchToken, VendorOrderId FROM #Claimed;

    SELECT VendorOrderId FROM #Claimed ORDER BY VendorOrderId;
    COMMIT TRANSACTION;
END
