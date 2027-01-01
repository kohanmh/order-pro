using OrderPro.BuildingBlocks.Domain;
#pragma warning disable S3453
#pragma warning disable CA1028
namespace OrderPro.Modules.Inventory.Domain.Distributor;

public sealed class DistributorStockSyncBatch : Entity<Guid>
{
    private DistributorStockSyncBatch()
    {
    }

    public Guid BatchId => Id;
    public Guid VendorBranchId { get; private set; }
    public long SourceSequence { get; private set; }
    public byte[] PayloadHash { get; private set; } = [];
    public DateTime SourceCapturedAtUtc { get; private set; }
    public DateTime AppliedAtUtc { get; private set; }
    public int StockCount { get; private set; }
    public int AcceptedOrderCount { get; private set; }
    public int RejectedOrderCount { get; private set; }
    public int PendingOrderCount { get; private set; }
    public int ShortageCount { get; private set; }
}
