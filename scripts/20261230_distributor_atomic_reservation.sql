-- OrderPro distributor atomic reservation schema upgrade
-- Generated from these EF migrations:
--   20261230120000_AddDistributorAtomicReservation
--   20261230120100_AddInventoryReservationMode
--   20261230120200_AddDistributorVendorOrderStatus
-- Canonical sources:
--   Inventory.Infrastructure/Database/Sql/schema-upgrade.sql
--   Ordering.Infrastructure/Database/Sql/distributor-ordering-upgrade.sql
--   Inventory.Infrastructure/Database/Sql/usp_*.sql
-- Re-runnable. Run preflight checks before this script.
-- This script does not map warehouses and does not enable the application feature flag.
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO
-- Idempotent inventory schema upgrade for distributor atomic reservation.
-- Procedure bodies are applied separately from the canonical Database/Sql procedure files.
-- Statements that reference newly added columns use dynamic SQL because SQL Server
-- compiles the whole batch before the ALTER TABLE statements run.

IF COL_LENGTH(N'inventory.Stocks', N'DistributorReservedQuantity') IS NULL
    ALTER TABLE inventory.Stocks
        ADD DistributorReservedQuantity decimal(12, 2) NOT NULL
            CONSTRAINT DF_Stocks_DistributorReservedQuantity DEFAULT (0);

IF COL_LENGTH(N'inventory.Warehouses', N'IsDistributorManaged') IS NULL
    ALTER TABLE inventory.Warehouses
        ADD IsDistributorManaged bit NOT NULL
            CONSTRAINT DF_Warehouses_IsDistributorManaged DEFAULT (0);

EXEC(N'
IF EXISTS (
    SELECT 1
    FROM inventory.Stocks
    WHERE OnHandQuantity < 0
       OR ReservedQuantity < 0
       OR QuarantinedQuantity < 0
       OR DistributorReservedQuantity < 0
       OR DistributorReservedQuantity > ReservedQuantity)
    THROW 51021, ''Inventory.InvalidStockQuantity'', 1;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N''CK_Stocks_OnHand_NonNegative'' AND parent_object_id = OBJECT_ID(N''inventory.Stocks''))
    ALTER TABLE inventory.Stocks ADD CONSTRAINT CK_Stocks_OnHand_NonNegative CHECK (OnHandQuantity >= 0);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N''CK_Stocks_Reserved_NonNegative'' AND parent_object_id = OBJECT_ID(N''inventory.Stocks''))
    ALTER TABLE inventory.Stocks ADD CONSTRAINT CK_Stocks_Reserved_NonNegative CHECK (ReservedQuantity >= 0);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N''CK_Stocks_DistributorReserved_NonNegative'' AND parent_object_id = OBJECT_ID(N''inventory.Stocks''))
    ALTER TABLE inventory.Stocks ADD CONSTRAINT CK_Stocks_DistributorReserved_NonNegative CHECK (DistributorReservedQuantity >= 0);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N''CK_Stocks_Quarantined_NonNegative'' AND parent_object_id = OBJECT_ID(N''inventory.Stocks''))
    ALTER TABLE inventory.Stocks ADD CONSTRAINT CK_Stocks_Quarantined_NonNegative CHECK (QuarantinedQuantity >= 0);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N''CK_Stocks_DistributorReserved_Lte_Reserved'' AND parent_object_id = OBJECT_ID(N''inventory.Stocks''))
    ALTER TABLE inventory.Stocks ADD CONSTRAINT CK_Stocks_DistributorReserved_Lte_Reserved CHECK (DistributorReservedQuantity <= ReservedQuantity);

IF EXISTS (
    SELECT WarehouseId, ProductId
    FROM inventory.Stocks
    WHERE IsActive = 1
    GROUP BY WarehouseId, ProductId
    HAVING COUNT(*) > 1)
    THROW 51021, ''Inventory.DuplicateActiveStock'', 1;

IF EXISTS (
    SELECT VendorBranchId
    FROM inventory.Warehouses
    WHERE IsActive = 1 AND IsDistributorManaged = 1 AND VendorBranchId IS NOT NULL
    GROUP BY VendorBranchId
    HAVING COUNT(*) > 1)
    THROW 51022, ''Inventory.DuplicateDistributorWarehouse'', 1;
');

IF OBJECT_ID(N'inventory.DistributorOrderTransfers', N'U') IS NULL
BEGIN
    CREATE TABLE inventory.DistributorOrderTransfers
    (
        VendorOrderId uniqueidentifier NOT NULL,
        OrderId uniqueidentifier NOT NULL,
        VendorId uniqueidentifier NOT NULL,
        VendorBranchId uniqueidentifier NOT NULL,
        WarehouseId uniqueidentifier NOT NULL,
        TransferState tinyint NOT NULL,
        ExternalOrderId nvarchar(100) NULL,
        ExternalInvoiceId nvarchar(100) NULL,
        ExternalInvoiceNumber nvarchar(100) NULL,
        ExternalStatusCode nvarchar(100) NULL,
        ExternalStatusDescription nvarchar(500) NULL,
        DispatchToken uniqueidentifier NULL,
        DispatchAttempt int NOT NULL,
        ClaimedAtUtc datetime2 NULL,
        SentAtUtc datetime2 NULL,
        DecidedAtUtc datetime2 NULL,
        ReconciledBatchId uniqueidentifier NULL,
        CreatedAtUtc datetime2 NOT NULL,
        UpdatedAtUtc datetime2 NOT NULL,
        RowVersion rowversion NOT NULL,
        CONSTRAINT PK_DistributorOrderTransfers PRIMARY KEY (VendorOrderId)
    );
