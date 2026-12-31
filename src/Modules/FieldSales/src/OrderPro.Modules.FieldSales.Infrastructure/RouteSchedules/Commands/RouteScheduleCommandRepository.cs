using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales;

internal sealed class RouteScheduleCommandRepository(CommandRepositoryContext<FieldSalesDbContext> context) : GenericCommandRepository<RouteSchedule, Guid, FieldSalesDbContext>(context), IRouteScheduleCommandRepository
{
    public override async Task<RouteSchedule?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<RouteSchedule>(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<RouteSchedule>> ListActiveForRouteAsync(
        Guid routeId,
        CancellationToken cancellationToken = default) =>
        await LoadAsync(x => x.RouteId == routeId && x.IsActive, cancellationToken);

    public void SetOriginalRowVersion(RouteSchedule schedule, byte[] rowVersion) =>
        SetOriginalValue(schedule, x => x.RowVersion, rowVersion);
}
