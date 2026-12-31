using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoute;

internal sealed class GetDeliveryRouteQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingQueryApi pricing,
    IIdentityUserDirectoryApi identity)
    : IQueryHandler<GetDeliveryRouteQuery, DeliveryRouteResponse>
{
    public async Task<Result<DeliveryRouteResponse>> Handle(
        GetDeliveryRouteQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        Result<DeliveryRouteResponse> loaded = await RoutingQueries.LoadRouteAsync(connection, request.Id, false, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded;
        }

        return await RoutingMaps.WithPartyNamesAsync(
            loaded.Value,
            pricing,
            identity,
            cancellationToken);
    }
}
