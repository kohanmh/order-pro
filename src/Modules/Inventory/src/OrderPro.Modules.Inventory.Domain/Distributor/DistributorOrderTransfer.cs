using OrderPro.BuildingBlocks.Domain;
#pragma warning disable S3453
#pragma warning disable CA1028
namespace OrderPro.Modules.Inventory.Domain.Distributor;

public sealed class DistributorOrderTransfer : Entity<Guid>
{
    private DistributorOrderTransfer()
    {
    }

    public Guid VendorOrderId => Id;
    public Guid OrderId { get; private set; }
    public Guid VendorId { get; private set; }
    public Guid VendorBranchId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public DistributorTransferState TransferState { get; private set; }
    public string? ExternalOrderId { get; private set; }
    public string? ExternalInvoiceId { get; private set; }
    public string? ExternalInvoiceNumber { get; private set; }
    public string? ExternalStatusCode { get; private set; }
    public string? ExternalStatusDescription { get; private set; }
    public Guid? DispatchToken { get; private set; }
    public int DispatchAttempt { get; private set; }
    public DateTime? ClaimedAtUtc { get; private set; }
    public DateTime? SentAtUtc { get; private set; }
    public DateTime? DecidedAtUtc { get; private set; }
    public Guid? ReconciledBatchId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
}
