using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using Visitor = OrderPro.Modules.FieldSales.Domain.Visitors.VisitorProfile;

using OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorAccess;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Visitors.Queries;

internal sealed partial class VisitorQueryRepository
{
    public async Task<List<GrantRow>> GetVisitorAccessScopeAsync(Guid visitorId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                stop.CustomerId,
                stop.StoreId,
                schedule.IsActive AS ScheduleIsActive,
                route.IsActive AS RouteIsActive,
                stop.IsActive AS MembershipIsActive,
                stop.StoreIsActive
            FROM [fieldsales].RouteSchedules AS schedule
            INNER JOIN [fieldsales].SalesRoutes AS route ON route.Id = schedule.RouteId
            INNER JOIN [fieldsales].RouteStores AS stop ON stop.RouteId = schedule.RouteId
            WHERE schedule.VisitorId = @VisitorId;
            """;

        var rows = (await executor.QueryAsync<GrantRow>(QueryConsistency.Strong, "fieldsales.GetVisitorAccessScope.QueryAsync", sql,
            new { VisitorId = visitorId }, cancellationToken)).ToList();
        return rows;
    }
}
