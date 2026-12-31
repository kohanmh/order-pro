using OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.Ordering.PublicApi;

using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitActivities;
using OrderPro.Modules.FieldSales.Application.Visits;
using OrderPro.Modules.FieldSales.Application.Visits.Queries;

namespace OrderPro.Modules.FieldSales.Infrastructure.Visits.Queries;

internal sealed partial class VisitQueryRepository
{
    public async Task<List<VisitActivityResponse>> GetVisitActivitiesRowsAsync(GetVisitActivitiesQuery request, Guid userId, CancellationToken cancellationToken)
    {
        const string activitySql =
            """
            SELECT a.Id, a.Action, a.OccurredAtUtc, a.MetadataJson
            FROM [fieldsales].VisitActivities AS a
            WHERE a.VisitId = @VisitId
              AND a.ActorUserId = @ActorUserId;
            """;

        var activities = (await executor.QueryAsync<VisitActivityResponse>(QueryConsistency.Strong, "fieldsales.GetVisitActivitiesRows.QueryAsync", activitySql,
                new { request.VisitId, ActorUserId = userId },
                cancellationToken)).ToList();
        return activities;
    }
}
