#pragma warning disable S3453
#pragma warning disable CA1028
namespace OrderPro.Modules.Inventory.Domain.Distributor;

public sealed class DistributorDispatchBatch
{
    private DistributorDispatchBatch()
    {
    }

    public Guid DispatchToken { get; private set; }
    public Guid VendorBranchId { get; private set; }
    public int BatchSize { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
}
