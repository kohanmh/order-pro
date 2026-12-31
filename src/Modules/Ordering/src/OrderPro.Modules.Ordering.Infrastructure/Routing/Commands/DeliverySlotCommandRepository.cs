using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.DeliverySlots;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Routing;

internal sealed class DeliverySlotCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<DeliverySlot, Guid, OrderingDbContext>(context), IDeliverySlotCommandRepository
{
    public override Task<DeliverySlot?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<DeliverySlot>(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<DeliverySlot>> ListAsync(
        DateOnly? serviceDate,
        Guid? vendorBranchId,
        CancellationToken cancellationToken = default)
    {
        return await LoadRelatedOrderedAsync<DeliverySlot, DateOnly, TimeOnly>(x => (!serviceDate.HasValue || x.ServiceDate == serviceDate) && (!vendorBranchId.HasValue || x.VendorBranchId == vendorBranchId), x => x.ServiceDate, x => x.StartsAt, false, cancellationToken);
    }

}
