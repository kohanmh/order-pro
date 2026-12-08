using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoutes;

internal sealed class GetDeliveryRoutesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingApi pricing,
    IIdentityApi identity)
    : IQueryHandler<GetDeliveryRoutesQuery, IReadOnlyList<DeliveryRouteResponse>>
{
    public async Task<Result<IReadOnlyList<DeliveryRouteResponse>>> Handle(
        GetDeliveryRoutesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<DeliveryRouteResponse> routes = await RoutingQueries.LoadRoutesAsync(
            connection,
            request.ServiceDate,
            request.DriverId,
            request.Status,
            cancellationToken);
        return Result.Success(await RoutingMaps.WithPartyNamesAsync(
            routes,
            pricing,
            identity,
            cancellationToken));
    }
}
