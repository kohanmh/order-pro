using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoute;

internal sealed class GetDeliveryRouteQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetDeliveryRouteQuery, DeliveryRouteResponse>
{
    public async Task<Result<DeliveryRouteResponse>> Handle(
        GetDeliveryRouteQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        return await RoutingQueries.LoadRouteAsync(connection, request.Id, false);
    }
}