END;

IF OBJECT_ID(N'inventory.DistributorOrderReservations', N'U') IS NULL
BEGIN
    CREATE TABLE inventory.DistributorOrderReservations
    (
        OrderLineId uniqueidentifier NOT NULL,
        VendorOrderId uniqueidentifier NOT NULL,
        OrderId uniqueidentifier NOT NULL,
        StockId uniqueidentifier NOT NULL,
        ProductId uniqueidentifier NOT NULL,
        VendorBranchId uniqueidentifier NOT NULL,
        WarehouseId uniqueidentifier NOT NULL,
        Quantity decimal(12, 2) NOT NULL,
        ReservationState tinyint NOT NULL,
        CreatedAtUtc datetime2 NOT NULL,
        ClosedAtUtc datetime2 NULL,
        ClosedBatchId uniqueidentifier NULL,
        CloseReason nvarchar(100) NULL,
        RowVersion rowversion NOT NULL,
        CONSTRAINT PK_DistributorOrderReservations PRIMARY KEY (OrderLineId),
        CONSTRAINT FK_DistributorOrderReservations_DistributorOrderTransfers_VendorOrderId
            FOREIGN KEY (VendorOrderId) REFERENCES inventory.DistributorOrderTransfers (VendorOrderId),
        CONSTRAINT FK_DistributorOrderReservations_Stocks_StockId
            FOREIGN KEY (StockId) REFERENCES inventory.Stocks (Id),
        CONSTRAINT CK_DistributorOrderReservations_Quantity CHECK (Quantity > 0)
    );
END;

IF OBJECT_ID(N'inventory.DistributorStockSyncState', N'U') IS NULL
BEGIN
    CREATE TABLE inventory.DistributorStockSyncState
    (
        VendorBranchId uniqueidentifier NOT NULL,
        WarehouseId uniqueidentifier NOT NULL,
        LastAppliedBatchId uniqueidentifier NULL,
        LastAppliedSequence bigint NOT NULL CONSTRAINT DF_DistributorStockSyncState_LastAppliedSequence DEFAULT (0),
        LastSourceCapturedAtUtc datetime2 NULL,
        LastSuccessfulSyncAtUtc datetime2 NULL,
        LastStockCount int NOT NULL CONSTRAINT DF_DistributorStockSyncState_LastStockCount DEFAULT (0),
        LastPendingReservationCount int NOT NULL CONSTRAINT DF_DistributorStockSyncState_LastPendingReservationCount DEFAULT (0),
        RowVersion rowversion NOT NULL,
        CONSTRAINT PK_DistributorStockSyncState PRIMARY KEY (VendorBranchId)
    );
END;

