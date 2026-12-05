using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoutes;

internal sealed class GetDeliveryRoutesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IVendorBranchLookupClient vendorBranches,
    IUserDirectoryClient users)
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
            vendorBranches,
            users,
            request.AccessToken,
            cancellationToken));
    }
}
