using OrderPro.Modules.Ordering.Application.Routing.Queries.Persistence;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoute;

internal sealed class GetDeliveryRouteQueryHandler(
    IRoutingQueryRepository repository,
    IPricingQueryApi pricing,
    IIdentityUserDirectoryApi identity)
    : IQueryHandler<GetDeliveryRouteQuery, DeliveryRouteResponse>
{
    public async Task<Result<DeliveryRouteResponse>> Handle(
        GetDeliveryRouteQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DeliveryRouteResponse? loaded = await repository.LoadRouteAsync(request.Id, false, cancellationToken);
        if (loaded is null)
        {
            return Result.Failure<DeliveryRouteResponse>(OrderPro.Modules.Ordering.Domain.DeliveryRoutes.RoutingErrors.RouteNotFound(request.Id));
        }

        return await RoutingMaps.WithPartyNamesAsync(
            loaded,
            pricing,
            identity,
            cancellationToken);
    }
}