IF OBJECT_ID(N'inventory.DistributorStockSyncBatches', N'U') IS NULL
BEGIN
    CREATE TABLE inventory.DistributorStockSyncBatches
    (
        BatchId uniqueidentifier NOT NULL,
        VendorBranchId uniqueidentifier NOT NULL,
        SourceSequence bigint NOT NULL,
        PayloadHash binary(32) NOT NULL,
        SourceCapturedAtUtc datetime2 NOT NULL,
        AppliedAtUtc datetime2 NOT NULL,
        StockCount int NOT NULL,
        AcceptedOrderCount int NOT NULL,
        RejectedOrderCount int NOT NULL,
        PendingOrderCount int NOT NULL,
        ShortageCount int NOT NULL,
        CONSTRAINT PK_DistributorStockSyncBatches PRIMARY KEY (BatchId)
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_DistributorStockSyncBatches_BranchSequence' AND object_id = OBJECT_ID(N'inventory.DistributorStockSyncBatches'))
    CREATE UNIQUE INDEX UX_DistributorStockSyncBatches_BranchSequence
        ON inventory.DistributorStockSyncBatches (VendorBranchId, SourceSequence);

IF OBJECT_ID(N'inventory.DistributorTransferEvents', N'U') IS NULL
BEGIN
    CREATE TABLE inventory.DistributorTransferEvents
    (
        EventId uniqueidentifier NOT NULL,
        BatchId uniqueidentifier NOT NULL,
        VendorOrderId uniqueidentifier NOT NULL,
        OrderId uniqueidentifier NOT NULL,
        EventType nvarchar(60) NOT NULL,
        Payload nvarchar(max) NOT NULL,
        OccurredAtUtc datetime2 NOT NULL,
        ProcessedAtUtc datetime2 NULL,
        AttemptCount int NOT NULL CONSTRAINT DF_DistributorTransferEvents_AttemptCount DEFAULT (0),
        NextAttemptAtUtc datetime2 NULL,
        LastError nvarchar(1000) NULL,
        RowVersion rowversion NOT NULL,
        CONSTRAINT PK_DistributorTransferEvents PRIMARY KEY (EventId)
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_DistributorTransferEvents_BatchOrderType' AND object_id = OBJECT_ID(N'inventory.DistributorTransferEvents'))
    CREATE UNIQUE INDEX UX_DistributorTransferEvents_BatchOrderType
        ON inventory.DistributorTransferEvents (BatchId, VendorOrderId, EventType);

IF OBJECT_ID(N'inventory.DistributorDispatchBatches', N'U') IS NULL
BEGIN
    CREATE TABLE inventory.DistributorDispatchBatches
    (
        DispatchToken uniqueidentifier NOT NULL,
        VendorBranchId uniqueidentifier NOT NULL,
        BatchSize int NOT NULL,
        CreatedAtUtc datetime2 NOT NULL,
        CONSTRAINT PK_DistributorDispatchBatches PRIMARY KEY (DispatchToken)
    );
END;

IF OBJECT_ID(N'inventory.DistributorDispatchBatchItems', N'U') IS NULL
BEGIN
    CREATE TABLE inventory.DistributorDispatchBatchItems
    (
        DispatchToken uniqueidentifier NOT NULL,
        VendorOrderId uniqueidentifier NOT NULL,
        CONSTRAINT PK_DistributorDispatchBatchItems PRIMARY KEY (DispatchToken, VendorOrderId),
        CONSTRAINT FK_DistributorDispatchBatchItems_DistributorDispatchBatches_DispatchToken
            FOREIGN KEY (DispatchToken) REFERENCES inventory.DistributorDispatchBatches (DispatchToken),
        CONSTRAINT FK_DistributorDispatchBatchItems_DistributorOrderTransfers_VendorOrderId
            FOREIGN KEY (VendorOrderId) REFERENCES inventory.DistributorOrderTransfers (VendorOrderId)
    );
END;
GO
-- Idempotent ordering schema upgrade for distributor transfer status.

IF COL_LENGTH(N'ordering.Orders', N'InventoryReservationMode') IS NULL
    ALTER TABLE ordering.Orders
        ADD InventoryReservationMode tinyint NOT NULL
            CONSTRAINT DF_Orders_InventoryReservationMode DEFAULT (0);

IF OBJECT_ID(N'ordering.DistributorVendorOrderStatuses', N'U') IS NULL
BEGIN
    CREATE TABLE ordering.DistributorVendorOrderStatuses
    (
        VendorOrderId uniqueidentifier NOT NULL,
        OrderId uniqueidentifier NOT NULL,
        VendorBranchId uniqueidentifier NOT NULL,
        TransferState nvarchar(60) NOT NULL,
        ExternalOrderId nvarchar(100) NULL,
        ExternalInvoiceId nvarchar(100) NULL,
        ExternalInvoiceNumber nvarchar(100) NULL,
        ExternalStatusCode nvarchar(100) NULL,
        CompensationState nvarchar(60) NOT NULL,
        UpdatedAtUtc datetime2 NOT NULL,
        RowVersion rowversion NOT NULL,
        CONSTRAINT PK_DistributorVendorOrderStatuses PRIMARY KEY (VendorOrderId)
    );
END;

IF OBJECT_ID(N'ordering.DistributorTransferInbox', N'U') IS NULL
BEGIN
    CREATE TABLE ordering.DistributorTransferInbox
    (
        EventId uniqueidentifier NOT NULL,
        ProcessedAtUtc datetime2 NOT NULL,
        CONSTRAINT PK_DistributorTransferInbox PRIMARY KEY (EventId)
    );
END;
GO
-- Generated from Inventory.Infrastructure/Database/Sql/usp_ReserveDistributorOrderStock.sql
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
GO
-- Generated from Inventory.Infrastructure/Database/Sql/usp_CancelDistributorOrderReservation.sql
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
GO
-- Generated from Inventory.Infrastructure/Database/Sql/usp_MarkDistributorOrdersReadyToSend.sql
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
GO
-- Generated from Inventory.Infrastructure/Database/Sql/usp_ClaimDistributorOrders.sql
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
GO
-- Generated from Inventory.Infrastructure/Database/Sql/usp_RecordDistributorDispatchResult.sql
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
GO
-- Generated from Inventory.Infrastructure/Database/Sql/usp_ApplyDistributorStockSnapshot.sql
CREATE OR ALTER PROCEDURE inventory.usp_ApplyDistributorStockSnapshot
    @BatchId uniqueidentifier,
    @VendorBranchId uniqueidentifier,
    @SourceSequence bigint,
    @SourceCapturedAtUtc datetime2,
    @IsFullSnapshot bit,
    @StockJson nvarchar(max),
    @OrderResultsJson nvarchar(max),
    @ExpectedStockCount int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @BatchId IS NULL OR @BatchId = '00000000-0000-0000-0000-000000000000'
        THROW 51012, 'Inventory.InvalidSnapshot', 1;
    IF @VendorBranchId IS NULL OR @VendorBranchId = '00000000-0000-0000-0000-000000000000'
        THROW 51012, 'Inventory.InvalidSnapshot', 1;
    IF @SourceSequence IS NULL OR @SourceSequence <= 0
        THROW 51012, 'Inventory.InvalidSnapshot', 1;
    IF @IsFullSnapshot <> 1
        THROW 51012, 'Inventory.InvalidSnapshot', 1;
    IF @StockJson IS NULL OR ISJSON(@StockJson) <> 1
        THROW 51012, 'Inventory.InvalidSnapshot', 1;
    IF @OrderResultsJson IS NULL OR ISJSON(@OrderResultsJson) <> 1
        THROW 51012, 'Inventory.InvalidSnapshot', 1;

    CREATE TABLE #IncomingStocks
    (
        ProductId uniqueidentifier NOT NULL,
        FreeQuantity decimal(12, 2) NOT NULL,
        StockId uniqueidentifier NULL
    );

    INSERT INTO #IncomingStocks (ProductId, FreeQuantity)
    SELECT productId, freeQuantity
    FROM OPENJSON(@StockJson)
    WITH
    (
        productId uniqueidentifier '$.productId',
        freeQuantity decimal(12, 2) '$.freeQuantity'
    );

    IF (SELECT COUNT(*) FROM #IncomingStocks) <> @ExpectedStockCount
        THROW 51012, 'Inventory.InvalidSnapshot', 1;
    IF EXISTS (SELECT 1 FROM #IncomingStocks WHERE ProductId IS NULL OR ProductId = '00000000-0000-0000-0000-000000000000' OR FreeQuantity < 0)
        THROW 51012, 'Inventory.InvalidSnapshot', 1;
    IF EXISTS (SELECT ProductId FROM #IncomingStocks GROUP BY ProductId HAVING COUNT(*) > 1)
        THROW 51012, 'Inventory.InvalidSnapshot', 1;

    CREATE TABLE #OrderResults
    (
        VendorOrderId uniqueidentifier NOT NULL,
        Result nvarchar(20) NOT NULL,
        ExternalOrderId nvarchar(100) NULL,
        ExternalInvoiceId nvarchar(100) NULL,
        ExternalInvoiceNumber nvarchar(100) NULL,
        ExternalStatusCode nvarchar(100) NULL,
        ExternalStatusDescription nvarchar(500) NULL,
        IncludedInStockSnapshot bit NOT NULL,
        SourceSequence bigint NOT NULL
    );

    INSERT INTO #OrderResults
    (
        VendorOrderId, Result, ExternalOrderId, ExternalInvoiceId, ExternalInvoiceNumber,
        ExternalStatusCode, ExternalStatusDescription, IncludedInStockSnapshot, SourceSequence
    )
    SELECT
        vendorOrderId,
        result,
        externalOrderId,
        externalInvoiceId,
        externalInvoiceNumber,
        externalStatusCode,
        externalStatusDescription,
        ISNULL(includedInStockSnapshot, 0),
        ISNULL(sourceSequence, @SourceSequence)
    FROM OPENJSON(@OrderResultsJson)
    WITH
    (
        vendorOrderId uniqueidentifier '$.vendorOrderId',
        result nvarchar(20) '$.result',
        externalOrderId nvarchar(100) '$.externalOrderId',
        externalInvoiceId nvarchar(100) '$.externalInvoiceId',
        externalInvoiceNumber nvarchar(100) '$.externalInvoiceNumber',
        externalStatusCode nvarchar(100) '$.externalStatusCode',
        externalStatusDescription nvarchar(500) '$.externalStatusDescription',
        includedInStockSnapshot bit '$.includedInStockSnapshot',
        sourceSequence bigint '$.sourceSequence'
    );

    IF EXISTS
    (
        SELECT 1
        FROM #OrderResults
        WHERE VendorOrderId IS NULL
           OR VendorOrderId = '00000000-0000-0000-0000-000000000000'
           OR Result NOT IN (N'Accepted', N'Rejected', N'Pending', N'Unknown')
    )
        THROW 51012, 'Inventory.InvalidSnapshot', 1;
    IF EXISTS (SELECT VendorOrderId FROM #OrderResults GROUP BY VendorOrderId HAVING COUNT(*) > 1)
        THROW 51012, 'Inventory.InvalidSnapshot', 1;
    IF EXISTS
    (
        SELECT 1
        FROM #OrderResults
        WHERE Result = N'Accepted'
          AND IncludedInStockSnapshot = 1
          AND (ExternalInvoiceId IS NULL OR SourceSequence <> @SourceSequence)
    )
        THROW 51012, 'Inventory.InvalidSnapshot', 1;

    DECLARE @Canonical nvarchar(max) =
        CONCAT(
            CONVERT(nvarchar(36), @VendorBranchId), N'|',
            CONVERT(nvarchar(30), @SourceSequence), N'|',
            CONVERT(nvarchar(33), @SourceCapturedAtUtc, 126), N'|',
            CONVERT(nvarchar(20), @ExpectedStockCount), N'|',
            (
                SELECT ProductId, FreeQuantity
                FROM #IncomingStocks
                ORDER BY ProductId
                FOR JSON PATH
            ), N'|',
            (
                SELECT VendorOrderId, Result, ExternalOrderId, ExternalInvoiceId, ExternalInvoiceNumber,
                       ExternalStatusCode, ExternalStatusDescription, IncludedInStockSnapshot, SourceSequence
                FROM #OrderResults
                ORDER BY VendorOrderId
                FOR JSON PATH
            )
        );
    DECLARE @PayloadHash binary(32) = HASHBYTES('SHA2_256', @Canonical);

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @ResourceName nvarchar(255) = N'OrderPro:Inventory:Branch:' + LOWER(CONVERT(nvarchar(36), @VendorBranchId));
        DECLARE @LockResult int;
        EXEC @LockResult = sys.sp_getapplock
            @Resource = @ResourceName,
            @LockMode = 'Exclusive',
            @LockOwner = 'Transaction',
            @LockTimeout = 15000,
            @DbPrincipal = 'public';
        IF @LockResult < 0
            THROW 51005, 'Inventory.ReservationBusy', 1;

        DECLARE @WarehouseId uniqueidentifier;
        DECLARE @WarehouseCount int;
        SELECT @WarehouseCount = COUNT(*), @WarehouseId = MIN(Id)
        FROM inventory.Warehouses
        WHERE VendorBranchId = @VendorBranchId
          AND IsActive = 1
          AND IsDistributorManaged = 1;
        IF @WarehouseCount <> 1
            THROW 51006, 'Inventory.InvalidWarehouse', 1;

        DECLARE @ExistingHash binary(32);
        SELECT @ExistingHash = PayloadHash
        FROM inventory.DistributorStockSyncBatches
        WHERE BatchId = @BatchId;
        IF @ExistingHash IS NOT NULL
        BEGIN
            IF @ExistingHash <> @PayloadHash
                THROW 51013, 'Inventory.DuplicateSnapshotConflict', 1;

            SELECT
                CAST(1 AS bit) AS succeeded,
                CAST(1 AS bit) AS replayed,
                @BatchId AS batchId,
                @VendorBranchId AS vendorBranchId,
                @SourceSequence AS sourceSequence,
                StockCount AS stockCount,
                0 AS changedStockCount,
                AcceptedOrderCount AS acceptedOrderCount,
                RejectedOrderCount AS rejectedOrderCount,
                PendingOrderCount AS pendingOrderCount,
                ShortageCount AS shortageCount
            FROM inventory.DistributorStockSyncBatches
            WHERE BatchId = @BatchId;
            COMMIT TRANSACTION;
            RETURN;
        END

        DECLARE @LastSequence bigint = 0;
        SELECT @LastSequence = LastAppliedSequence
        FROM inventory.DistributorStockSyncState WITH (UPDLOCK, HOLDLOCK)
        WHERE VendorBranchId = @VendorBranchId;

        IF @SourceSequence <= ISNULL(@LastSequence, 0)
            THROW 51014, 'Inventory.StaleSnapshot', 1;

        IF EXISTS
        (
            SELECT 1
            FROM inventory.DistributorStockSyncBatches
            WHERE VendorBranchId = @VendorBranchId
              AND SourceSequence = @SourceSequence
        )
            THROW 51014, 'Inventory.StaleSnapshot', 1;

        UPDATE i
        SET i.StockId = s.Id
        FROM #IncomingStocks AS i
        INNER JOIN inventory.Stocks AS s
            ON s.ProductId = i.ProductId
           AND s.WarehouseId = @WarehouseId
           AND s.IsActive = 1;

        IF EXISTS (SELECT 1 FROM #IncomingStocks WHERE StockId IS NULL)
            THROW 51012, 'Inventory.InvalidSnapshot', 1;

        IF EXISTS
        (
            SELECT s.ProductId
            FROM inventory.Stocks AS s
            WHERE s.WarehouseId = @WarehouseId
              AND s.IsActive = 1
              AND NOT EXISTS (SELECT 1 FROM #IncomingStocks AS i WHERE i.ProductId = s.ProductId)
        )
            THROW 51012, 'Inventory.InvalidSnapshot', 1;

        IF EXISTS
        (
            SELECT 1
            FROM #OrderResults AS r
            LEFT JOIN inventory.DistributorOrderTransfers AS t ON t.VendorOrderId = r.VendorOrderId
            WHERE t.VendorOrderId IS NULL
               OR t.VendorBranchId <> @VendorBranchId
        )
            THROW 51012, 'Inventory.InvalidSnapshot', 1;

        IF EXISTS
        (
            SELECT 1
            FROM #OrderResults AS r
            INNER JOIN inventory.DistributorOrderTransfers AS t ON t.VendorOrderId = r.VendorOrderId
            WHERE t.TransferState IN (5, 6, 7)
              AND (
                    (t.TransferState = 5 AND r.Result <> N'Accepted')
                 OR (t.TransferState = 6 AND r.Result <> N'Rejected')
                 OR (t.TransferState = 7)
              )
        )
        BEGIN
            UPDATE t
            SET TransferState = 9, UpdatedAtUtc = SYSUTCDATETIME()
            FROM inventory.DistributorOrderTransfers AS t
            INNER JOIN #OrderResults AS r ON r.VendorOrderId = t.VendorOrderId
            WHERE t.TransferState IN (5, 6, 7)
              AND (
                    (t.TransferState = 5 AND r.Result <> N'Accepted')
                 OR (t.TransferState = 6 AND r.Result <> N'Rejected')
                 OR (t.TransferState = 7)
              );
        END

        DECLARE @Now datetime2 = SYSUTCDATETIME();

        UPDATE t
        SET
            t.ExternalOrderId = COALESCE(r.ExternalOrderId, t.ExternalOrderId),
            t.ExternalInvoiceId = COALESCE(r.ExternalInvoiceId, t.ExternalInvoiceId),
            t.ExternalInvoiceNumber = COALESCE(r.ExternalInvoiceNumber, t.ExternalInvoiceNumber),
            t.ExternalStatusCode = r.ExternalStatusCode,
            t.ExternalStatusDescription = r.ExternalStatusDescription,
            t.DecidedAtUtc = @Now,
            t.UpdatedAtUtc = @Now,
            t.TransferState =
                CASE
                    WHEN t.TransferState IN (5, 6, 7, 9) THEN t.TransferState
                    WHEN r.Result = N'Pending' AND t.TransferState = 4 THEN 4
                    WHEN r.Result = N'Unknown' AND t.TransferState = 4 THEN 4
                    WHEN r.Result = N'Pending' THEN 3
                    WHEN r.Result = N'Unknown' THEN 8
                    WHEN r.Result = N'Accepted'
                         AND r.IncludedInStockSnapshot = 1
                         AND r.SourceSequence = @SourceSequence
                         AND r.ExternalInvoiceId IS NOT NULL THEN 5
                    WHEN r.Result = N'Accepted' THEN 4
                    WHEN r.Result = N'Rejected' AND t.TransferState = 4 THEN 9
                    WHEN r.Result = N'Rejected' AND t.TransferState IN (0, 1, 2, 3, 8, 9) THEN 6
                    ELSE t.TransferState
                END,
            t.ReconciledBatchId =
                CASE
                    WHEN r.Result = N'Accepted'
                         AND r.IncludedInStockSnapshot = 1
                         AND r.SourceSequence = @SourceSequence
                         AND r.ExternalInvoiceId IS NOT NULL THEN @BatchId
                    ELSE t.ReconciledBatchId
                END
        FROM inventory.DistributorOrderTransfers AS t
        INNER JOIN #OrderResults AS r ON r.VendorOrderId = t.VendorOrderId
        WHERE t.TransferState NOT IN (5, 6, 7);

        UPDATE res
        SET
            res.ReservationState =
                CASE t.TransferState
                    WHEN 5 THEN 1
                    WHEN 6 THEN 2
                    ELSE res.ReservationState
                END,
            res.ClosedAtUtc = CASE WHEN t.TransferState IN (5, 6) THEN @Now ELSE res.ClosedAtUtc END,
            res.ClosedBatchId = CASE WHEN t.TransferState IN (5, 6) THEN @BatchId ELSE res.ClosedBatchId END,
            res.CloseReason =
                CASE t.TransferState
                    WHEN 5 THEN N'reconciled'
                    WHEN 6 THEN N'rejected'
                    ELSE res.CloseReason
                END
        FROM inventory.DistributorOrderReservations AS res
        INNER JOIN inventory.DistributorOrderTransfers AS t ON t.VendorOrderId = res.VendorOrderId
        WHERE res.VendorBranchId = @VendorBranchId
          AND res.ReservationState = 0
          AND t.TransferState IN (5, 6);

        SELECT
            r.StockId,
            SUM(r.Quantity) AS PendingQuantity
        INTO #PendingReservations
        FROM inventory.DistributorOrderReservations AS r
        INNER JOIN inventory.DistributorOrderTransfers AS t
            ON t.VendorOrderId = r.VendorOrderId
        WHERE r.VendorBranchId = @VendorBranchId
          AND r.ReservationState = 0
          AND t.TransferState IN (0, 1, 2, 3, 4, 8, 9)
        GROUP BY r.StockId;

        IF EXISTS
        (
            SELECT 1
            FROM inventory.Stocks AS s
            WHERE s.WarehouseId = @WarehouseId
              AND s.IsActive = 1
              AND (s.ReservedQuantity - s.DistributorReservedQuantity) < 0
        )
            THROW 51011, 'Inventory.UpdateMismatch', 1;

        DECLARE @ChangedStockCount int;

        SELECT
            s.Id AS StockId,
            s.OnHandQuantity AS PreviousOnHand,
            incoming.FreeQuantity
        INTO #ChangedStocks
        FROM inventory.Stocks AS s
        INNER JOIN #IncomingStocks AS incoming
            ON incoming.StockId = s.Id
        WHERE s.WarehouseId = @WarehouseId
          AND s.IsActive = 1
          AND s.OnHandQuantity <> incoming.FreeQuantity;

        UPDATE s
        SET
            s.OnHandQuantity = incoming.FreeQuantity,
            s.ReservedQuantity =
                (s.ReservedQuantity - s.DistributorReservedQuantity)
                + COALESCE(pending.PendingQuantity, 0),
            s.DistributorReservedQuantity = COALESCE(pending.PendingQuantity, 0),
            s.UpdatedAtUtc = @Now
        FROM inventory.Stocks AS s
        INNER JOIN #IncomingStocks AS incoming
            ON incoming.StockId = s.Id
        LEFT JOIN #PendingReservations AS pending
            ON pending.StockId = s.Id
        WHERE s.WarehouseId = @WarehouseId
          AND s.IsActive = 1
          AND
          (
              s.OnHandQuantity <> incoming.FreeQuantity
              OR s.DistributorReservedQuantity <> COALESCE(pending.PendingQuantity, 0)
          );

        SET @ChangedStockCount = @@ROWCOUNT;

        INSERT INTO inventory.StockMovements
        (
            Id, StockId, Quantity, MovementType, IdempotencyKey, CorrelationId, BalanceAfter, CreatedAtUtc
        )
        SELECT
            NEWID(),
            changed.StockId,
            ABS(changed.FreeQuantity - changed.PreviousOnHand),
            N'DistributorSnapshot',
            N'dsync:' + LOWER(REPLACE(CONVERT(nvarchar(36), @BatchId), '-', '')) + N':' + LOWER(REPLACE(CONVERT(nvarchar(36), changed.StockId), '-', '')),
            @BatchId,
            changed.FreeQuantity,
            @Now
        FROM #ChangedStocks AS changed
        WHERE ABS(changed.FreeQuantity - changed.PreviousOnHand) > 0
          AND NOT EXISTS
          (
              SELECT 1
              FROM inventory.StockMovements AS m
              WHERE m.IdempotencyKey = N'dsync:' + LOWER(REPLACE(CONVERT(nvarchar(36), @BatchId), '-', '')) + N':' + LOWER(REPLACE(CONVERT(nvarchar(36), changed.StockId), '-', ''))
          );

        INSERT INTO inventory.StockMovements
        (
            Id, StockId, Quantity, MovementType, IdempotencyKey, CorrelationId, BalanceAfter, CreatedAtUtc
        )
        SELECT
            NEWID(),
            res.StockId,
            res.Quantity,
            CASE t.TransferState WHEN 5 THEN N'DistributorReconciled' ELSE N'DistributorRejected' END,
            N'dsync-res:' + LOWER(REPLACE(CONVERT(nvarchar(36), @BatchId), '-', '')) + N':' + LOWER(REPLACE(CONVERT(nvarchar(36), res.OrderLineId), '-', '')),
            @BatchId,
            s.OnHandQuantity,
            @Now
        FROM inventory.DistributorOrderReservations AS res
        INNER JOIN inventory.DistributorOrderTransfers AS t ON t.VendorOrderId = res.VendorOrderId
        INNER JOIN inventory.Stocks AS s ON s.Id = res.StockId
        WHERE res.VendorBranchId = @VendorBranchId
          AND res.ClosedBatchId = @BatchId
          AND t.TransferState IN (5, 6)
          AND NOT EXISTS
          (
              SELECT 1
              FROM inventory.StockMovements AS m
              WHERE m.IdempotencyKey = N'dsync-res:' + LOWER(REPLACE(CONVERT(nvarchar(36), @BatchId), '-', '')) + N':' + LOWER(REPLACE(CONVERT(nvarchar(36), res.OrderLineId), '-', ''))
          );

        INSERT INTO inventory.DistributorTransferEvents
        (
            EventId, BatchId, VendorOrderId, OrderId, EventType, Payload, OccurredAtUtc, AttemptCount
        )
        SELECT
            NEWID(),
            @BatchId,
            t.VendorOrderId,
            t.OrderId,
            CASE t.TransferState
                WHEN 5 THEN N'DistributorOrderReconciled'
                WHEN 6 THEN N'DistributorOrderRejected'
                WHEN 4 THEN N'DistributorOrderAccepted'
                WHEN 8 THEN N'DistributorOrderOutcomeUnknown'
                ELSE N'DistributorOrderAccepted'
            END,
            (
                SELECT
                    t.VendorOrderId AS vendorOrderId,
                    t.OrderId AS orderId,
                    t.VendorBranchId AS vendorBranchId,
                    t.ExternalOrderId AS externalOrderId,
                    t.ExternalInvoiceId AS externalInvoiceId,
                    t.ExternalInvoiceNumber AS externalInvoiceNumber,
                    t.ExternalStatusCode AS externalStatusCode,
                    t.TransferState AS transferState
                FOR JSON PATH, WITHOUT_ARRAY_WRAPPER
            ),
            @Now,
            0
        FROM inventory.DistributorOrderTransfers AS t
        INNER JOIN #OrderResults AS r ON r.VendorOrderId = t.VendorOrderId
        WHERE t.TransferState IN (4, 5, 6, 8)
          AND NOT EXISTS
          (
              SELECT 1
              FROM inventory.DistributorTransferEvents AS e
              WHERE e.BatchId = @BatchId
                AND e.VendorOrderId = t.VendorOrderId
                AND e.EventType =
                    CASE t.TransferState
                        WHEN 5 THEN N'DistributorOrderReconciled'
                        WHEN 6 THEN N'DistributorOrderRejected'
                        WHEN 4 THEN N'DistributorOrderAccepted'
                        WHEN 8 THEN N'DistributorOrderOutcomeUnknown'
                        ELSE N'DistributorOrderAccepted'
                    END
          );

        DECLARE @Accepted int = (SELECT COUNT(*) FROM #OrderResults WHERE Result = N'Accepted');
        DECLARE @Rejected int = (SELECT COUNT(*) FROM #OrderResults WHERE Result = N'Rejected');
        DECLARE @Pending int = (SELECT COUNT(*) FROM #OrderResults WHERE Result IN (N'Pending', N'Unknown'));
        DECLARE @Shortage int =
        (
            SELECT COUNT(*)
            FROM inventory.Stocks AS s
            WHERE s.WarehouseId = @WarehouseId
              AND s.IsActive = 1
              AND s.OnHandQuantity < s.ReservedQuantity
        );
        DECLARE @PendingReservationCount int =
        (
            SELECT COUNT(*)
            FROM inventory.DistributorOrderReservations
            WHERE VendorBranchId = @VendorBranchId
              AND ReservationState = 0
        );

        INSERT INTO inventory.DistributorStockSyncBatches
        (
            BatchId, VendorBranchId, SourceSequence, PayloadHash, SourceCapturedAtUtc, AppliedAtUtc,
            StockCount, AcceptedOrderCount, RejectedOrderCount, PendingOrderCount, ShortageCount
        )
        VALUES
        (
            @BatchId, @VendorBranchId, @SourceSequence, @PayloadHash, @SourceCapturedAtUtc, @Now,
            @ExpectedStockCount, @Accepted, @Rejected, @Pending, @Shortage
        );

        MERGE inventory.DistributorStockSyncState AS target
        USING (SELECT @VendorBranchId AS VendorBranchId) AS src
            ON target.VendorBranchId = src.VendorBranchId
        WHEN MATCHED THEN
            UPDATE SET
                WarehouseId = @WarehouseId,
                LastAppliedBatchId = @BatchId,
                LastAppliedSequence = @SourceSequence,
                LastSourceCapturedAtUtc = @SourceCapturedAtUtc,
                LastSuccessfulSyncAtUtc = @Now,
                LastStockCount = @ExpectedStockCount,
                LastPendingReservationCount = @PendingReservationCount
        WHEN NOT MATCHED THEN
            INSERT
            (
                VendorBranchId, WarehouseId, LastAppliedBatchId, LastAppliedSequence,
                LastSourceCapturedAtUtc, LastSuccessfulSyncAtUtc, LastStockCount, LastPendingReservationCount
            )
            VALUES
            (
                @VendorBranchId, @WarehouseId, @BatchId, @SourceSequence,
                @SourceCapturedAtUtc, @Now, @ExpectedStockCount, @PendingReservationCount
            );

        SELECT
            CAST(1 AS bit) AS succeeded,
            CAST(0 AS bit) AS replayed,
            @BatchId AS batchId,
            @VendorBranchId AS vendorBranchId,
            @SourceSequence AS sourceSequence,
            @ExpectedStockCount AS stockCount,
            @ChangedStockCount AS changedStockCount,
            @Accepted AS acceptedOrderCount,
            @Rejected AS rejectedOrderCount,
            @Pending AS pendingOrderCount,
            @Shortage AS shortageCount;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO
-- EF migration history. Safe to re-run.
IF OBJECT_ID(N'inventory.__EFMigrationsHistory', N'U') IS NULL
BEGIN
    CREATE TABLE inventory.__EFMigrationsHistory
    (
        MigrationId nvarchar(150) NOT NULL,
        ProductVersion nvarchar(32) NOT NULL,
        CONSTRAINT PK_inventory___EFMigrationsHistory PRIMARY KEY (MigrationId)
    );
END;

IF NOT EXISTS (SELECT 1 FROM inventory.__EFMigrationsHistory WHERE MigrationId = N'20261230120000_AddDistributorAtomicReservation')
    INSERT INTO inventory.__EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES (N'20261230120000_AddDistributorAtomicReservation', N'10.0.11');

IF OBJECT_ID(N'ordering.__EFMigrationsHistory', N'U') IS NULL
BEGIN
    CREATE TABLE ordering.__EFMigrationsHistory
    (
        MigrationId nvarchar(150) NOT NULL,
        ProductVersion nvarchar(32) NOT NULL,
        CONSTRAINT PK_ordering___EFMigrationsHistory PRIMARY KEY (MigrationId)
    );
END;

IF NOT EXISTS (SELECT 1 FROM ordering.__EFMigrationsHistory WHERE MigrationId = N'20261230120100_AddInventoryReservationMode')
    INSERT INTO ordering.__EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES (N'20261230120100_AddInventoryReservationMode', N'10.0.11');

IF NOT EXISTS (SELECT 1 FROM ordering.__EFMigrationsHistory WHERE MigrationId = N'20261230120200_AddDistributorVendorOrderStatus')
    INSERT INTO ordering.__EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES (N'20261230120200_AddDistributorVendorOrderStatus', N'10.0.11');
GO

PRINT N'Distributor atomic reservation schema upgrade completed.';
GO
