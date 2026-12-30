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
