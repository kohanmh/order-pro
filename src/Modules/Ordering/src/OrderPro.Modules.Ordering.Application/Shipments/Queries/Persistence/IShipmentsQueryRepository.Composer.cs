using OrderPro.Modules.Ordering.Application.Shipments.Queries;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.Persistence;

internal partial interface IShipmentsQueryRepository
{
    Task<IReadOnlyList<ItemRow>> LoadItemsAsync(Guid[] shipmentIds, CancellationToken cancellationToken);
    Task<IReadOnlyList<AllocationRow>> LoadAllocationsAsync(Guid[] itemIds, CancellationToken cancellationToken);
}
