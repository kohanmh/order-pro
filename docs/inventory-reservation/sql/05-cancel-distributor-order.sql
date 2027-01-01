-- Generated from Inventory.Infrastructure Database/Sql/usp_CancelDistributorOrderReservation.sql. Do not edit a second copy of the procedure.
CREATE OR ALTER PROCEDURE inventory.usp_CancelDistributorOrderReservation
    @OrderId uniqueidentifier,
    @VendorOrderId uniqueidentifier = NULL,
    @ReasonCode nvarchar(100),
    @IdempotencyKey nvarchar(180),
    @OccurredAtUtc datetime2
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @@TRANCOUNT = 0
        THROW 51000, 'Inventory.TransactionRequired', 1;

    IF @OrderId IS NULL OR @OrderId = '00000000-0000-0000-0000-000000000000'
        THROW 51003, 'Inventory.InvalidLine', 1;

    CREATE TABLE #Targets
    (
        VendorOrderId uniqueidentifier NOT NULL PRIMARY KEY,
        VendorBranchId uniqueidentifier NOT NULL,
        TransferState tinyint NOT NULL
    );

    DECLARE @BranchId uniqueidentifier;
    DECLARE @ResourceName nvarchar(255);
    DECLARE @LockResult int;
    DECLARE branch_cursor CURSOR LOCAL FAST_FORWARD FOR
        SELECT DISTINCT VendorBranchId
        FROM inventory.DistributorOrderTransfers
        WHERE OrderId = @OrderId
          AND (@VendorOrderId IS NULL OR VendorOrderId = @VendorOrderId)
        ORDER BY VendorBranchId;
    OPEN branch_cursor;
    FETCH NEXT FROM branch_cursor INTO @BranchId;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @ResourceName = N'OrderPro:Inventory:Branch:' + LOWER(CONVERT(nvarchar(36), @BranchId));
        EXEC @LockResult = sys.sp_getapplock
            @Resource = @ResourceName,
            @LockMode = 'Shared',
            @LockOwner = 'Transaction',
            @LockTimeout = 5000,
            @DbPrincipal = 'public';
        IF @LockResult < 0
            THROW 51005, 'Inventory.ReservationBusy', 1;
        FETCH NEXT FROM branch_cursor INTO @BranchId;
    END
    CLOSE branch_cursor;
    DEALLOCATE branch_cursor;

    INSERT INTO #Targets (VendorOrderId, VendorBranchId, TransferState)
    SELECT t.VendorOrderId, t.VendorBranchId, t.TransferState
    FROM inventory.DistributorOrderTransfers AS t WITH (UPDLOCK, HOLDLOCK)
    WHERE t.OrderId = @OrderId
      AND (@VendorOrderId IS NULL OR t.VendorOrderId = @VendorOrderId)
    ORDER BY t.VendorOrderId;

    IF NOT EXISTS (SELECT 1 FROM #Targets)
        RETURN;

    IF EXISTS (SELECT 1 FROM #Targets WHERE TransferState IN (5, 6, 7))
       AND NOT EXISTS (SELECT 1 FROM #Targets WHERE TransferState IN (0, 1))
        RETURN;

    IF EXISTS (SELECT 1 FROM #Targets WHERE TransferState NOT IN (0, 1, 5, 6, 7))
        THROW 51016, 'Orders.DistributorConfirmationRequired', 1;

    CREATE TABLE #Release
    (
        StockId uniqueidentifier NOT NULL,
        Quantity decimal(12, 2) NOT NULL
    );

    INSERT INTO #Release (StockId, Quantity)
    SELECT r.StockId, SUM(r.Quantity)
    FROM inventory.DistributorOrderReservations AS r
    INNER JOIN #Targets AS t ON t.VendorOrderId = r.VendorOrderId
    WHERE r.ReservationState = 0
      AND t.TransferState IN (0, 1)
    GROUP BY r.StockId;

    DECLARE @StockId uniqueidentifier;
    DECLARE stock_cursor CURSOR LOCAL FAST_FORWARD FOR
        SELECT StockId FROM #Release ORDER BY StockId;
    OPEN stock_cursor;
    FETCH NEXT FROM stock_cursor INTO @StockId;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SELECT 1 FROM inventory.Stocks WITH (UPDLOCK, HOLDLOCK) WHERE Id = @StockId;
        FETCH NEXT FROM stock_cursor INTO @StockId;
    END
    CLOSE stock_cursor;
    DEALLOCATE stock_cursor;

    UPDATE s
    SET
        s.ReservedQuantity = s.ReservedQuantity - r.Quantity,
        s.DistributorReservedQuantity = s.DistributorReservedQuantity - r.Quantity,
        s.UpdatedAtUtc = @OccurredAtUtc
    FROM inventory.Stocks AS s
    INNER JOIN #Release AS r ON r.StockId = s.Id
    WHERE s.ReservedQuantity >= r.Quantity
      AND s.DistributorReservedQuantity >= r.Quantity;

    IF @@ROWCOUNT <> (SELECT COUNT(*) FROM #Release) AND EXISTS (SELECT 1 FROM #Release)
        THROW 51011, 'Inventory.UpdateMismatch', 1;

    UPDATE r
    SET
        r.ReservationState = 3,
        r.ClosedAtUtc = @OccurredAtUtc,
        r.CloseReason = LEFT(ISNULL(@ReasonCode, N'cancelled'), 100)
    FROM inventory.DistributorOrderReservations AS r
    INNER JOIN #Targets AS t ON t.VendorOrderId = r.VendorOrderId
    WHERE r.ReservationState = 0
      AND t.TransferState IN (0, 1);

    UPDATE t
    SET
        t.TransferState = 7,
        t.UpdatedAtUtc = @OccurredAtUtc,
        t.DecidedAtUtc = @OccurredAtUtc
    FROM inventory.DistributorOrderTransfers AS t
    INNER JOIN #Targets AS x ON x.VendorOrderId = t.VendorOrderId
    WHERE t.TransferState IN (0, 1);

    INSERT INTO inventory.StockMovements
    (
        Id, StockId, Quantity, MovementType, IdempotencyKey, CorrelationId, BalanceAfter, CreatedAtUtc
    )
    SELECT
        NEWID(),
        r.StockId,
        r.Quantity,
        N'DistributorCancelled',
        LEFT(N'distributor-cancel:' + ISNULL(@IdempotencyKey, N'') + N':' + LOWER(REPLACE(CONVERT(nvarchar(36), r.StockId), '-', '')), 180),
        @OrderId,
        s.OnHandQuantity,
        @OccurredAtUtc
    FROM #Release AS r
    INNER JOIN inventory.Stocks AS s ON s.Id = r.StockId
    WHERE NOT EXISTS
    (
        SELECT 1
        FROM inventory.StockMovements AS m
        WHERE m.IdempotencyKey = LEFT(N'distributor-cancel:' + ISNULL(@IdempotencyKey, N'') + N':' + LOWER(REPLACE(CONVERT(nvarchar(36), r.StockId), '-', '')), 180)
    );
END
