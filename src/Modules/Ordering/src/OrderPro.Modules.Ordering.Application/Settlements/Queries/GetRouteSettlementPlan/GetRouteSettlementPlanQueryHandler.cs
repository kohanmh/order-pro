using OrderPro.Modules.Ordering.Domain.DeliveryRoutes;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Settlements;

namespace OrderPro.Modules.Ordering.Application.Settlements.Queries.GetRouteSettlementPlan;

internal sealed class GetRouteSettlementPlanQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetRouteSettlementPlanQuery, IReadOnlyList<RouteSettlementPlanLineResponse>>
{
    public async Task<Result<IReadOnlyList<RouteSettlementPlanLineResponse>>> Handle(
        GetRouteSettlementPlanQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        Guid? routeId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
            "SELECT TOP (1) Id FROM [ordering].DeliveryRoutes WHERE Id = @RouteId",
            new { request.RouteId }, cancellationToken: cancellationToken));
        if (routeId is null)
        {
            return Result.Failure<IReadOnlyList<RouteSettlementPlanLineResponse>>(
                RoutingErrors.RouteNotFound(request.RouteId));
        }

        IReadOnlyList<RouteSettlementPlanLineResponse> lines =
            await RouteSettlementPlanLoader.LoadAsync(connection, request.RouteId, cancellationToken);
        return Result.Success(lines);
    }
}

