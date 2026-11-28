using OrderPro.Modules.Ordering.Domain.VendorOrders;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.VendorOrders;

internal sealed class VendorOrderRepository(OrderingDbContext context) : IVendorOrderRepository
{
    public Task<VendorOrder?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.VendorOrders.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<VendorOrder>> ListAsync(
        Guid? orderId,
        Guid? vendorBranchId,
        VendorOrderStatus? status,
        CancellationToken cancellationToken = default)
    {
        IQueryable<VendorOrder> query = context.VendorOrders.AsNoTracking();
        if (orderId.HasValue)
        {
            query = query.Where(x => x.OrderId == orderId.Value);
        }

        if (vendorBranchId.HasValue)
        {
            query = query.Where(x => x.VendorBranchId == vendorBranchId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(x => x.Status == status.Value);
        }

        return await query.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
    }

    public void Insert(VendorOrder vendorOrder) => context.VendorOrders.Add(vendorOrder);
}
