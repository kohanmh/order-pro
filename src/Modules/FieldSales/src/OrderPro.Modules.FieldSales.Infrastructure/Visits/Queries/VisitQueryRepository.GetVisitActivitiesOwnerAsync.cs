using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.Ordering.PublicApi;

using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitActivities;
using OrderPro.Modules.FieldSales.Application.Visits;
using OrderPro.Modules.FieldSales.Application.Visits.Queries;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Visits.Queries;

internal sealed partial class VisitQueryRepository
{
    public async Task<Guid?> GetVisitActivitiesOwnerAsync(GetVisitActivitiesQuery request, CancellationToken cancellationToken)
    {

        const string actorSql =
            """
            SELECT p.UserId
            FROM [fieldsales].RouteVisits AS v
            INNER JOIN [fieldsales].VisitorProfiles AS p ON p.Id = v.VisitorId
            WHERE v.Id = @VisitId;
            """;

        Guid? actorUserId = await executor.QuerySingleOrDefaultAsync<Guid?>(QueryConsistency.Strong, "fieldsales.GetVisitActivitiesOwner.QuerySingleOrDefaultAsync", actorSql, new { request.VisitId }, cancellationToken);
        return actorUserId;
    }
}
