-- Generated from Inventory.Infrastructure Database/Sql/usp_ReserveDistributorOrderStock.sql. Do not edit a second copy of the procedure.
CREATE OR ALTER PROCEDURE inventory.usp_ReserveDistributorOrderStock
    @OrderId uniqueidentifier,
    @CustomerId uniqueidentifier,
    @StoreId uniqueidentifier,
    @LinesJson nvarchar(max),
    @OccurredAtUtc datetime2
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @@TRANCOUNT = 0
        THROW 51000, 'Inventory.TransactionRequired', 1;

    IF @OrderId IS NULL OR @OrderId = '00000000-0000-0000-0000-000000000000'
        THROW 51003, 'Inventory.InvalidLine', 1;

    IF @LinesJson IS NULL OR ISJSON(@LinesJson) <> 1
        THROW 51001, 'Inventory.InvalidJson', 1;

    CREATE TABLE #Lines
    (
        VendorOrderId uniqueidentifier NOT NULL,
        VendorId uniqueidentifier NOT NULL,
        VendorBranchId uniqueidentifier NOT NULL,
        OrderLineId uniqueidentifier NOT NULL,
        ProductId uniqueidentifier NOT NULL,
        VendorProductId uniqueidentifier NOT NULL,
        Quantity decimal(12, 2) NOT NULL,
        IsGift bit NOT NULL
    );

    INSERT INTO #Lines
    (
        VendorOrderId, VendorId, VendorBranchId, OrderLineId, ProductId, VendorProductId, Quantity, IsGift
    )
    SELECT
        vendorOrderId, vendorId, vendorBranchId, orderLineId, productId, vendorProductId, quantity, ISNULL(isGift, 0)
    FROM OPENJSON(@LinesJson)
    WITH
    (
        vendorOrderId uniqueidentifier '$.vendorOrderId',
        vendorId uniqueidentifier '$.vendorId',
        vendorBranchId uniqueidentifier '$.vendorBranchId',
        orderLineId uniqueidentifier '$.orderLineId',
        productId uniqueidentifier '$.productId',
        vendorProductId uniqueidentifier '$.vendorProductId',
        quantity decimal(12, 2) '$.quantity',
        isGift bit '$.isGift'
    );

    IF NOT EXISTS (SELECT 1 FROM #Lines)
        THROW 51002, 'Inventory.EmptyLines', 1;

    IF EXISTS
    (
        SELECT 1
        FROM #Lines
        WHERE VendorOrderId = '00000000-0000-0000-0000-000000000000'
           OR VendorId = '00000000-0000-0000-0000-000000000000'
           OR VendorBranchId = '00000000-0000-0000-0000-000000000000'
           OR OrderLineId = '00000000-0000-0000-0000-000000000000'
           OR ProductId = '00000000-0000-0000-0000-000000000000'
           OR VendorProductId = '00000000-0000-0000-0000-000000000000'
           OR Quantity <= 0
           OR Quantity <> FLOOR(Quantity)
    )
        THROW 51003, 'Inventory.InvalidLine', 1;

    IF EXISTS (SELECT OrderLineId FROM #Lines GROUP BY OrderLineId HAVING COUNT(*) > 1)
        THROW 51004, 'Inventory.DuplicateLine', 1;

    DECLARE @BranchId uniqueidentifier;
    DECLARE @ResourceName nvarchar(255);
    DECLARE @LockResult int;

    DECLARE branch_cursor CURSOR LOCAL FAST_FORWARD FOR
        SELECT DISTINCT VendorBranchId FROM #Lines ORDER BY VendorBranchId;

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

    CREATE TABLE #Resolved
    (
        VendorOrderId uniqueidentifier NOT NULL,
        VendorId uniqueidentifier NOT NULL,
        VendorBranchId uniqueidentifier NOT NULL,
        OrderLineId uniqueidentifier NOT NULL,
        ProductId uniqueidentifier NOT NULL,
        VendorProductId uniqueidentifier NOT NULL,
        Quantity decimal(12, 2) NOT NULL,
        WarehouseId uniqueidentifier NOT NULL,
        StockId uniqueidentifier NOT NULL
    );

    INSERT INTO #Resolved
    (
        VendorOrderId, VendorId, VendorBranchId, OrderLineId, ProductId, VendorProductId, Quantity, WarehouseId, StockId
    )
    SELECT
        l.VendorOrderId,
        l.VendorId,
        l.VendorBranchId,
        l.OrderLineId,
        l.ProductId,
        l.VendorProductId,
        l.Quantity,
        w.Id,
        s.Id
    FROM #Lines AS l
    INNER JOIN inventory.Warehouses AS w
        ON w.VendorBranchId = l.VendorBranchId
       AND w.IsActive = 1
       AND w.IsDistributorManaged = 1
    INNER JOIN inventory.Stocks AS s
        ON s.WarehouseId = w.Id
       AND s.ProductId = l.ProductId
       AND s.IsActive = 1;

    IF EXISTS
    (
        SELECT l.VendorBranchId
        FROM #Lines AS l
        LEFT JOIN inventory.Warehouses AS w
            ON w.VendorBranchId = l.VendorBranchId
           AND w.IsActive = 1
           AND w.IsDistributorManaged = 1
        GROUP BY l.VendorBranchId
        HAVING COUNT(DISTINCT w.Id) <> 1
    )
        THROW 51006, 'Inventory.InvalidWarehouse', 1;

    IF (SELECT COUNT(*) FROM #Resolved) <> (SELECT COUNT(*) FROM #Lines)
        THROW 51007, 'Inventory.StockNotFound', 1;

    CREATE TABLE #RequiredStocks
    (
        StockId uniqueidentifier NOT NULL PRIMARY KEY,
        RequiredQuantity decimal(12, 2) NOT NULL
    );

    INSERT INTO #RequiredStocks (StockId, RequiredQuantity)
    SELECT StockId, SUM(Quantity)
    FROM #Resolved
    GROUP BY StockId;

    DECLARE @StockId uniqueidentifier;
    DECLARE stock_cursor CURSOR LOCAL FAST_FORWARD FOR
        SELECT StockId FROM #RequiredStocks ORDER BY StockId;
    OPEN stock_cursor;
    FETCH NEXT FROM stock_cursor INTO @StockId;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SELECT 1
        FROM inventory.Stocks WITH (UPDLOCK, HOLDLOCK)
        WHERE Id = @StockId;
        FETCH NEXT FROM stock_cursor INTO @StockId;
    END
    CLOSE stock_cursor;
    DEALLOCATE stock_cursor;

    DECLARE @ExistingCount int =
    (
        SELECT COUNT(*)
        FROM inventory.DistributorOrderReservations
        WHERE OrderId = @OrderId
    );
    DECLARE @ExpectedCount int = (SELECT COUNT(*) FROM #Lines);

    IF @ExistingCount > 0
    BEGIN
        IF @ExistingCount <> @ExpectedCount
            THROW 51010, 'Inventory.PartialReservation', 1;

        IF EXISTS
        (
            SELECT 1
            FROM #Resolved AS r
            LEFT JOIN inventory.DistributorOrderReservations AS e
                ON e.OrderLineId = r.OrderLineId
            WHERE e.OrderLineId IS NULL
               OR e.Quantity <> r.Quantity
               OR e.ProductId <> r.ProductId
               OR e.VendorOrderId <> r.VendorOrderId
               OR e.StockId <> r.StockId
        )
            THROW 51009, 'Inventory.ReservationConflict', 1;

        RETURN;
    END

    IF EXISTS
    (
        SELECT 1
        FROM inventory.StockReservations AS sr
        INNER JOIN #Lines AS l ON l.OrderLineId = sr.OrderItemId
        WHERE sr.Status = N'active'
    )
        THROW 51009, 'Inventory.ReservationConflict', 1;

    IF EXISTS
    (
        SELECT 1
        FROM #RequiredStocks AS r
        INNER JOIN inventory.Stocks AS s ON s.Id = r.StockId
        WHERE s.IsActive <> 1
           OR (s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity) < r.RequiredQuantity
    )
        THROW 51008, 'Inventory.InsufficientStock', 1;

    CREATE TABLE #UpdatedStocks
    (
        Id uniqueidentifier NOT NULL,
        OnHandQuantity decimal(12, 2) NOT NULL,
        ReservedQuantity decimal(12, 2) NOT NULL,
        DistributorReservedQuantity decimal(12, 2) NOT NULL
    );

    UPDATE s
    SET
        s.ReservedQuantity = s.ReservedQuantity + r.RequiredQuantity,
        s.DistributorReservedQuantity = s.DistributorReservedQuantity + r.RequiredQuantity,
        s.UpdatedAtUtc = @OccurredAtUtc
    OUTPUT
        inserted.Id,
        inserted.OnHandQuantity,
        inserted.ReservedQuantity,
        inserted.DistributorReservedQuantity
    INTO #UpdatedStocks
    FROM inventory.Stocks AS s
    INNER JOIN #RequiredStocks AS r
        ON r.StockId = s.Id
    WHERE s.IsActive = 1
      AND s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity >= r.RequiredQuantity;

    IF (SELECT COUNT(*) FROM #UpdatedStocks) <> (SELECT COUNT(*) FROM #RequiredStocks)
        THROW 51011, 'Inventory.UpdateMismatch', 1;

    INSERT INTO inventory.DistributorOrderTransfers
    (
        VendorOrderId, OrderId, VendorId, VendorBranchId, WarehouseId, TransferState,
        DispatchAttempt, CreatedAtUtc, UpdatedAtUtc
    )
    SELECT DISTINCT
        r.VendorOrderId, @OrderId, r.VendorId, r.VendorBranchId, r.WarehouseId, 0,
        0, @OccurredAtUtc, @OccurredAtUtc
    FROM #Resolved AS r
    WHERE NOT EXISTS
    (
        SELECT 1
        FROM inventory.DistributorOrderTransfers AS t
        WHERE t.VendorOrderId = r.VendorOrderId
    );

    INSERT INTO inventory.DistributorOrderReservations
    (
        OrderLineId, VendorOrderId, OrderId, StockId, ProductId, VendorBranchId, WarehouseId,
        Quantity, ReservationState, CreatedAtUtc
    )
    SELECT
        r.OrderLineId, r.VendorOrderId, @OrderId, r.StockId, r.ProductId, r.VendorBranchId, r.WarehouseId,
        r.Quantity, 0, @OccurredAtUtc
    FROM #Resolved AS r;

    INSERT INTO inventory.StockMovements
    (
        Id, StockId, Quantity, MovementType, IdempotencyKey, CorrelationId, BalanceAfter, CreatedAtUtc
    )
    SELECT
        NEWID(),
        r.StockId,
        r.Quantity,
        N'DistributorReserve',
        N'distributor-reserve:' + LOWER(REPLACE(CONVERT(nvarchar(36), r.OrderLineId), '-', '')),
        @OrderId,
        s.OnHandQuantity,
        @OccurredAtUtc
    FROM #Resolved AS r
    INNER JOIN inventory.Stocks AS s ON s.Id = r.StockId;
END
