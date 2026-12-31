using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDriverRoutes;

internal sealed class GetDriverRoutesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingQueryApi pricing,
    IIdentityUserDirectoryApi identity)
    : IQueryHandler<GetDriverRoutesQuery, IReadOnlyList<DeliveryRouteResponse>>
{
    public async Task<Result<IReadOnlyList<DeliveryRouteResponse>>> Handle(
        GetDriverRoutesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<DeliveryRouteResponse> routes = await RoutingQueries.LoadRoutesAsync(
            connection,
            null,
            request.DriverId,
            null,
            cancellationToken);
        return Result.Success(await RoutingMaps.WithPartyNamesAsync(
            routes,
            pricing,
            identity,
            cancellationToken));
    }
}
