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
