

namespace OrderPro.Modules.Ordering.Domain.VendorOrders;

public interface IVendorOrderRepository
{
    Task<VendorOrder?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VendorOrder>> ListAsync(
        Guid? orderId,
        Guid? vendorBranchId,
        VendorOrderStatus? status,
        CancellationToken cancellationToken = default);

    void Insert(VendorOrder vendorOrder);
}
