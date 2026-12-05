using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitActivities;

internal sealed class GetVisitActivitiesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetVisitActivitiesQuery, IReadOnlyList<VisitActivityResponse>>
{
    public async Task<Result<IReadOnlyList<VisitActivityResponse>>> Handle(
        GetVisitActivitiesQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string actorSql =
            """
            SELECT p.UserId
            FROM [fieldsales].RouteVisits AS v
            INNER JOIN [fieldsales].VisitorProfiles AS p ON p.Id = v.VisitorId
            WHERE v.Id = @VisitId;
            """;

        Guid? actorUserId = await connection.QuerySingleOrDefaultAsync<Guid?>(
            new CommandDefinition(actorSql, new { request.VisitId }, cancellationToken: cancellationToken));
        if (!actorUserId.HasValue)
        {
            return Result.Failure<IReadOnlyList<VisitActivityResponse>>(
                SalesRouteErrors.VisitNotFound(request.VisitId));
        }

        const string activitySql =
            """
            SELECT a.Id, a.Action, a.OccurredAtUtc, a.MetadataJson
            FROM [fieldsales].VisitActivities AS a
            WHERE a.VisitId = @VisitId
              AND a.ActorUserId = @ActorUserId;
            """;

        List<VisitActivityResponse> activities = (await connection.QueryAsync<VisitActivityResponse>(
            new CommandDefinition(
                activitySql,
                new { request.VisitId, ActorUserId = actorUserId.Value },
                cancellationToken: cancellationToken))).AsList();

        const string ordersSql =
            """
            SELECT o.Id, o.CreatedAtUtc AS OccurredAtUtc, o.TotalMinorUnits, o.Currency
            FROM [ordering].Orders AS o
            WHERE o.VisitId = @VisitId
              AND o.CreatedByUserId = @ActorUserId;
            """;

        IEnumerable<OrderActivityRow> orders = await connection.QueryAsync<OrderActivityRow>(
            new CommandDefinition(
                ordersSql,
                new { request.VisitId, ActorUserId = actorUserId.Value },
                cancellationToken: cancellationToken));

        activities.AddRange(orders.Select(order => new VisitActivityResponse(
            order.Id,
            "order_submitted",
            order.OccurredAtUtc,
            JsonSerializer.Serialize(new { order.TotalMinorUnits, order.Currency }))));

        return activities
            .OrderByDescending(activity => activity.OccurredAtUtc)
            .ThenByDescending(activity => activity.Id)
            .ToList();
    }

    private sealed record OrderActivityRow(
        Guid Id,
        DateTime OccurredAtUtc,
        long TotalMinorUnits,
        string Currency);
}

