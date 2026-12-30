#pragma warning disable S3453
#pragma warning disable CA1028
namespace OrderPro.Modules.Inventory.Domain.Distributor;

public sealed class DistributorDispatchBatchItem
{
    private DistributorDispatchBatchItem()
    {
    }

    public Guid DispatchToken { get; private set; }
    public Guid VendorOrderId { get; private set; }
}
