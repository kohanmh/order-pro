namespace OrderPro.Modules.Ordering.Domain.VendorOrders;

public interface IVendorOrderCommandRepository : IGenericCommandRepository<VendorOrder, Guid>
{
    Task<IReadOnlyList<VendorOrder>> ListAsync(
        Guid? orderId,
        Guid? vendorBranchId,
        VendorOrderStatus? status,
        CancellationToken cancellationToken = default);

}
