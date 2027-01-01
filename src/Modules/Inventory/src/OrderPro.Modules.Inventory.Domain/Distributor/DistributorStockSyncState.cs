using OrderPro.BuildingBlocks.Domain;
#pragma warning disable S3453
#pragma warning disable CA1028
namespace OrderPro.Modules.Inventory.Domain.Distributor;

public sealed class DistributorStockSyncState : Entity<Guid>
{
    private DistributorStockSyncState()
    {
    }

    public Guid VendorBranchId => Id;
    public Guid WarehouseId { get; private set; }
    public Guid? LastAppliedBatchId { get; private set; }
    public long LastAppliedSequence { get; private set; }
    public DateTime? LastSourceCapturedAtUtc { get; private set; }
    public DateTime? LastSuccessfulSyncAtUtc { get; private set; }
    public int LastStockCount { get; private set; }
    public int LastPendingReservationCount { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
}
