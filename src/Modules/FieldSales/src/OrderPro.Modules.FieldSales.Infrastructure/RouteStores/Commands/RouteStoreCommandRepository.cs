using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales;

internal sealed class RouteStoreCommandRepository(CommandRepositoryContext<FieldSalesDbContext> context) : GenericCommandRepository<RouteStore, Guid, FieldSalesDbContext>(context), IRouteStoreCommandRepository
{
    public override async Task<RouteStore?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<RouteStore>(x => x.Id == id, cancellationToken);

    public async Task<RouteStore?> GetActiveStopAsync(
        Guid routeId,
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<RouteStore>(
            x => x.RouteId == routeId && x.StoreId == storeId && x.IsActive && x.StoreIsActive,
            cancellationToken);

    public async Task<RouteStore?> GetStopAsync(
        Guid routeId,
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<RouteStore>(
            x => x.RouteId == routeId && x.StoreId == storeId,
            cancellationToken);

}
