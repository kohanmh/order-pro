using OrderPro.Modules.Ordering.Application.Routing.Queries.Persistence;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDriverRoutes;

internal sealed class GetDriverRoutesQueryHandler(
    IRoutingQueryRepository repository,
    IPricingQueryApi pricing,
    IIdentityUserDirectoryApi identity)
    : IQueryHandler<GetDriverRoutesQuery, IReadOnlyList<DeliveryRouteResponse>>
{
    public async Task<Result<IReadOnlyList<DeliveryRouteResponse>>> Handle(
        GetDriverRoutesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<DeliveryRouteResponse> routes = await repository.LoadRoutesAsync(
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
