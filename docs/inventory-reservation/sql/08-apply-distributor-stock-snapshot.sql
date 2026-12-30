-- Generated from Inventory.Infrastructure Database/Sql/usp_ApplyDistributorStockSnapshot.sql. Do not edit a second copy of the procedure.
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
