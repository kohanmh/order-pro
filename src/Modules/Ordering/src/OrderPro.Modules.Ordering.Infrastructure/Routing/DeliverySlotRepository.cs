using OrderPro.Modules.Ordering.Domain.DeliverySlots;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Routing;

internal sealed class DeliverySlotRepository(OrderingDbContext context) : IDeliverySlotRepository
{
    public Task<DeliverySlot?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.DeliverySlots.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<DeliverySlot>> ListAsync(
        DateOnly? serviceDate,
        Guid? vendorBranchId,
        CancellationToken cancellationToken = default)
    {
        IQueryable<DeliverySlot> query = context.DeliverySlots.AsNoTracking();
        if (serviceDate.HasValue)
        {
            query = query.Where(x => x.ServiceDate == serviceDate.Value);
        }

        if (vendorBranchId.HasValue)
        {
            query = query.Where(x => x.VendorBranchId == vendorBranchId.Value);
        }

        return await query.OrderBy(x => x.ServiceDate).ThenBy(x => x.StartsAt).ToListAsync(cancellationToken);
    }

    public void Insert(DeliverySlot slot) => context.DeliverySlots.Add(slot);
}
