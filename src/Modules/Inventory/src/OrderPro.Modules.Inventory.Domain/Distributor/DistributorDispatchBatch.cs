using OrderPro.BuildingBlocks.Domain;
#pragma warning disable S3453
#pragma warning disable CA1028
namespace OrderPro.Modules.Inventory.Domain.Distributor;

public sealed class DistributorDispatchBatch : Entity<Guid>
{
    private DistributorDispatchBatch()
    {
    }

    public Guid DispatchToken => Id;
    public Guid VendorBranchId { get; private set; }
    public int BatchSize { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
}
