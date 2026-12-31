using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoutes;

internal sealed class GetDeliveryRoutesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IPricingQueryApi pricing,
    IIdentityUserDirectoryApi identity)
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
        IReadOnlyList<DeliveryRouteResponse> named = await RoutingMaps.WithPartyNamesAsync(
            routes,
            pricing,
            identity,
            cancellationToken);

        (_, _, string searchTerm) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (searchTerm.Length == 0)
        {
            return Result.Success(named);
        }

        IReadOnlyList<DeliveryRouteResponse> filtered =
        [
            .. named.Where(route =>
                route.Id.ToString().Contains(searchTerm, StringComparison.OrdinalIgnoreCase)
                || route.RouteNumber.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)
                || route.VendorBranch.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)
                || route.Driver.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)
                || route.VehicleNumber.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)
                || route.Status.Contains(searchTerm, StringComparison.OrdinalIgnoreCase))
        ];
        return Result.Success(filtered);
    }
}
