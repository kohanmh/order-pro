using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.VendorOrders;

internal sealed class VendorOrderCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<VendorOrder, Guid, OrderingDbContext>(context), IVendorOrderCommandRepository
{
    public override Task<VendorOrder?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<VendorOrder>(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<VendorOrder>> ListAsync(
        Guid? orderId,
        Guid? vendorBranchId,
        VendorOrderStatus? status,
        CancellationToken cancellationToken = default)
    {
        return await LoadRelatedOrderedAsync<VendorOrder, DateTime>(x => (!orderId.HasValue || x.OrderId == orderId) && (!vendorBranchId.HasValue || x.VendorBranchId == vendorBranchId) && (!status.HasValue || x.Status == status), x => x.CreatedAtUtc, true, false, cancellationToken);
    }

}
