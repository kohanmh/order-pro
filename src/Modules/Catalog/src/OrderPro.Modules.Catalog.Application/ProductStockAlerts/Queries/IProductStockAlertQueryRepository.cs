using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.Catalog.Application.ProductStockAlerts.Queries;

internal interface IProductStockAlertQueryRepository : IQueryRepository
{
    Task<IReadOnlySet<Guid>> GetPendingVendorProductIdsAsync(
        Guid userId, Guid customerId, Guid storeId, IReadOnlyCollection<Guid> vendorProductIds,
        CancellationToken cancellationToken);
}
