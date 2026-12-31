using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales;

internal sealed class RouteVisitCommandRepository(CommandRepositoryContext<FieldSalesDbContext> context) : GenericCommandRepository<RouteVisit, Guid, FieldSalesDbContext>(context), IRouteVisitCommandRepository
{
    public override async Task<RouteVisit?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<RouteVisit>(x => x.Id == id, cancellationToken);

    public async Task<RouteVisit?> GetOwnedAsync(
        Guid visitorId,
        Guid visitId,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<RouteVisit>(
            x => x.VisitorId == visitorId && x.Id == visitId,
            cancellationToken);

    public async Task<RouteVisit?> GetByClientOperationAsync(
        string clientOperationId,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<RouteVisit>(
            x => x.ClientOperationId == clientOperationId,
            cancellationToken);

}
